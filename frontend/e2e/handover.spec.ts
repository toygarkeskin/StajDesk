import { expect, test } from '@playwright/test'
import { login, users } from './helpers'

/** Yalnızca okur: pencere açılır ve doğrulanır, hesap devre dışı bırakılmaz (demo veri bozulmaz). */
test('devre dışı bırakma: devredilecek kayıtlar gösterilir, devralan seçilmeden onaylanamaz', async ({ page }) => {
  await login(page, users.admin)
  await page.goto('/admin/users')
  // Departman müdürü: bağlı çalışanları ve yönettiği departman vardır (açık talep sayısı gibi hareketli bir veriye bağlı değil).
  await page.getByPlaceholder('Ad, e-posta veya personel no…').fill(users.manager)
  await page.getByText(users.manager).first().click()
  await page.getByRole('button', { name: 'Devre dışı bırak' }).first().click()

  const dialog = page.getByRole('dialog').filter({ hasText: 'hesabını devre dışı bırak' })
  await expect(dialog.getByText('Devredilecek kayıtlar')).toBeVisible()
  await expect(dialog.getByText('Doğrudan bağlı çalışan')).toBeVisible()
  await expect(dialog.getByText('Yönettiği departman')).toBeVisible()
  await expect(dialog.getByText('Devralacak kişi')).toBeVisible()
  await expect(dialog.getByText(/zimmetli cihaz devredilmez/)).toBeVisible()

  // Gerekçe yazılsa bile devralan seçilmeden düğme kapalıdır.
  await dialog.getByPlaceholder(/İşten ayrılış/).fill('Deneme (gönderilmeyecek)')
  await expect(dialog.getByRole('button', { name: 'Devre dışı bırak' })).toBeDisabled()

  await dialog.getByRole('button', { name: 'Vazgeç' }).click()
  await expect(dialog).toHaveCount(0)
})

/** Yalnızca okur: onay penceresi gösterilir ve vazgeçilir; kullanıcı taşınmaz. */
test('departman değişikliği: kalkacak roller ve devredilecekler gösterilir, devralan seçilmeden onaylanamaz', async ({ page }) => {
  await login(page, users.admin)
  await page.goto('/admin/users')
  await page.getByPlaceholder('Ad, e-posta veya personel no…').fill(users.manager)
  await page.getByText(users.manager).first().click()

  await page.locator('select[name="departmentId"]').selectOption({ label: 'Bilgi Teknolojileri ve Dijital Dönüşüm Direktörlüğü' })
  await page.getByRole('button', { name: 'Kaydet' }).click()

  const dialog = page.getByRole('dialog').filter({ hasText: 'departmanı değişiyor' })
  await expect(dialog.getByText('Kaldırılacak roller')).toBeVisible()
  await expect(dialog.getByText('Devredilecek sorumluluklar')).toBeVisible()
  await expect(dialog.getByRole('button', { name: 'Onayla ve kaydet' })).toBeDisabled() // devralan seçilmedi

  await dialog.getByRole('button', { name: 'Vazgeç' }).click()
  await expect(dialog).toHaveCount(0)
})
