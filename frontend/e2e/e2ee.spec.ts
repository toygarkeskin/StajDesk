import { expect, test, type Page } from '@playwright/test'
import { login, users } from './helpers'

const composer = (page: Page) => page.getByPlaceholder('Şifreli mesaj yazın…')

/**
 * Uçtan uca şifreli mesaj, iki ayrı tarayıcı bağlamında (ayrı anahtar depoları):
 * gönder → alıcı çözer → yanıtlar → gönderende "okundu" görünür. Sunucuya giden istekte düz metin bulunmaz.
 */
test('e2ee: iki cihaz arasında mesaj şifreli gider, çözülür ve okundu bilgisi döner', async ({ browser }) => {
  test.setTimeout(180_000)
  const aCtx = await browser.newContext()
  const bCtx = await browser.newContext()
  const a = await aCtx.newPage()
  const b = await bCtx.newPage()

  const sentBodies: string[] = []
  for (const p of [a, b]) p.on('request', (r) => { if (r.method() !== 'GET') sentBodies.push(r.postData() ?? '') })

  // Alıcı önce mesaj sayfasını açar: cihaz anahtarı oluşur ve sunucuya yalnızca açık anahtarlar kaydedilir.
  await login(b, users.manager)
  await b.goto('/messages')
  await expect(b.getByText('Uçtan uca şifreli').first()).toBeVisible()
  await login(a, users.employee)
  await a.goto('/messages')

  const stamp = Date.now()
  const hello = `Gizli deneme mesajı ${stamp}`
  // Seçim, açılır listenin içinden yapılır: sohbet listesinde aynı ad zaten olabilir.
  const picker = a.getByPlaceholder('Yeni sohbet: çalışan ara…')
  await picker.fill('Hakan Bulut')
  const listId = await picker.getAttribute('aria-controls')
  await a.locator(`[id="${listId}"]`).getByRole('button', { name: /Hakan Bulut/ }).click()
  await expect(composer(a)).toBeEnabled({ timeout: 30_000 })
  await composer(a).fill(hello)
  await a.getByRole('button', { name: 'Gönder' }).click()
  await expect(a.getByText(hello).last()).toBeVisible()

  // Alıcı sohbeti açar ve mesajı kendi cihazında çözer.
  await b.goto('/messages')
  await b.getByRole('button', { name: /Ahmet Yılmaz/ }).first().click()
  await expect(b.getByText(hello).last()).toBeVisible({ timeout: 30_000 })

  const reply = `Gizli yanıt ${stamp}`
  await expect(composer(b)).toBeEnabled({ timeout: 30_000 })
  await composer(b).fill(reply)
  await b.getByRole('button', { name: 'Gönder' }).click()
  await expect(a.getByText(reply).last()).toBeVisible({ timeout: 30_000 })

  // Gönderende "okundu" bilgisi görünür.
  // Yalnızca bu mesajın balonu denetlenir (eski tohum mesajlarındaki "okundu" sayılmaz).
  const bubble = a.locator('p.whitespace-pre-wrap', { hasText: hello }).locator('..')
  await expect(bubble).toContainText('· okundu', { timeout: 30_000 })

  // Hiçbir istek gövdesinde mesaj metni yok.
  expect(sentBodies.some((x) => x.includes(hello) || x.includes(reply))).toBe(false)

  await aCtx.close()
  await bCtx.close()
})
