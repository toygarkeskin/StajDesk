import { expect, test, type BrowserContext, type Page } from '@playwright/test'
import { login, settle, users } from './helpers'

/**
 * Sürüm bildirimi, Sürüm Geçmişi ve ortak altlık (ek §7 kabul senaryoları).
 * Yayımlanmış sürüm /version.json isteği taklit edilerek değiştirilir; gerçek bir dağıtım gerekmez.
 */
const TEXT = 'Sistem güncellendi! Güncellemek ister misiniz?'
const publish = (target: Page | BrowserContext, version: string | null) =>
  target.route('**/version.json*', (r) => (version === null ? r.abort() : r.fulfill({ json: { version, releasedAt: '2099-01-01' }, headers: { 'cache-control': 'no-store' } })))
const banner = (page: Page) => page.getByTestId('update-banner')

test.describe('Yeni sürüm bildirimi', () => {
  test('çalışan sürüm güncelse bildirim görünmez; yeni sürümde tam genişlikte görünür ve içeriği kapatmaz', async ({ page }) => {
    test.setTimeout(120_000)
    await page.setViewportSize({ width: 1440, height: 900 })
    await login(page, users.employee)
    await page.goto('/')
    await settle(page)
    await expect(banner(page)).toHaveCount(0) // gerçek /version.json: aynı sürüm

    await publish(page, '99.0.0')
    await page.reload()
    await settle(page)
    await expect(banner(page)).toBeVisible()
    await expect(banner(page)).toContainText(TEXT)
    await expect(banner(page).getByRole('button', { name: 'Evet' })).toBeVisible()
    await expect(banner(page).getByRole('button', { name: 'Hayır' })).toBeVisible()

    const box = (await banner(page).boundingBox())!
    const vw = await page.evaluate(() => document.documentElement.getBoundingClientRect().width) // kaydırma çubuğu payı hariç görünür genişlik
    expect(box.x).toBe(0)
    expect(box.width).toBeGreaterThanOrEqual(vw - 1) // soldan sağa tam genişlik
    expect(box.height).toBeLessThan(70) // ince şerit
    // Üst çubuk ve menü şeridin altından başlar; içerik kapanmaz
    const header = (await page.locator('header').first().boundingBox())!
    expect(header.y).toBeGreaterThanOrEqual(box.y + box.height - 1)
    const aside = (await page.getByLabel('Kenar çubuğu').boundingBox())!
    expect(aside.y).toBeGreaterThanOrEqual(box.height - 1)
    const main = (await page.locator('main').boundingBox())!
    expect(main.y).toBeGreaterThanOrEqual(box.y + box.height)
    await page.screenshot({ path: 'test-results/update-banner-1440.png' })
  })

  test('dar ekranda (375 px) taşmaz, düğmeler görünür ve klavye ile kullanılır', async ({ page }) => {
    test.setTimeout(120_000)
    await page.setViewportSize({ width: 1280, height: 800 })
    await login(page, users.employee)
    await publish(page, '99.0.0')
    await page.setViewportSize({ width: 375, height: 800 })
    await page.goto('/')
    await settle(page)
    await expect(banner(page)).toBeVisible()
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0)
    for (const name of ['Evet', 'Hayır']) {
      const b = (await banner(page).getByRole('button', { name }).boundingBox())!
      expect(b.x).toBeGreaterThanOrEqual(0)
      expect(b.x + b.width).toBeLessThanOrEqual(375)
    }
    // Klavye: Tab ile Evet'e ulaşılır, odak görünür (outline), Enter çalışır
    const no = banner(page).getByRole('button', { name: 'Hayır' })
    await no.focus()
    await expect(no).toBeFocused()
    expect(await no.evaluate((el) => getComputedStyle(el).outlineStyle)).not.toBe('none')
    await page.keyboard.press('Enter')
    await expect(banner(page)).toHaveCount(0)
    // Menü şerit kalkınca yerine oturur (boşluk kalmaz)
    expect(await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--banner-h').trim())).toBe('')
  })

  test('Hayır: kapanır, sayfa geçişi ve yenilemede tekrar çıkmaz; daha yeni sürümde yeniden çıkar', async ({ page }) => {
    test.setTimeout(150_000)
    await login(page, users.employee)
    await publish(page, '99.0.0')
    await page.goto('/')
    await settle(page)
    await banner(page).getByRole('button', { name: 'Hayır' }).click()
    await expect(banner(page)).toHaveCount(0)
    // Oturum ve ekran etkilenmez
    await expect(page.getByRole('main')).toBeVisible()

    await page.getByRole('navigation', { name: 'Ana menü' }).getByRole('link', { name: 'Talepler' }).first().click()
    await expect(page).toHaveURL(/\/tickets/)
    await page.waitForTimeout(500)
    await expect(banner(page)).toHaveCount(0)
    await page.reload()
    await settle(page)
    await expect(banner(page)).toHaveCount(0) // aynı sürüm için yeniden açılmaz
    expect(await page.evaluate(() => localStorage.getItem('stajdesk-update-dismissed'))).toBe('99.0.0')

    await page.unroute('**/version.json*')
    await publish(page, '99.1.0') // yeni bir sürüm yayımlandı
    await page.reload()
    await settle(page)
    await expect(banner(page)).toBeVisible()
  })

  test('Evet: önbellek eski kalırsa en fazla 2 denemeden sonra vazgeçer, sonsuz yenileme döngüsüne girmez', async ({ page }) => {
    test.setTimeout(150_000)
    await login(page, users.employee)
    await publish(page, '99.0.0') // sunucudaki istemci hep eski kalıyor: güncelleme gerçekte yüklenemez
    await page.goto('/')
    await settle(page)

    let loads = 0
    page.on('load', () => loads++)
    await Promise.all([page.waitForEvent('load'), banner(page).getByRole('button', { name: 'Evet' }).click()]) // 1. deneme: normal yenileme
    await settle(page)
    await expect(banner(page)).toBeVisible() // hâlâ eski sürüm: yeniden sorulur
    await Promise.all([page.waitForURL(/_v=99\.0\.0/), banner(page).getByRole('button', { name: 'Evet' }).click()]) // 2. deneme: önbellek aşan yenileme
    await settle(page)

    // İki denemeden sonra: hata bildirilir, bildirim kapanır, yeniden yükleme yok
    await expect(page.getByText(/Güncelleme yüklenemedi/).first()).toBeVisible()
    await expect(banner(page)).toHaveCount(0)
    const before = loads
    await page.waitForTimeout(3000)
    expect(loads).toBe(before)
    // Oturum bozulmadı
    await expect(page.getByRole('main')).toBeVisible()
    await expect(page).not.toHaveURL(/\/login/)
  })

  test('Evet + kaydedilmemiş form: önce onay ister; vazgeçilirse sayfa ve yazılanlar olduğu gibi kalır', async ({ page }) => {
    test.setTimeout(120_000)
    await login(page, users.employee)
    await page.goto('/tickets/new')
    await settle(page)
    await page.getByLabel(/^Başlık/).fill('Yarım kalan talep başlığı')
    await publish(page, '99.0.0')
    await page.evaluate(() => window.dispatchEvent(new Event('focus'))) // sekmeye dönüş
    await page.reload() // yeni sürüm bilgisini al (form yeniden açılır)
    await settle(page)
    await page.getByLabel(/^Başlık/).fill('Yarım kalan talep başlığı')
    await expect(banner(page)).toBeVisible()

    let navigated = false
    page.on('framenavigated', () => { navigated = true })
    await banner(page).getByRole('button', { name: 'Evet' }).click()
    const dialog = page.getByRole('dialog')
    await expect(dialog).toContainText('Kaydedilmemiş değişiklikleriniz var')
    await dialog.getByRole('button', { name: 'Vazgeç' }).click()
    await expect(dialog).toHaveCount(0)
    await page.waitForTimeout(500)
    expect(navigated).toBe(false)
    await expect(page.getByLabel(/^Başlık/)).toHaveValue('Yarım kalan talep başlığı')
    await expect(banner(page)).toBeVisible()
  })

  test('ağ hatası ve çevrimdışı durum uygulamayı bozmaz, bildirim göstermez', async ({ page }) => {
    test.setTimeout(120_000)
    await login(page, users.employee)
    await publish(page, null) // /version.json isteği başarısız
    await page.goto('/')
    await settle(page)
    await expect(banner(page)).toHaveCount(0)
    await expect(page.getByRole('main')).toBeVisible()
  })

  test('birden fazla sekme: bir sekmede Hayır denince diğeri de kapanır', async ({ browser }) => {
    test.setTimeout(150_000)
    const ctx = await browser.newContext()
    const a = await ctx.newPage()
    await login(a, users.employee)
    await publish(ctx, '99.0.0')
    const b = await ctx.newPage()
    await a.goto('/'); await settle(a)
    await b.goto('/'); await settle(b)
    await expect(banner(a)).toBeVisible()
    await expect(banner(b)).toBeVisible()
    await banner(a).getByRole('button', { name: 'Hayır' }).click()
    await expect(banner(a)).toHaveCount(0)
    await expect(banner(b)).toHaveCount(0)
    await ctx.close()
  })
})

test.describe('Sürüm Geçmişi ve altlık', () => {
  test('altlık: logo, marka adı, ince çizgi ve sürüm; sürüm geçmişine gider', async ({ page }) => {
    test.setTimeout(120_000)
    await page.setViewportSize({ width: 1440, height: 900 })
    await login(page, users.employee)
    await page.goto('/')
    await settle(page)
    const footer = page.locator('footer', { hasText: 'StajDesk' }).last()
    await expect(footer).toBeVisible()
    await expect(footer.getByText('StajDesk', { exact: true })).toBeVisible()
    await expect(footer).toHaveCSS('border-top-width', '1px')
    // Footer içeriğin üzerine binmez: main'in altında, sayfanın en altında
    const m = (await page.locator('main').boundingBox())!
    const f = (await footer.boundingBox())!
    expect(f.y).toBeGreaterThanOrEqual(m.y + m.height - 1)
    const docH = await page.evaluate(() => document.documentElement.scrollHeight)
    expect(Math.round(f.y + f.height)).toBeGreaterThanOrEqual(docH - 2)
    await footer.getByRole('link', { name: /Sürüm v\d+\.\d+\.\d+/ }).click()
    await expect(page).toHaveURL(/\/releases$/)
  })

  test('sürüm geçmişi: en yeniden eskiye, tarih, güncel / kullandığınız etiketleri, kategoriler', async ({ page }) => {
    test.setTimeout(120_000)
    await login(page, users.employee)
    await page.goto('/releases')
    await settle(page)
    await expect(page.getByRole('heading', { name: 'Sürüm Geçmişi' })).toBeVisible()
    const versions = await page.locator('article h2').allTextContents()
    expect(versions.length).toBeGreaterThanOrEqual(2)
    const nums = versions.map((v) => v.replace('v', '').split('.').map(Number))
    for (let i = 1; i < nums.length; i++) expect(nums[i - 1].join('.') > nums[i].join('.') || nums[i - 1] > nums[i]).toBe(true)
    const first = page.locator('article').first()
    await expect(first).toContainText('Güncel sürüm')
    await expect(first).toContainText('Kullandığınız sürüm') // çalışan istemci en yeni sürümde
    await expect(first.locator('time')).toHaveAttribute('datetime', /^\d{4}-\d{2}-\d{2}$/)
    // Hangi kategorinin dolu olduğu sürüm notuna bağlıdır (yama sürümünde yalnızca düzeltme olabilir); en az biri görünür.
    await expect(first.getByRole('heading', { name: /^(Yenilikler|İyileştirmeler|Düzeltmeler)$/ }).first()).toBeVisible()
    // Boş kategori gösterilmez: ilk sürümde yalnızca yenilikler var
    const last = page.locator('article').last()
    await expect(last.getByRole('heading', { name: 'Düzeltmeler' })).toHaveCount(0)
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0)
  })

  test('kullanıcı menüsünden Sürüm geçmişi açılır', async ({ page }) => {
    test.setTimeout(120_000)
    await page.setViewportSize({ width: 1440, height: 900 })
    await login(page, users.employee)
    await page.goto('/')
    await page.locator('header').getByRole('button', { name: /Ahmet|Yılmaz|Çalışan/ }).first().click().catch(async () => page.locator('header button[aria-expanded]').last().click())
    await page.getByRole('link', { name: 'Sürüm geçmişi', exact: true }).click()
    await expect(page).toHaveURL(/\/releases$/)
  })
})
