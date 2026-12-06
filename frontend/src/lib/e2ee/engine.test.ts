// @vitest-environment node
import Olm from '@matrix-org/olm'
import { beforeAll, describe, expect, it } from 'vitest'
import { E2eeEngine, E2eeError, memoryKV } from './engine'

/** Gerçek Olm (libolm WASM) ile uçtan uca: iki cihaz arasında şifreleme, çözme, ratchet ve hata durumları. */
async function device() {
  const e = new E2eeEngine(Olm, memoryKV())
  await e.init()
  const keys = await e.generateOneTimeKeys(5)
  await e.markPublished()
  return { e, id: e.identity().curve25519, keys }
}

beforeAll(async () => { await Olm.init() })

describe('E2eeEngine (Olm)', () => {
  it('ön anahtar mesajıyla oturum açar, iki yönde şifreler ve düz metin zarfa sızmaz', async () => {
    const alice = await device()
    const bob = await device()
    const [env] = await alice.e.encrypt('Merhaba Bob, gizli: 4242', [{ deviceId: 'bob1', identityKey: bob.id, oneTimeKey: bob.keys[0].key }])
    expect(env.type).toBe(0) // ön anahtar mesajı
    expect(env.ciphertext).not.toContain('4242')
    expect(await bob.e.decrypt(alice.id, env.type, env.ciphertext)).toBe('Merhaba Bob, gizli: 4242')

    // Bob yanıtlar: anahtar gerekmez (oturum var)
    const [reply] = await bob.e.encrypt('Selam Alice', [{ deviceId: 'alice1', identityKey: alice.id }])
    expect(await alice.e.decrypt(bob.id, reply.type, reply.ciphertext)).toBe('Selam Alice')
    // Sonraki mesajlar normal tipte (ratchet ilerledi)
    const [next] = await alice.e.encrypt('Devam', [{ deviceId: 'bob1', identityKey: bob.id }])
    expect(next.type).toBe(1)
    expect(await bob.e.decrypt(alice.id, next.type, next.ciphertext)).toBe('Devam')
  })

  it('aynı mesaj iki kez çözülemez (tekrar oynatma) ve her şifreleme farklıdır', async () => {
    const alice = await device()
    const bob = await device()
    const [first] = await alice.e.encrypt('bir', [{ deviceId: 'b', identityKey: bob.id, oneTimeKey: bob.keys[0].key }])
    await bob.e.decrypt(alice.id, first.type, first.ciphertext)
    const [m2a] = await alice.e.encrypt('aynı', [{ deviceId: 'b', identityKey: bob.id }])
    const [m2b] = await alice.e.encrypt('aynı', [{ deviceId: 'b', identityKey: bob.id }])
    expect(m2a.ciphertext).not.toBe(m2b.ciphertext)
    await bob.e.decrypt(alice.id, m2a.type, m2a.ciphertext)
    await expect(bob.e.decrypt(alice.id, m2a.type, m2a.ciphertext)).rejects.toBeInstanceOf(E2eeError)
  })

  it('kurcalanan mesaj ve yanlış gönderici kimliği reddedilir', async () => {
    const alice = await device()
    const bob = await device()
    const eve = await device()
    const [env] = await alice.e.encrypt('gizli', [{ deviceId: 'b', identityKey: bob.id, oneTimeKey: bob.keys[0].key }])
    const tampered = env.ciphertext.slice(0, -4) + (env.ciphertext.endsWith('AAAA') ? 'BBBB' : 'AAAA')
    await expect(bob.e.decrypt(alice.id, env.type, tampered)).rejects.toBeInstanceOf(E2eeError)
    await expect(bob.e.decrypt(eve.id, env.type, env.ciphertext)).rejects.toBeInstanceOf(E2eeError) // Alice'in mesajı Eve'den gelmiş gibi
    // Üçüncü kişi (Eve) mesajı okuyamaz
    await expect(eve.e.decrypt(alice.id, env.type, env.ciphertext)).rejects.toBeInstanceOf(E2eeError)
    expect(await bob.e.decrypt(alice.id, env.type, env.ciphertext)).toBe('gizli') // gerçek alıcı hâlâ okuyabilir
  })

  it('oturum yokken anahtar verilmezse açık hata verir; tek kullanımlık anahtar tüketilir', async () => {
    const alice = await device()
    const bob = await device()
    await expect(alice.e.encrypt('x', [{ deviceId: 'b', identityKey: bob.id }])).rejects.toMatchObject({ code: 'NO_ONE_TIME_KEY' })
    const otk = bob.keys[0].key
    const [env] = await alice.e.encrypt('ilk', [{ deviceId: 'b', identityKey: bob.id, oneTimeKey: otk }])
    await bob.e.decrypt(alice.id, env.type, env.ciphertext)
    // Aynı tek kullanımlık anahtarla ikinci bir gönderici oturum açamaz (anahtar tüketildi)
    const carol = await device()
    const [again] = await carol.e.encrypt('ikinci', [{ deviceId: 'b', identityKey: bob.id, oneTimeKey: otk }])
    await expect(bob.e.decrypt(carol.id, again.type, again.ciphertext)).rejects.toBeInstanceOf(E2eeError)
  })

  it('çoklu cihaz: aynı mesaj her hedef için ayrı zarfa şifrelenir', async () => {
    const alice = await device()
    const bob1 = await device()
    const bob2 = await device()
    const envs = await alice.e.encrypt('herkese', [
      { deviceId: 'b1', identityKey: bob1.id, oneTimeKey: bob1.keys[0].key },
      { deviceId: 'b2', identityKey: bob2.id, oneTimeKey: bob2.keys[0].key },
    ])
    expect(envs.map((e) => e.deviceId)).toEqual(['b1', 'b2'])
    expect(envs[0].ciphertext).not.toBe(envs[1].ciphertext)
    expect(await bob1.e.decrypt(alice.id, envs[0].type, envs[0].ciphertext)).toBe('herkese')
    expect(await bob2.e.decrypt(alice.id, envs[1].type, envs[1].ciphertext)).toBe('herkese')
    await expect(bob1.e.decrypt(alice.id, envs[1].type, envs[1].ciphertext)).rejects.toBeInstanceOf(E2eeError) // başka cihazın zarfı
  })

  it('durum depodan geri yüklenir: yeniden açılan cihaz oturumu sürdürür', async () => {
    const kv = memoryKV()
    const alice = await device()
    const bob1 = new E2eeEngine(Olm, kv)
    await bob1.init()
    const keys = await bob1.generateOneTimeKeys(2)
    await bob1.markPublished()
    const bobId = bob1.identity().curve25519
    const [env] = await alice.e.encrypt('önce', [{ deviceId: 'b', identityKey: bobId, oneTimeKey: keys[0].key }])
    await bob1.decrypt(alice.id, env.type, env.ciphertext)

    const bob2 = new E2eeEngine(Olm, kv) // sayfa yenilendi
    await bob2.init()
    expect(bob2.identity().curve25519).toBe(bobId)
    const [m] = await alice.e.encrypt('sonra', [{ deviceId: 'b', identityKey: bobId }])
    expect(await bob2.decrypt(alice.id, m.type, m.ciphertext)).toBe('sonra')
  })

  it('parmak izi biçimi 4\'lü gruplardır', () => {
    expect(E2eeEngine.fingerprint('abcdefghijkl')).toBe('abcd efgh ijkl')
  })
})
