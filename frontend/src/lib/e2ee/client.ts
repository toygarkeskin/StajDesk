import { api, ApiError } from '../api'
import { E2eeEngine, E2eeError, idbKV, type KV, type Olm, type PublishKey, type Target } from './engine'
import { withTabLock } from './lock'

export interface LocalMessage { id: number; senderId: string; body: string; createdAt: string; failed?: boolean }
export interface Thread { cursor: number; messages: LocalMessage[] }
export interface DeviceInfo { id: string; name: string; identityKey: string; signingKey: string; createdAt: string; lastSeenAt?: string | null }
interface ClaimedDevice { deviceId: string; name: string; identityKey: string; signingKey: string; oneTimeKey?: { keyId: string; key: string } | null }
interface InboxItem { id: number; senderId: string; senderDeviceId: string; senderIdentityKey: string; createdAt: string; readAt?: string | null; type: number; ciphertext: string }

const WANTED_KEYS = 50
const LOW_KEYS = 25
/** Sunucu cihaz başına en çok 100 verilmemiş anahtar tutar; stok LOW_KEYS altındayken bu kadarı her zaman sığar. */
const MAX_UPLOAD = 100 - LOW_KEYS

export const UNDECRYPTABLE_TEXT = 'Bu mesaj bu cihazda çözülemedi. (Şifreli mesajlar yalnızca kayıtlı olduğunuz cihazlarda okunur; sonradan eklenen cihaz eski mesajları göremez.)'

/** Olm'u (WASM) tembel yükler: yalnızca mesajlaşma sayfası açılınca indirilir. */
export async function loadOlm(): Promise<Olm> {
  // libolm'un paketlenmiş (ES modülü/strict) sürümü bu genel değişkeni tanımsız bulur ve init'te ReferenceError verir.
  const g = globalThis as { OLM_OPTIONS?: object }
  g.OLM_OPTIONS ??= {}
  const [{ default: Olm }, wasm] = await Promise.all([import('@matrix-org/olm'), import('@matrix-org/olm/olm.wasm?url')])
  await Olm.init({ locateFile: () => wasm.default })
  return Olm
}

function deviceName() {
  const ua = navigator.userAgent
  const browser = /Edg\//.test(ua) ? 'Edge' : /Firefox\//.test(ua) ? 'Firefox' : /Chrome\//.test(ua) ? 'Chrome' : /Safari\//.test(ua) ? 'Safari' : 'Tarayıcı'
  const os = /Windows/.test(ua) ? 'Windows' : /Android/.test(ua) ? 'Android' : /iPhone|iPad/.test(ua) ? 'iOS' : /Mac/.test(ua) ? 'macOS' : /Linux/.test(ua) ? 'Linux' : ''
  return `${browser}${os ? ` · ${os}` : ''}`
}

/** Bu tarayıcı profilinin uçtan uca şifreleme istemcisi: cihaz kaydı, anahtar yenileme, gönderme ve çözme. */
export class E2eeClient {
  readonly userId: string
  readonly engine: E2eeEngine
  readonly deviceId: string
  private kv: KV

  private constructor(userId: string, engine: E2eeEngine, kv: KV, deviceId: string) {
    this.userId = userId
    this.engine = engine
    this.kv = kv
    this.deviceId = deviceId
  }

  static async create(userId: string, olm?: Olm, kv: KV = idbKV(userId)): Promise<E2eeClient> {
    const lib = olm ?? (await loadOlm())
    const lockName = `stajdesk-e2ee-${userId}`
    // Aynı anda açılan iki sekme iki ayrı cihaz kaydetmesin
    const client = await withTabLock(lockName, () => E2eeClient.open(userId, lib, kv, lockName))
    await client.topUpKeys()
    return client
  }

  private static async open(userId: string, lib: Olm, kv: KV, lockName: string): Promise<E2eeClient> {
    for (let attempt = 0; attempt < 2; attempt++) {
      const engine = new E2eeEngine(lib, kv, lockName)
      await engine.init()
      const mine = await api.get<DeviceInfo[]>('/e2ee/devices')
      let deviceId = await kv.get<string>('deviceId')
      if (deviceId && !mine.some((d) => d.id === deviceId)) {
        // Cihaz sunucudan kaldırılmış: eski anahtarlar geçersizdir, temiz başlanır.
        await engine.wipe()
        deviceId = undefined
        continue
      }
      if (!deviceId) {
        const id = engine.identity()
        const d = await api.post<DeviceInfo>('/e2ee/devices', { name: deviceName(), identityKey: id.curve25519, signingKey: id.ed25519 })
        deviceId = d.id
        await kv.set('deviceId', deviceId)
      }
      return new E2eeClient(userId, engine, kv, deviceId)
    }
    throw new Error('Uçtan uca şifreleme başlatılamadı.')
  }

  /** Sunucudaki tek kullanımlık anahtar stoğu azaldıysa yenisini üretip yayımlar. */
  async topUpKeys() {
    await this.engine.serial(async () => {
      let count = await api.get<number>(`/e2ee/devices/${this.deviceId}/key-count`)
      if (count >= LOW_KEYS) return
      // Önceki yüklemenin yanıtı kaybolduysa aynı anahtarlar yeniden gönderilir; sunucu zaten aldıklarını atlar.
      const pending = this.engine.unpublishedKeys()
      if (pending.length > 0) count = await this.publish(pending.slice(0, MAX_UPLOAD))
      if (count < WANTED_KEYS) await this.publish(await this.engine.generateOneTimeKeys(WANTED_KEYS - count))
    })
  }

  /** Anahtarları yükler ve yayımlandı diye işaretler; sunucudaki yeni stok sayısını döner. */
  private async publish(keys: PublishKey[]): Promise<number> {
    const count = await api.post<number>(`/e2ee/devices/${this.deviceId}/keys`, { keys: keys.map((k) => ({ keyId: k.keyId, key: k.key })) })
    await this.engine.markPublished()
    return count
  }

  // ------------------------------------------------------------ yerel sohbet kaydı
  async thread(otherId: string): Promise<Thread> {
    return (await this.kv.get<Thread>(`thread:${otherId}`)) ?? { cursor: 0, messages: [] }
  }

  private async saveThread(otherId: string, t: Thread) {
    t.messages.sort((a, b) => a.id - b.id)
    await this.kv.set(`thread:${otherId}`, t)
  }

  /** Sohbetin son mesajının yerel (çözülmüş) metni; liste önizlemesi için. Sunucu içeriği bilmediği için yalnızca bu cihazda vardır. */
  async preview(otherId: string): Promise<string | null> {
    const t = await this.thread(otherId)
    const last = t.messages.at(-1)
    return last ? (last.failed ? null : last.body) : null
  }

  // ------------------------------------------------------------ alma
  /** Yeni zarfları çeker, çözer, yerel kayda ekler ve okundu bilgisini bildirir. Eşzamanlı çağrılar sıraya girer. */
  sync(otherId: string): Promise<Thread> {
    return this.engine.serial(async () => {
      const t = await this.thread(otherId)
      const items = await api.get<InboxItem[]>(`/e2ee/messages/${otherId}`, { deviceId: this.deviceId, after: t.cursor })
      let inbound = false
      for (const it of items) {
        t.cursor = Math.max(t.cursor, it.id)
        if (t.messages.some((m) => m.id === it.id)) continue
        const msg: LocalMessage = { id: it.id, senderId: it.senderId, body: '', createdAt: it.createdAt }
        try {
          const plain = await this.engine.decrypt(it.senderIdentityKey, it.type, it.ciphertext)
          const p = JSON.parse(plain) as { v: number; from: string; to: string; body: string }
          // İç bağlam sunucunun bildirdiğiyle uyuşmalı: mesaj başka bir sohbete/kişiye kaydırılamaz.
          const expectedTo = it.senderId === this.userId ? otherId : this.userId
          if (p.v !== 1 || p.from !== it.senderId || p.to !== expectedTo || typeof p.body !== 'string') throw new E2eeError('UNDECRYPTABLE', 'bağlam uyuşmuyor')
          msg.body = p.body
        } catch {
          msg.failed = true
          msg.body = UNDECRYPTABLE_TEXT
        }
        if (it.senderId !== this.userId) inbound = true
        t.messages.push(msg)
      }
      await this.saveThread(otherId, t)
      if (inbound) await api.post(`/e2ee/messages/${otherId}/read`)
      return t
    })
  }

  /** Karşı tarafın okuduğu en son (benim gönderdiğim) mesaj kimliği. */
  receipt(otherId: string) { return api.get<number>(`/e2ee/messages/${otherId}/receipt`) }

  // ------------------------------------------------------------ gönderme
  private async targetsFor(userId: string, own: boolean): Promise<Target[]> {
    const list = (own ? await api.get<DeviceInfo[]>('/e2ee/devices') : await api.get<DeviceInfo[]>(`/e2ee/users/${userId}/devices`)).filter((d) => !own || d.id !== this.deviceId)
    const needKeys: string[] = []
    for (const d of list) if (!(await this.engine.hasSession(d.identityKey))) needKeys.push(d.id)
    const claimed = needKeys.length ? await api.post<ClaimedDevice[]>(`/e2ee/users/${userId}/claim`, { deviceIds: needKeys }) : []
    return list.map((d) => ({ deviceId: d.id, identityKey: d.identityKey, oneTimeKey: claimed.find((c) => c.deviceId === d.id)?.oneTimeKey?.key ?? null }))
  }

  async send(otherId: string, body: string): Promise<LocalMessage> {
    const payload = JSON.stringify({ v: 1, from: this.userId, to: otherId, body, ts: new Date().toISOString() })
    for (let attempt = 0; ; attempt++) {
      try {
        return await this.engine.serial(async () => {
          const theirs = await this.targetsFor(otherId, false)
          if (theirs.length === 0) throw new E2eeError('NO_ONE_TIME_KEY', 'Bu kişinin henüz şifreli mesaj alabilen bir cihazı yok. Kişi Mesajlar sayfasını bir kez açtığında mesaj gönderebilirsiniz.')
          const targets = [...theirs, ...(await this.targetsFor(this.userId, true))]
          const envelopes = await this.engine.encrypt(payload, targets)
          const sent = await api.post<{ id: number; createdAt: string }>('/e2ee/messages', { recipientId: otherId, senderDeviceId: this.deviceId, envelopes })
          const t = await this.thread(otherId)
          const m: LocalMessage = { id: sent.id, senderId: this.userId, body, createdAt: sent.createdAt }
          t.messages.push(m)
          await this.saveThread(otherId, t)
          return m
        })
      } catch (e) {
        // Cihaz listesi değişti (yeni cihaz eklendi/kaldırıldı): bir kez yeniden dene.
        if (attempt === 0 && e instanceof ApiError && e.code === 'E2EE_DEVICES_CHANGED') continue
        throw e
      }
    }
  }

  // ------------------------------------------------------------ cihazlar
  myDevices() { return api.get<DeviceInfo[]>('/e2ee/devices') }
  devicesOf(userId: string) { return api.get<DeviceInfo[]>(`/e2ee/users/${userId}/devices`) }

  /** Başka bir cihazı kaldırır. Bu cihazın kendisi kaldırılırsa yerel anahtarlar da silinir. */
  async revoke(deviceId: string) {
    await api.del(`/e2ee/devices/${deviceId}`)
    if (deviceId === this.deviceId) await this.engine.wipe()
  }

  get ownFingerprint() { return E2eeEngine.fingerprint(this.engine.identity().curve25519) }

  /** Tüm yerel şifreleme verisini siler (kaldırılmış cihaz ya da paylaşılan bilgisayar). */
  async wipeLocal() { await this.engine.wipe() }
}
