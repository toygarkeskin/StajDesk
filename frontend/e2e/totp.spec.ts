import { createHmac } from 'node:crypto'
import { expect, test, type Page } from '@playwright/test'
import { demoPassword, login, users } from './helpers'

/** Telefondaki uygulamanın yaptığı hesap (RFC 6238). `ahead`: kaç 30 saniyelik adım sonrası. */
function appCode(secret: string, ahead = 0) {
  const bits = [...secret].map((c) => 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.indexOf(c).toString(2).padStart(5, '0')).join('')
  const key = Buffer.from(bits.match(/.{8}/g)!.map((b) => parseInt(b, 2)))
  const counter = Buffer.alloc(8)
  counter.writeBigInt64BE(BigInt(Math.floor(Date.now() / 30_000) + ahead))
  const mac = createHmac('sha1', key).update(counter).digest()
  return String((mac.readUInt32BE(mac[19] & 15) & 0x7fffffff) % 1_000_000).padStart(6, '0')
}

async function passwordStep(page: Page) {
  await page.context().clearCookies()
  await page.goto('/login')
  await page.getByLabel('E-posta').fill(users.store)
  await page.getByLabel('Parola', { exact: true }).fill(demoPassword())
  await page.getByRole('button', { name: 'Giriş yap', exact: true }).click()
  await expect(page.getByText('Doğrulama uygulamanızı açın')).toBeVisible()
}

test('doğrulama uygulaması: kur → uygulama koduyla gir → yedek kodla gir → kapat', async ({ page }) => {
  test.setTimeout(120_000)
  const inApp = () => page.waitForURL((u) => !u.pathname.startsWith('/login'))

  await login(page, users.store)
  await page.goto('/profile?tab=security')
  await page.getByRole('button', { name: 'Kurulumu başlat' }).click()
  await page.getByLabel('Mevcut parolanız', { exact: true }).fill(demoPassword())
  await page.getByRole('button', { name: 'Devam et' }).click()
  const secret = (await page.getByTestId('totp-secret').innerText()).replace(/\s/g, '')
  await page.getByLabel(/6 haneli kod/).fill(appCode(secret))
  await page.getByRole('button', { name: 'Doğrula ve aç' }).click()
  const codes = page.getByRole('list', { name: 'Yedek kodlar' }).getByRole('listitem')
  await expect(codes).toHaveCount(10)
  const recovery = await codes.first().innerText()

  // Kurulumda kullanılan kod tekrar geçmez; sıradaki adımın kodu (saat sapması payı) beklemeden geçer.
  await passwordStep(page)
  await page.getByLabel('1. hane').fill(appCode(secret, 1))
  await inApp()

  await passwordStep(page)
  await page.getByRole('button', { name: 'Telefonum yanımda değil' }).click()
  await page.getByLabel('Yedek kod').fill(recovery)
  await page.getByRole('button', { name: 'Doğrula ve giriş yap' }).click()
  await inApp()

  // Temizlik: diğer testler bu hesapla e-posta koduyla girer.
  await page.goto('/profile?tab=security')
  await expect(page.getByText('9 yedek kod kaldı')).toBeVisible()
  await page.getByRole('button', { name: 'Kapat', exact: true }).click()
  await page.getByLabel('Mevcut parolanız', { exact: true }).fill(demoPassword())
  await page.getByRole('button', { name: 'Kapat', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Kurulumu başlat' })).toBeVisible()
})
