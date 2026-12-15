import { expect, test } from '@playwright/test'
import { login, watchHealth } from './helpers'

test('kayıt: yeni kullanıcı hesap açar ve kodla giriş yapar; yabancı alan adı reddedilir', async ({ page }) => {
  const problems = watchHealth(page)
  const stamp = Date.now()
  const email = `kayit.${stamp}@devoplus.local`
  const password = `Kayit-${stamp}a` // yalnız bu testte açılan hesabın parolası

  await page.goto('/login')
  await page.getByRole('link', { name: 'Kayıt olun' }).click()
  await page.getByLabel('Ad', { exact: true }).fill('Kayıt')
  await page.getByLabel('Soyad', { exact: true }).fill('Denemesi')
  await page.getByLabel('E-posta').fill(`kayit.${stamp}@baska.com`)
  await page.getByLabel('Parola', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Kayıt ol' }).click()
  await expect(page.getByRole('alert')).toContainText('@devoplus.local')

  await page.getByLabel('E-posta').fill(email)
  await page.getByRole('button', { name: 'Kayıt ol' }).click()
  await expect(page).toHaveURL(/\/login$/)

  await login(page, email, password)
  expect(problems).toEqual([])
})
