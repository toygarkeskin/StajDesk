// @vitest-environment node
import Olm from '@matrix-org/olm'
import { beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../api'
import { E2eeClient } from './client'
import { E2eeEngine, memoryKV } from './engine'

/** Aynı tarayıcının iki sekmesi: ortak depo (memoryKV), ayrı istemciler, sahte sunucu. */
const server = {
  devices: [] as { id: string; identityKey: string }[],
  keys: new Map<string, string>(),
  unclaimed: 0,
  loseNextKeyResponse: false,
  inbox: [] as { id: number; senderId: string; senderIdentityKey: string; type: number; ciphertext: string; createdAt: string }[],
}
const delay = () => new Promise((r) => setTimeout(r, Math.random() * 8))

beforeAll(async () => { await Olm.init() })

beforeEach(() => {
  Object.assign(server, { devices: [], keys: new Map(), unclaimed: 0, loseNextKeyResponse: false, inbox: [] })
  // Tarayıcının sekmeler arası kilidi (Web Locks)
  const chains = new Map<string, Promise<unknown>>()
  vi.stubGlobal('navigator', {
    userAgent: 'test',
    locks: {
      request: (name: string, fn: () => Promise<unknown>) => {
        const run = (chains.get(name) ?? Promise.resolve()).then(fn, fn)
        chains.set(name, run.catch(() => undefined))
        return run
      },
    },
  })
  vi.spyOn(api, 'get').mockImplementation((async (url: string, params?: { after?: number }) => {
    await delay()
    if (url.endsWith('/key-count')) return server.unclaimed
    if (url === '/e2ee/devices') return [...server.devices]
    return server.inbox.filter((i) => i.id > (params?.after ?? 0))
  }) as never)
  vi.spyOn(api, 'post').mockImplementation((async (url: string, body?: never) => {
    await delay()
    if (url === '/e2ee/devices') {
      const d = { id: `d${server.devices.length + 1}`, identityKey: (body as unknown as { identityKey: string }).identityKey }
      server.devices.push(d)
      return d
    }
    if (url.endsWith('/keys')) {
      for (const k of (body as unknown as { keys: { keyId: string; key: string }[] }).keys) {
        const known = server.keys.get(k.keyId)
        if (known && known !== k.key) throw new Error('Bu anahtar kimliği daha önce kullanıldı.')
        if (!known) { server.keys.set(k.keyId, k.key); server.unclaimed++ }
      }
      if (server.loseNextKeyResponse) { server.loseNextKeyResponse = false; throw new Error('bağlantı koptu') }
      return server.unclaimed
    }
    return undefined
  }) as never)
})

describe('iki sekmede şifreli mesajlaşma', () => {
  it('aynı anda açılan iki sekme tek cihaz kaydeder', async () => {
    const kv = memoryKV()
    const [a, b] = await Promise.all([E2eeClient.create('bob', Olm, kv), E2eeClient.create('bob', Olm, kv)])
    expect(server.devices).toHaveLength(1)
    expect(a.deviceId).toBe(b.deviceId)
    expect(server.unclaimed).toBe(50)
  })

  it('her iki sekme de gelen mesajları okur, hiçbiri çözülemedi diye kalmaz', async () => {
    const kv = memoryKV()
    const tab1 = await E2eeClient.create('bob', Olm, kv)
    const tab2 = await E2eeClient.create('bob', Olm, kv)
    const bobKey = server.devices[0].identityKey
    const alice = new E2eeEngine(Olm, memoryKV())
    await alice.init()
    const aliceKey = alice.identity().curve25519
    const say = async (id: number) => {
      const [e] = await alice.encrypt(JSON.stringify({ v: 1, from: 'alice', to: 'bob', body: `mesaj ${id}` }), [{ deviceId: 'd1', identityKey: bobKey, oneTimeKey: [...server.keys.values()][0] }])
      server.inbox.push({ id, senderId: 'alice', senderIdentityKey: aliceKey, type: e.type, ciphertext: e.ciphertext, createdAt: '' })
    }
    await say(1)
    await tab1.sync('alice')
    const [reply] = await tab1.engine.encrypt('yanıt', [{ deviceId: 'a', identityKey: aliceKey }])
    await alice.decrypt(bobKey, reply.type, reply.ciphertext) // bundan sonra mesajlar normal türde

    for (let i = 2; i <= 20; i++) {
      await say(i)
      await Promise.all([tab1.sync('alice'), tab2.sync('alice')])
    }

    const { messages } = await tab2.thread('alice')
    expect(messages.map((m) => m.body)).toEqual(Array.from({ length: 20 }, (_, i) => `mesaj ${i + 1}`))
  })

  it('anahtarlar başka sekmede silinince eski anahtarları geri yazmaz, açık hata verir', async () => {
    const kv = memoryKV()
    const tab = await E2eeClient.create('bob', Olm, kv)
    await kv.clear()
    await expect(tab.sync('alice')).rejects.toMatchObject({ code: 'DEVICE_GONE' })
    expect(await kv.get('account')).toBeUndefined()
  })
})

describe('anahtar yükleme', () => {
  it('yanıtı kaybolan yüklemeden sonra mesajlaşma kilitlenmez', async () => {
    const kv = memoryKV()
    server.loseNextKeyResponse = true
    await expect(E2eeClient.create('bob', Olm, kv)).rejects.toThrow('bağlantı koptu')
    server.unclaimed = 10 // zamanla kullanıldı

    await E2eeClient.create('bob', Olm, kv)

    expect(server.unclaimed).toBe(50)
    expect(server.devices).toHaveLength(1)
  })

  it('sunucuya hiç ulaşmayan yükleme yinelenince anahtar birikmez', async () => {
    const kv = memoryKV()
    const engine = new E2eeEngine(Olm, kv)
    await engine.init()
    await engine.generateOneTimeKeys(50)

    await E2eeClient.create('bob', Olm, kv)

    expect(server.keys.size).toBe(50)
  })
})
