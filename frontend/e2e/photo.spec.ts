import { expect, test, type Page } from '@playwright/test'
import { login, users } from './helpers'

/** 1×1 piksel, üretilmiş PNG (gerçek kişi fotoğrafı değil). */
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')
const TARGET = 'Ahmet Yılmaz' // demo çalışan (calisan@devoplus.local)

async function openPerson(page: Page, name: string) {
  await page.goto('/directory')
  await page.getByPlaceholder('Ad, unvan, departman veya e-posta…').fill(name)
  // Yalnızca rehber kartları (üst çubuktaki kullanıcı menüsü de aynı adı taşıyabilir).
  await page.locator('button.card', { hasText: name }).first().click()
  const drawer = page.getByRole('dialog').filter({ hasText: name })
  await expect(drawer.getByRole('link', { name: 'Mesaj' })).toBeVisible()
  return drawer
}

test('fotoğraf: çalışan yükleme denetimlerini görmez', async ({ page }) => {
  await login(page, users.employee)
  const drawer = await openPerson(page, TARGET)
  await expect(drawer.getByRole('button', { name: /Fotoğraf (yükle|değiştir)/ })).toHaveCount(0)
})

test('fotoğraf: İK yükler, görüntülenir, imzası tutmayan dosya reddedilir, kaldırılır', async ({ page }) => {
  test.setTimeout(120_000)
  await login(page, users.hr)
  const drawer = await openPerson(page, TARGET)
  const input = drawer.getByTestId('photo-input')

  // Uzantısı PNG ama içeriği metin: sunucu imza denetimiyle reddeder.
  const rejected = page.waitForResponse((r) => r.url().includes('/photo') && r.request().method() === 'PUT')
  await input.setInputFiles({ name: 'sahte.png', mimeType: 'image/png', buffer: Buffer.from('bu bir resim değil') })
  expect((await rejected).status()).toBe(400)
  await expect(drawer.getByRole('button', { name: 'Fotoğraf yükle' })).toBeVisible()

  // Geçerli PNG: yüklenir ve avatar görsel olarak gösterilir.
  const accepted = page.waitForResponse((r) => r.url().includes('/photo') && r.request().method() === 'PUT')
  await input.setInputFiles({ name: 'foto.png', mimeType: 'image/png', buffer: PNG })
  expect((await accepted).status()).toBe(200)
  await expect(page.getByText('Fotoğraf güncellendi.')).toBeVisible()
  await expect(drawer.getByRole('button', { name: 'Fotoğrafı değiştir' })).toBeVisible()
  await expect(drawer.locator('img[src^="blob:"]').first()).toBeVisible()

  // Temizlik: demo veri eski hâline döner.
  await drawer.getByRole('button', { name: 'Kaldır' }).click()
  await expect(page.getByText('Fotoğraf kaldırıldı.')).toBeVisible()
  await expect(drawer.getByRole('button', { name: 'Fotoğraf yükle' })).toBeVisible()
  await expect(drawer.locator('img[src^="blob:"]')).toHaveCount(0)
})
