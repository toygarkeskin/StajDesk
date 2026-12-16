import { expect, test, type Page } from '@playwright/test'
import { login, sessionFor, settle, users } from './helpers'

/**
 * Yerleşim ve menü davranışı (tasarım fazı kabul ölçütleri):
 *  - 1920 / 1440 / 1366 / 1024 / 768 / 480 px'te yatay taşma yok, içerik kullanılabilir genişliği doldurur
 *  - dashboard ızgarasında satırlar kenardan kenara dolar, satırdaki kartlar eşit yükseklikte (altta ölü şerit yok)
 *  - sol menü: aria-expanded, kalıcılık, erişilebilir ipucu, mobil çekmece (Escape, odak, Tab döngüsü)
 * Ekran görüntüleri test-results/ altına yazılır (git dışı).
 */
const WIDTHS = [1920, 1440, 1366, 1024, 768, 480] as const
const heightFor = (w: number) => (w >= 1024 ? 1080 : 900)

const overflow = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)

/**
 * main'in iç genişliği, ebeveyninin (menü payı çıkarılmış) iç genişliğiyle karşılaştırılır.
 * (Tarayıcı kaydırma çubuğu payı `scrollbar-gutter` yüzünden clientWidth'e yansımadığı için viewport'tan hesaplanmaz.)
 */
const fill = (page: Page) =>
  page.evaluate(() => {
    const main = document.querySelector('main')!
    const cs = getComputedStyle(main)
    const pad = parseFloat(cs.paddingLeft) + parseFloat(cs.paddingRight)
    const parent = main.parentElement!
    const pcs = getComputedStyle(parent)
    const parentInner = parent.getBoundingClientRect().width - parseFloat(pcs.paddingLeft) - parseFloat(pcs.paddingRight)
    return { content: main.getBoundingClientRect().width - pad, available: parentInner - pad }
  })

/** Bir kapsayıcının doğrudan çocuklarını satırlara böler; her satırın kenardan kenara dolduğunu ve alt kenarlarının eşit olduğunu ölçer */
async function rowsReport(page: Page, selector: string, equalHeights: boolean) {
  return page.evaluate(({ selector, equalHeights }) => {
    const box = document.querySelector(selector)
    if (!box) return null
    const b = box.getBoundingClientRect()
    const kids = [...box.children].map((c) => c.getBoundingClientRect()).filter((r) => r.width > 0 && r.height > 0)
    const rows = new Map<number, DOMRect[]>()
    for (const r of kids) rows.set(Math.round(r.top / 4), [...(rows.get(Math.round(r.top / 4)) ?? []), r])
    const list = [...rows.entries()].sort((x, y) => x[0] - y[0]).map(([, v]) => v)
    return list.map((row, i) => ({
      last: i === list.length - 1,
      count: row.length,
      leftGap: Math.round(Math.min(...row.map((r) => r.left)) - b.left),
      rightGap: Math.round(b.right - Math.max(...row.map((r) => r.right))),
      bottomSpread: equalHeights ? Math.round(Math.max(...row.map((r) => r.bottom)) - Math.min(...row.map((r) => r.bottom))) : 0,
    }))
  }, { selector, equalHeights })
}

async function checkDashboard(page: Page, width: number) {
  await page.setViewportSize({ width, height: heightFor(width) })
  await settle(page)
  await expect(page.getByTestId('balanced-grid')).toBeVisible()
  expect(await overflow(page), `yatay taşma @${width}`).toBeLessThanOrEqual(0)
  const f = await fill(page)
  expect(f.content, `içerik kullanılabilir genişliği doldurmalı @${width} ${JSON.stringify(f)}`).toBeGreaterThanOrEqual(f.available - 2)

  const stats = await rowsReport(page, 'main > div > div.flex.flex-wrap', false)
  expect(stats, `özet kart satırı bulunamadı @${width}`).not.toBeNull()
  for (const r of stats!) {
    expect(r.leftGap, `özet satırı sol boşluk @${width}`).toBeLessThanOrEqual(2)
    expect(r.rightGap, `özet satırı sağ boşluk @${width}`).toBeLessThanOrEqual(2)
  }
  const grid = await rowsReport(page, '[data-testid="balanced-grid"]', true)
  expect(grid, `ana ızgara bulunamadı @${width}`).not.toBeNull()
  // Son satır dahil her satır kenardan kenara dolmalı (BalancedGrid son satırdaki boş sütunları kapatır)
  for (const r of grid!) {
    expect(r.leftGap, `ızgara satırı sol boşluk @${width}`).toBeLessThanOrEqual(2)
    expect(r.rightGap, `ızgara satırı sağ boşluk @${width}`).toBeLessThanOrEqual(2)
    expect(r.bottomSpread, `satırdaki kartlar eşit yükseklikte olmalı @${width}`).toBeLessThanOrEqual(1)
  }
  await page.screenshot({ path: `test-results/layout-${width}.png` })
  return grid!
}

for (const [name, email] of [['yönetici', users.admin], ['çalışan', users.employee]] as const) {
  test(`dashboard (${name}): 6 genişlikte taşma yok, ızgara kenardan kenara dolar`, async ({ page }) => {
    test.setTimeout(180_000)
    // Kaydırma animasyonu kartları geçici olarak kaydırır; yerleşim, animasyon kapalıyken ölçülür
    await page.emulateMedia({ reducedMotion: 'reduce' })
    await login(page, email)
    await page.goto('/')
    for (const w of WIDTHS) {
      const grid = await checkDashboard(page, w)
      const last = grid.find((x) => x.last)
      console.log(`${name} @${w}: ${grid.length} satır, son satırda ${last?.count} kart, sağ boşluk ${last?.rightGap}px`)
    }
  })
}

test('geniş ekrandan dara geçerken içerik boşluğu animasyonsuz kalkar (geçiş sırasında taşma olmaz)', async ({ page }) => {
  await page.setViewportSize({ width: 1024, height: 900 })
  await login(page, users.admin)
  await page.goto('/')
  await settle(page)
  // Ölçüm sayfanın içinde, resize olayının ilk anında yapılır: hata 150 ms sürüyordu, dışarıdan ölçmek onu kaçırıyordu
  await page.evaluate(() => {
    addEventListener('resize', () => {
      (window as unknown as { atResize: object }).atResize = {
        paddingLeft: getComputedStyle(document.querySelector('main')!.parentElement!).paddingLeft,
        overflows: document.documentElement.scrollWidth > document.documentElement.clientWidth,
      }
    }, { once: true })
  })
  await page.setViewportSize({ width: 768, height: 900 })
  await expect.poll(() => page.evaluate(() => (window as unknown as { atResize?: object }).atResize)).toEqual({ paddingLeft: '0px', overflows: false })
})

test('sol menü: aria-expanded, kalıcılık, erişilebilir ipucu', async ({ page }) => {
  test.setTimeout(120_000)
  await page.setViewportSize({ width: 1440, height: 900 })
  await login(page, users.employee)
  await page.goto('/')
  await settle(page)

  const aside = page.getByLabel('Kenar çubuğu')
  const toggle = aside.getByRole('button', { name: 'Menüyü daralt' })
  await expect(toggle).toHaveAttribute('aria-expanded', 'true')
  await expect(toggle).toHaveAttribute('aria-controls', 'sidebar-nav')
  const wide = await fill(page)

  await toggle.click()
  const collapsedToggle = aside.getByRole('button', { name: 'Menüyü genişlet' })
  await expect(collapsedToggle).toHaveAttribute('aria-expanded', 'false')
  await expect.poll(async () => Math.round((await aside.boundingBox())!.width)).toBe(72)
  expect(await page.evaluate(() => localStorage.getItem('stajdesk-sidebar'))).toBe('1')
  // Menü daralınca içerik daralan kenar çubuğu kadar genişler, yatay taşma olmaz
  await expect.poll(async () => (await fill(page)).content).toBeGreaterThan(wide.content + 150)
  expect(await overflow(page)).toBeLessThanOrEqual(0)

  // Erişilebilir ad: yalnızca ikon görünür ama bağlantının adı var
  const home = aside.getByRole('link', { name: 'Ana Sayfa', exact: true })
  await expect(home).toBeVisible()
  // Hover ipucu
  await home.hover()
  await expect(page.getByRole('tooltip')).toHaveText('Ana Sayfa')
  await page.mouse.move(900, 500)
  await expect(page.getByRole('tooltip')).toHaveCount(0)
  // Klavye odağı ipucu
  await home.focus()
  await expect(page.getByRole('tooltip')).toHaveText('Ana Sayfa')
  await expect(home).toHaveAttribute('aria-describedby', 'nav-tip')

  // Tercih yenilemeden sonra da korunur
  await page.reload()
  await settle(page)
  await expect.poll(async () => Math.round((await aside.boundingBox())!.width)).toBe(72)
  await aside.getByRole('button', { name: 'Menüyü genişlet' }).click()
  await expect.poll(async () => Math.round((await aside.boundingBox())!.width)).toBe(256)
  expect(await page.evaluate(() => localStorage.getItem('stajdesk-sidebar'))).toBe('0')
})

test('mobil çekmece: etiketli açılır, Escape kapatır, odak geri döner, Tab çekmece içinde döner', async ({ page }) => {
  test.setTimeout(120_000)
  await page.setViewportSize({ width: 1440, height: 900 })
  await login(page, users.employee)
  await page.evaluate(() => localStorage.setItem('stajdesk-sidebar', '1')) // masaüstü menüsü daralmış olsa da mobil çekmece etiketli açılmalı
  await page.setViewportSize({ width: 480, height: 900 })
  await page.goto('/')
  await settle(page)
  expect(await overflow(page)).toBeLessThanOrEqual(0)

  const opener = page.getByRole('button', { name: 'Menüyü aç' })
  await opener.click()
  const drawer = page.getByRole('dialog', { name: 'Ana menü' })
  await expect(drawer).toBeVisible()
  await expect(drawer.getByText('Ana Sayfa')).toBeVisible() // etiket görünür (yalnızca ikon değil)
  await expect(drawer.getByRole('button', { name: 'Menüyü kapat' })).toBeFocused()

  // Tab döngüsü: odak çekmecenin dışına çıkmaz
  for (let i = 0; i < 40; i++) {
    await page.keyboard.press('Tab')
    expect(await drawer.evaluate((d) => d.contains(document.activeElement))).toBe(true)
  }
  await page.keyboard.press('Escape')
  await expect(drawer).toHaveCount(0)
  await expect(opener).toBeFocused()
  await expect(page.locator('body')).not.toHaveCSS('overflow', 'hidden')
})

test('açık tema bozulmadı: açık zemin, taşma yok, ana sayfa kartları dolu', async ({ page }) => {
  test.setTimeout(120_000)
  await page.setViewportSize({ width: 1440, height: 900 })
  await login(page, users.employee)
  await page.evaluate(() => localStorage.setItem('stajdesk-theme', 'light'))
  await page.goto('/')
  await settle(page)
  await expect(page.locator('html')).not.toHaveClass(/dark/)
  // açık tema zemini (#f4f3ee): koyu tema belirteçleri açık temayı etkilememeli
  await expect(page.locator('body')).toHaveCSS('background-color', 'rgb(244, 243, 238)')
  expect(await overflow(page)).toBeLessThanOrEqual(0)
  await expect(page.getByTestId('balanced-grid')).toBeVisible()
  await page.screenshot({ path: 'test-results/layout-light-1440.png' })
})

/** Ek 2.7: yalnızca ana sayfa değil, ortak düzeni kullanan her sayfa geniş ekranda taşmaz ve içeriği doldurur. */
const PAGES = [
  '/', '/tickets', '/tickets/new', '/apps', '/apps/limits', '/apps/leave', '/apps/store-revenue', '/apps/shift', '/requests', '/approvals',
  '/inventory', '/kb', '/directory', '/profile', '/announcements', '/events', '/achievements', '/surveys', '/documents', '/messages',
  '/jobs', '/notifications', '/tasks', '/projects', '/stores', '/on-call', '/reports', '/releases', '/admin/users', '/admin/account-requests',
  '/admin/organization', '/admin/groups', '/admin/roles', '/admin/helpdesk', '/admin/forms', '/admin/content', '/admin/leave', '/admin/audit',
  '/system', '/system/cache',
]
for (const width of [1920, 2560]) {
  test(`geniş ekran (${width}px): tüm sayfalar taşmaz, içerik kullanılabilir genişliği doldurur, altlık içeriğin altındadır`, async ({ page }) => {
    test.setTimeout(300_000)
    await page.setViewportSize({ width, height: 1080 })
    await sessionFor(page, users.admin)
    const report: string[] = []
    for (const path of PAGES) {
      await page.goto(path)
      await settle(page)
      const o = await overflow(page)
      if (o > 0) report.push(`${path}: yatay taşma ${o}px`)
      const f = await fill(page)
      if (f.content < f.available - 2) report.push(`${path}: içerik ${Math.round(f.content)} < kullanılabilir ${Math.round(f.available)}`)
      const geo = await page.evaluate(() => {
        const m = document.querySelector('main')!.getBoundingClientRect()
        // Kartların kendi <footer>'ı olabilir; sayfa altlığı main'in DIŞINDADIR
        const ft = [...document.querySelectorAll('footer')].find((f) => !f.closest('main')) ?? null
        return { mainBottom: m.bottom, footerTop: ft ? ft.getBoundingClientRect().top : null }
      })
      if (geo.footerTop === null) report.push(`${path}: altlık yok`)
      else if (geo.footerTop < geo.mainBottom - 1) report.push(`${path}: altlık içeriğin üzerine biniyor`)
    }
    expect(report, report.join(', ')).toEqual([])
  })
}
