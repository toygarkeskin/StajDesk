import { isNewer, parseVersion } from './version'

/**
 * Yeni sürüm kontrolü: yayımlanmış sürüm /version.json'dan (derlemede üretilir, önbelleğe alınmaz) okunur ve
 * çalışan istemcinin sürümüyle karşılaştırılır. Yalnızca KESİN daha yeni bir sürümde bildirim gösterilir.
 * Bu modül yalnızca istemci arayüzünün sürümüyle ilgilenir; sunucu dağıtımı, veritabanı şeması ya da
 * şifreleme anahtarı sürümüyle bir ilgisi yoktur ve bunları tarayıcıdan tetiklemez.
 */
export interface RemoteVersion { version: string; releasedAt?: string }

export const DISMISSED_KEY = 'stajdesk-update-dismissed'
export const ATTEMPT_KEY = 'stajdesk-update-attempt'
/** Aynı sekmede iki kontrol arası en az süre (sekmeye dönüş gibi tetikleyicilerde gereksiz istek olmasın). */
export const MIN_CHECK_INTERVAL_MS = 5 * 60_000
/** Sekme açık kaldıkça yapılan düzenli kontrol aralığı. */
export const POLL_INTERVAL_MS = 30 * 60_000

type Store = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>

function safe<T>(fn: () => T, fallback: T): T {
  try { return fn() } catch { return fallback } // gizli mod / depolama kapalı
}

/** Sunucudaki yayımlanmış sürümü okur. Ağ/ayrıştırma hatasında null döner: bildirim gösterilmez, uygulama etkilenmez. */
export async function fetchRemoteVersion(signal?: AbortSignal): Promise<RemoteVersion | null> {
  try {
    const res = await fetch('/version.json', { cache: 'no-store', headers: { 'cache-control': 'no-cache' }, signal })
    if (!res.ok) return null
    const body = (await res.json()) as Partial<RemoteVersion>
    if (typeof body.version !== 'string' || !parseVersion(body.version)) return null
    return { version: body.version, releasedAt: typeof body.releasedAt === 'string' ? body.releasedAt : undefined }
  } catch {
    return null
  }
}

/** Bildirim gösterilsin mi: yayımlanan sürüm çalışandan yeni ve kullanıcı bu sürüme "Hayır" dememiş olmalı. */
export const shouldOffer = (local: string, remote: string, dismissed: string | null) => isNewer(remote, local) && dismissed !== remote

export const readDismissed = (store: Store = localStorage) => safe(() => store.getItem(DISMISSED_KEY), null)
export const writeDismissed = (version: string, store: Store = localStorage) => safe(() => store.setItem(DISMISSED_KEY, version), undefined)

interface Attempt { version: string; count: number }

function readAttempt(store: Store): Attempt | null {
  return safe(() => {
    const raw = store.getItem(ATTEMPT_KEY)
    if (!raw) return null
    const a = JSON.parse(raw) as Attempt
    return typeof a.version === 'string' && Number.isInteger(a.count) ? a : null
  }, null)
}
export const clearAttempt = (store: Store = sessionStorage) => safe(() => store.removeItem(ATTEMPT_KEY), undefined)

/** Sayfa yönlendirmeleri tek yerde: testlerde taklit edilebilsin (jsdom location.reload'u uygulamaz). */
export const navigation = {
  reload: () => window.location.reload(),
  replace: (url: string) => window.location.replace(url),
}

export type UpdateStep = 'reload' | 'reload-bust' | 'give-up'

/**
 * "Evet" denince atılacak adım. 1. deneme normal yenileme; yeni sürüm yine yüklenmediyse (eski önbellek) 2. deneme
 * adrese sürüm parametresi ekleyerek yeniler; ondan sonra vazgeçilir. Böylece sonsuz yenileme döngüsü olmaz.
 */
export function startUpdate(target: string, store: Store = sessionStorage): UpdateStep {
  const prev = readAttempt(store)
  const count = prev?.version === target ? prev.count : 0
  if (count >= 2) return 'give-up'
  safe(() => store.setItem(ATTEMPT_KEY, JSON.stringify({ version: target, count: count + 1 } satisfies Attempt)), undefined)
  return count === 0 ? 'reload' : 'reload-bust'
}

/**
 * Yenilemeden sonra yeni sürümün gerçekten yüklenip yüklenmediğini doğrular (saf işlev, depoyu değiştirmez):
 *  - updatedTo: çalışan sürüm hedefe ulaştı
 *  - failed: iki denemeden sonra hâlâ eski sürüm çalışıyor
 */
export function verifyAfterReload(local: string, store: Store = sessionStorage): { updatedTo?: string; failed?: string } {
  const a = readAttempt(store)
  if (!a) return {}
  if (!isNewer(a.version, local)) return { updatedTo: a.version }
  return a.count >= 2 ? { failed: a.version } : {}
}
