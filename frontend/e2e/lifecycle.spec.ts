import { expect, test, type Page } from '@playwright/test'
import { login, users, waitForLoginCode } from './helpers'

/**
 * Hesap yaşam döngüsü (joiner → mover → leaver), arayüzden gerçekten kaydederek. Her çalıştırmada yeni bir geçici
 * kullanıcı oluşturulur; demo hesaplara dokunulmaz. Kullanıcı ayrı bir tarayıcı bağlamında açık kalır: departman
 * değişince oturumu yenilenerek sürer, devre dışı bırakılınca düşer ve yeniden giriş yapamaz.
 */
test('yaşam döngüsü: oluştur → ilk giriş → rol + departman değişikliği → devre dışı', async ({ browser }) => {
  test.setTimeout(240_000)
  const stamp = Date.now()
  const email = `e2e.gecici.${stamp}@devoplus.local`
  const lastName = `Geçici${stamp}`
  const newPassword = `Yeni-Parola-${stamp}a`

  const adminCtx = await browser.newContext()
  const userCtx = await browser.newContext()
  const admin = await adminCtx.newPage()
  const user = await userCtx.newPage()

  // 1) Joiner: hesap oluşturulur, geçici parola bir kez gösterilir.
  await login(admin, users.admin)
  await admin.goto('/admin/users')
  await admin.getByRole('button', { name: 'Kullanıcı oluştur' }).click()
  // Erişilebilir ad ile (görsel "*" zorunlu işareti ekran okuyucudan gizlidir)
  await admin.getByRole('textbox', { name: 'Ad', exact: true }).fill('E2E')
  await admin.getByRole('textbox', { name: 'Soyad', exact: true }).fill(lastName)
  await admin.getByLabel('Kurumsal e-posta').fill(email)
  await admin.getByLabel('Departman / mağaza').selectOption({ label: 'Muhasebe Departmanı' })
  await admin.getByRole('button', { name: 'Hesabı oluştur' }).click()
  const tempDialog = admin.getByRole('dialog').filter({ hasText: 'Geçici parola' })
  const tempPassword = (await tempDialog.locator('.font-mono span.flex-1').innerText()).trim()
  expect(tempPassword.length).toBeGreaterThanOrEqual(10)
  await tempDialog.getByRole('button', { name: 'Anladım' }).click()

  // 2) İlk giriş: geçici parola + e-posta kodu → zorunlu parola belirleme → portal.
  await user.goto('/login')
  await user.getByLabel('E-posta').fill(email)
  await user.getByLabel('Parola', { exact: true }).fill(tempPassword)
  const since = Date.now()
  await user.getByRole('button', { name: 'Giriş yap', exact: true }).click()
  await expect(user.getByText('E-postanızı kontrol edin')).toBeVisible()
  await user.getByLabel('1. hane').fill(await waitForLoginCode(user.request, email, since))
  await expect(user).toHaveURL(/\/set-password$/)
  await user.getByLabel('Mevcut / geçici parola').fill(tempPassword)
  await user.getByLabel('Yeni parola', { exact: true }).fill(newPassword)
  await user.getByLabel('Yeni parola (tekrar)').fill(newPassword)
  await user.getByRole('button', { name: 'Parolayı kaydet' }).click()
  await user.waitForURL((u) => !/\/(login|set-password)/.test(u.pathname))

  // 3) Mover: departmana bağlı rol (IT) verilir, sonra departman değişince kaldırılacağı gösterilir ve onaylanır.
  const openDrawer = async (p: Page) => {
    await p.goto('/admin/users')
    await p.getByPlaceholder('Ad, e-posta veya personel no…').fill(email)
    const loaded = p.waitForResponse((r) => /\/api\/users\/[0-9a-f-]{36}$/.test(r.url()) && r.ok())
    await p.getByText(email).first().click()
    await loaded
  }
  await openDrawer(admin)
  await admin.getByRole('tab', { name: 'Roller ve yetki' }).click()
  await admin.getByRole('checkbox', { name: /^IT\b/ }).check()
  await admin.getByRole('button', { name: 'Rolleri kaydet' }).click()
  await expect(admin.getByText('Roller güncellendi.')).toBeVisible()

  await admin.getByRole('tab', { name: 'Bilgiler' }).click()
  const dept = admin.getByLabel('Departman / mağaza')
  await expect(dept).not.toHaveValue('')
  await dept.selectOption({ label: 'Bilgi Teknolojileri ve Dijital Dönüşüm Direktörlüğü' })
  await admin.getByRole('button', { name: 'Kaydet' }).click()
  const mover = admin.getByRole('dialog').filter({ hasText: 'departmanı değişiyor' })
  await expect(mover.getByText('Kaldırılacak roller')).toBeVisible()
  await expect(mover).toContainText('IT')
  await mover.getByRole('button', { name: 'Onayla ve kaydet' }).click()
  await expect(admin.getByText('Kullanıcı güncellendi.')).toBeVisible()
  await admin.getByRole('tab', { name: 'Roller ve yetki' }).click()
  await expect(admin.getByRole('checkbox', { name: /^IT\b/ })).not.toBeChecked()

  // Kullanıcının eski erişim belirteci iptal edildi; oturum yenileme ile sürer (çıkışa düşmez).
  await user.goto('/tickets')
  await expect(user).toHaveURL(/\/tickets/)
  await expect(user.getByRole('navigation', { name: 'Ana menü' })).toBeVisible()

  // 4) Leaver: devredilecek kayıt yok; gerekçe ile devre dışı bırakılır.
  await admin.getByRole('tab', { name: 'Bilgiler' }).click()
  await admin.getByRole('button', { name: 'Devre dışı bırak' }).first().click()
  const leaver = admin.getByRole('dialog').filter({ hasText: 'hesabını devre dışı bırak' })
  await expect(leaver.getByText('Devredilecek açık iş ya da sorumluluk yok.')).toBeVisible()
  await leaver.getByPlaceholder(/İşten ayrılış/).fill('E2E: geçici hesap kapatılıyor')
  await leaver.getByRole('button', { name: 'Devre dışı bırak' }).click()
  await expect(admin.getByText('Hesap devre dışı bırakıldı.')).toBeVisible()
  await expect(admin.getByText(/^Pasif: E2E: geçici hesap kapatılıyor/)).toBeVisible()

  // Açık oturum düşer; yeniden giriş reddedilir.
  await user.goto('/tickets')
  await expect(user).toHaveURL(/\/login/)
  await user.getByLabel('E-posta').fill(email)
  await user.getByLabel('Parola', { exact: true }).fill(newPassword)
  await user.getByRole('button', { name: 'Giriş yap', exact: true }).click()
  await expect(user.getByText(/devre dışı bırakılmıştır/)).toBeVisible()

  await adminCtx.close()
  await userCtx.close()
})
