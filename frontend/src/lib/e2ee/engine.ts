import type OlmNs from '@matrix-org/olm'
import { withTabLock } from './lock'

/**
 * Uçtan uca şifreleme motoru. Protokolü biz yazmıyoruz: Olm (Double Ratchet, libolm) kullanılır; burası yalnızca
 * anahtar/oturum yaşam döngüsünü ve saklamayı yönetir. Özel anahtarlar bu cihazı terk etmez.
 *
 * Saklama notu: Olm hesabı ve oturumları, cihazda rastgele üretilen bir anahtarla "pickle" edilip IndexedDB'de durur.
 * Bu anahtar da aynı depodadır; yani kapalı diskteki/yedekteki veriye karşı koruma sağlar ama sayfada çalışan kötü amaçlı
 * bir betiğe (XSS) karşı sağlamaz. Bu yüzden CSP sıkı tutulur ve üçüncü taraf betik yüklenmez.
 */
export type Olm = typeof OlmNs

export interface KV {
  get<T>(key: string): Promise<T | undefined>
  set(key: string, value: unknown): Promise<void>
  del(key: string): Promise<void>
  clear(): Promise<void>
}

export interface PublishKey { keyId: string; key: string }
export interface Target { deviceId: string; identityKey: string; oneTimeKey?: string | null }
export interface Envelope { deviceId: string; type: number; ciphertext: string }

export type E2eeErrorCode = 'NO_ONE_TIME_KEY' | 'UNDECRYPTABLE' | 'DEVICE_GONE'

export class E2eeError extends Error {
  code: E2eeErrorCode
  constructor(code: E2eeErrorCode, message: string) { super(message); this.code = code }
}

const randomKey = () => {
  const b = crypto.getRandomValues(new Uint8Array(32))
  return btoa(String.fromCharCode(...b))
}

export class E2eeEngine {
  private account!: OlmNs.Account
  private pickleKey = ''
  private chain: Promise<unknown> = Promise.resolve()

  private olm: Olm
  private kv: KV
  private lockName?: string

  /** `lockName` verilirse `serial` işlemleri aynı tarayıcının diğer sekmeleriyle de sıraya girer. */
  constructor(olm: Olm, kv: KV, lockName?: string) { this.olm = olm; this.kv = kv; this.lockName = lockName }

  /** Eşzamanlı çağrılar sıraya alınır: bir mesaj iki kez çözülmeye çalışılırsa ratchet ilerler ve ikinci deneme başarısız olur. */
  serial<T>(fn: () => Promise<T>): Promise<T> {
    const { lockName } = this
    const locked = lockName ? () => withTabLock(lockName, async () => { await this.reload(); return fn() }) : fn
    const run = this.chain.then(locked, locked)
    this.chain = run.catch(() => undefined)
    return run
  }

  async init(): Promise<void> {
    this.pickleKey = (await this.kv.get<string>('pickleKey')) ?? ''
    if (!this.pickleKey) { this.pickleKey = randomKey(); await this.kv.set('pickleKey', this.pickleKey) }
    this.account = new this.olm.Account()
    const stored = await this.kv.get<string>('account')
    if (stored) this.account.unpickle(this.pickleKey, stored)
    else { this.account.create(); await this.saveAccount() }
  }

  /** Başka bir sekme hesabı değiştirmiş olabilir: kilit alınınca saklanan son hâl yüklenir, yoksa eski kopya onun üzerine yazılırdı. */
  private async reload() {
    const stored = await this.kv.get<string>('account')
    const pickleKey = await this.kv.get<string>('pickleKey')
    const fresh = new this.olm.Account()
    try {
      if (!stored || !pickleKey) throw new Error('hesap yok')
      fresh.unpickle(pickleKey, stored)
      if (fresh.identity_keys() !== this.account.identity_keys()) throw new Error('hesap değişti')
    } catch {
      fresh.free()
      throw new E2eeError('DEVICE_GONE', 'Bu tarayıcının mesaj anahtarları başka bir sekmede silindi. Sayfayı yenileyiniz.')
    }
    this.account.free()
    this.account = fresh
    this.pickleKey = pickleKey
  }

  private saveAccount = () => this.kv.set('account', this.account.pickle(this.pickleKey))

  identity(): { curve25519: string; ed25519: string } {
    return JSON.parse(this.account.identity_keys())
  }

  /** İnsanın karşılaştırabileceği parmak izi: kimlik anahtarı 4'lü gruplarla. */
  static fingerprint(identityKey: string): string {
    return identityKey.replace(/=+$/, '').match(/.{1,4}/g)?.join(' ') ?? identityKey
  }

  get maxKeys() { return this.account.max_number_of_one_time_keys() }

  /** Yayımlanacak yeni tek kullanımlık anahtarlar üretir. Sunucu kabul edince <see cref="markPublished"/> çağrılmalıdır. */
  async generateOneTimeKeys(n: number): Promise<PublishKey[]> {
    this.account.generate_one_time_keys(n)
    await this.saveAccount()
    return this.unpublishedKeys()
  }

  /** Üretilmiş ama sunucunun aldığı doğrulanmamış anahtarlar (ör. yükleme yanıtı kayboldu). */
  unpublishedKeys(): PublishKey[] {
    const keys = JSON.parse(this.account.one_time_keys()).curve25519 as Record<string, string>
    return Object.entries(keys).map(([keyId, key]) => ({ keyId, key }))
  }

  async markPublished() {
    this.account.mark_keys_as_published()
    await this.saveAccount()
  }

  // ------------------------------------------------------------ oturumlar
  private async sessions(identityKey: string): Promise<string[]> {
    return (await this.kv.get<string[]>(`sessions:${identityKey}`)) ?? []
  }

  async hasSession(identityKey: string) {
    return (await this.sessions(identityKey)).length > 0
  }

  private load(pickled: string) {
    const s = new this.olm.Session()
    s.unpickle(this.pickleKey, pickled)
    return s
  }

  /** Hedef cihazlar için düz metni şifreler. Oturumu olmayan cihaz için tek kullanımlık anahtar gerekir. */
  async encrypt(plaintext: string, targets: Target[]): Promise<Envelope[]> {
    const out: Envelope[] = []
    for (const t of targets) {
      const list = await this.sessions(t.identityKey)
      let session: OlmNs.Session
      if (list.length > 0) session = this.load(list[0])
      else {
        if (!t.oneTimeKey) throw new E2eeError('NO_ONE_TIME_KEY', 'Alıcının cihazında oturum başlatmak için anahtar kalmadı.')
        session = new this.olm.Session()
        session.create_outbound(this.account, t.identityKey, t.oneTimeKey)
      }
      try {
        const m = session.encrypt(plaintext)
        const rest = list.slice(1)
        await this.kv.set(`sessions:${t.identityKey}`, [session.pickle(this.pickleKey), ...rest])
        out.push({ deviceId: t.deviceId, type: m.type, ciphertext: m.body })
      } finally { session.free() }
    }
    return out
  }

  /** Gelen zarfı çözer. Ön anahtar mesajı (type 0) yeni bir gelen oturum açar ve kullanılan tek kullanımlık anahtarı tüketir. */
  async decrypt(senderIdentityKey: string, type: number, ciphertext: string): Promise<string> {
    const list = await this.sessions(senderIdentityKey)
    for (let i = 0; i < list.length; i++) {
      const s = this.load(list[i])
      try {
        if (type === 0 && !s.matches_inbound_from(senderIdentityKey, ciphertext)) continue
        const plain = s.decrypt(type, ciphertext)
        await this.kv.set(`sessions:${senderIdentityKey}`, [s.pickle(this.pickleKey), ...list.filter((_, j) => j !== i)])
        return plain
      } catch { /* sıradaki oturumu dene */ } finally { s.free() }
    }
    if (type !== 0) throw new E2eeError('UNDECRYPTABLE', 'Bu mesaj için oturum yok.')
    const s = new this.olm.Session()
    try {
      s.create_inbound_from(this.account, senderIdentityKey, ciphertext)
      const plain = s.decrypt(type, ciphertext)
      // Tek kullanımlık anahtar yalnızca çözme başarılı olunca tüketilir: bozuk bir ön anahtar mesajı anahtarı yakamaz.
      this.account.remove_one_time_keys(s)
      await this.saveAccount()
      await this.kv.set(`sessions:${senderIdentityKey}`, [s.pickle(this.pickleKey), ...list])
      return plain
    } catch {
      throw new E2eeError('UNDECRYPTABLE', 'Mesaj çözülemedi.')
    } finally { s.free() }
  }

  /** Bu cihazın tüm anahtar ve oturumlarını siler (cihaz sunucudan kaldırıldığında ya da çıkışta). Geri alınamaz. */
  async wipe() {
    await this.kv.clear()
  }
}

// ------------------------------------------------------------ saklama
export function memoryKV(): KV {
  const m = new Map<string, unknown>()
  return {
    // IndexedDB gibi her okumada kopya verir
    get: async <T,>(k: string) => structuredClone(m.get(k)) as T | undefined,
    set: async (k, v) => { m.set(k, structuredClone(v)) },
    del: async (k) => { m.delete(k) },
    clear: async () => { m.clear() },
  }
}

/** Kullanıcı başına ayrı IndexedDB: aynı tarayıcıda iki kullanıcının anahtarları karışmaz. */
export function idbKV(userId: string): KV {
  const open = () => new Promise<IDBDatabase>((resolve, reject) => {
    const r = indexedDB.open(`stajdesk-e2ee-${userId}`, 1)
    r.onupgradeneeded = () => r.result.createObjectStore('kv')
    r.onsuccess = () => resolve(r.result)
    r.onerror = () => reject(r.error)
  })
  const tx = async <T,>(mode: IDBTransactionMode, fn: (s: IDBObjectStore) => IDBRequest<T>) => {
    const db = await open()
    try {
      return await new Promise<T>((resolve, reject) => {
        const r = fn(db.transaction('kv', mode).objectStore('kv'))
        r.onsuccess = () => resolve(r.result)
        r.onerror = () => reject(r.error)
      })
    } finally { db.close() }
  }
  return {
    get: <T,>(k: string) => tx<T | undefined>('readonly', (s) => s.get(k) as IDBRequest<T | undefined>),
    set: async (k, v) => { await tx('readwrite', (s) => s.put(v, k)) },
    del: async (k) => { await tx('readwrite', (s) => s.delete(k)) },
    clear: async () => { await tx('readwrite', (s) => s.clear()) },
  }
}
