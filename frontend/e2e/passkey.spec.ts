import { expect, test } from '@playwright/test'
import { demoPassword, login, users } from './helpers'

/**
 * Passkey (WebAuthn) uçtan uca: tarayıcının sanal doğrulayıcısıyla (CDP) kayıt → parolasız giriş → silme.
 * Gerçek parmak izi/PIN donanımı gerekmez; sunucu tarafı imza, kaynak (origin) ve RP kimliği doğrulaması gerçektir.
 * Not: Edge/Chromium'a özgüdür (CDP `WebAuthn` alanı).
 */
test('passkey: kaydet → parola yazmadan giriş yap → sil', async ({ page, context, browserName }) => {
  test.skip(browserName !== 'chromium', 'Sanal doğrulayıcı yalnızca Chromium tabanlı tarayıcıda var')
  test.setTimeout(120_000)

  const cdp = await context.newCDPSession(page)
  await cdp.send('WebAuthn.enable')
  await cdp.send('WebAuthn.addVirtualAuthenticator', {
    options: {
      protocol: 'ctap2',
      transport: 'internal',
      hasResidentKey: true, // kullanıcı adı yazmadan giriş (keşfedilebilir kimlik bilgisi)
      hasUserVerification: true,
      isUserVerified: true, // biyometrik/PIN doğrulaması başarılı
      automaticPresenceSimulation: true,
    },
  })

  const name = `E2E sanal passkey ${Date.now()}`
  await login(page, users.employee)
  await page.goto('/profile?tab=security')
  await page.getByLabel('Passkey adı').fill(name)
  await page.getByLabel('Passkey eklemek için mevcut parolanız').fill(demoPassword())
  await page.getByRole('button', { name: 'Passkey ekle' }).click()
  await expect(page.getByText('Passkey eklendi.')).toBeVisible()
  await expect(page.getByRole('list', { name: "Kayıtlı passkey'ler" }).getByText(name)).toBeVisible()

  // Oturumu düşür ve yalnızca passkey ile gir (parola ve e-posta kodu yok).
  await context.clearCookies()
  await page.goto('/login')
  await page.getByRole('button', { name: 'Passkey ile giriş yap' }).click()
  await page.waitForURL((u) => !u.pathname.startsWith('/login'))

  // Temizlik: eklenen passkey silinir (diğer testler ve demo veri bozulmaz).
  await page.goto('/profile?tab=security')
  await page.getByRole('button', { name: `${name} passkey'ini sil` }).click()
  await page.getByRole('button', { name: 'Sil', exact: true }).click()
  await expect(page.getByText('Passkey silindi.')).toBeVisible()
  await expect(page.getByText(name)).toHaveCount(0)
})
