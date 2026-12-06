/**
 * Uygulama sürümü. Tek kaynak: frontend/package.json "version". Vite derlemede `__APP_VERSION__` olarak gömer;
 * aynı sürüm /version.json dosyasına yazılır ve sürüm geçmişindeki (releases.json) en yeni kayıtla eşleşmek zorundadır.
 * Bu sürüm, API sürümü, veritabanı şeması ya da şifreleme anahtarı sürümüyle ilgisizdir: yalnızca istemci uygulamasının sürümüdür.
 */
declare const __APP_VERSION__: string

export const APP_VERSION: string = typeof __APP_VERSION__ === 'string' ? __APP_VERSION__ : '0.0.0'

const SEMVER = /^(\d+)\.(\d+)\.(\d+)$/

/** "1.2.3" ya da "v1.2.3" → [1,2,3]; geçersizse null (ön sürüm ekleri kabul edilmez). */
export function parseVersion(v: string): [number, number, number] | null {
  const m = SEMVER.exec(v.trim().replace(/^v/i, ''))
  return m ? [Number(m[1]), Number(m[2]), Number(m[3])] : null
}

/** a > b ise pozitif, a < b ise negatif, eşitse 0; iki sürümden biri geçersizse null. */
export function compareVersions(a: string, b: string): number | null {
  const x = parseVersion(a)
  const y = parseVersion(b)
  if (!x || !y) return null
  for (let i = 0; i < 3; i++) if (x[i] !== y[i]) return x[i] - y[i]
  return 0
}

/** `candidate`, `current`'tan kesin olarak yeni mi? Geçersiz sürüm "yeni değil" sayılır (güvenli taraf). */
export const isNewer = (candidate: string, current: string) => (compareVersions(candidate, current) ?? 0) > 0

export const withV = (v: string) => (v.startsWith('v') ? v : `v${v}`)
