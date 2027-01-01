#!/usr/bin/env node
// StajDesk yedeği: veritabanı ve yüklenen dosyalar. Çalışan sistemi durdurmaz, veriyi değiştirmez.
//
//   node scripts/backup.mjs                         # ~/StajDesk-yedek klasörüne yazar, 7 günden eski günlük yedekleri siler
//   node scripts/backup.mjs --dir D:/yedek --keep 30
//
// Üretilenler:
//   stajdesk-gunluk-YYYYMMDD-HHMMSS.dump               PostgreSQL (pg_dump özel biçimi)
//   stajdesk-gunluk-YYYYMMDD-HHMMSS-dosyalar.tar.gz    yüklenen dosyalar ve oturum koruma anahtarları
//
// .env yedeğe GİRMEZ: şifreleme anahtarı, yedekten ayrı ve güvenli bir yerde saklanmalıdır.
// Silme yalnızca yeni yedek alınıp okunabildiği doğrulandıktan sonra ve yalnızca yukarıdaki ada birebir uyan dosyalarda yapılır.
// Geri yükleme: docs/guides/backup.md
import { spawnSync } from 'node:child_process'
import { chmodSync, closeSync, existsSync, mkdirSync, openSync, readdirSync, realpathSync, renameSync, rmSync, statSync } from 'node:fs'
import { homedir } from 'node:os'
import { dirname, isAbsolute, join, relative, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'

const root = realpathSync(join(dirname(fileURLToPath(import.meta.url)), '..'))
const STEP_TIMEOUT_MS = 30 * 60_000
const OWN_FILE = /^stajdesk-gunluk-(\d{4})(\d{2})(\d{2})-(\d{2})(\d{2})(\d{2})(?:\.dump|-dosyalar\.tar\.gz)(?:\.yarim)?$/

function fail(message) {
  console.error(`✗ ${message}`)
  process.exit(1)
}

function options() {
  let values
  try {
    values = parseArgs({ options: { dir: { type: 'string' }, keep: { type: 'string', default: '7' } } }).values
  } catch (e) {
    fail(e.message)
  }
  if (!/^[1-9]\d{0,3}$/.test(values.keep)) fail('--keep 1 ile 9999 arasında bir gün sayısı olmalı.')
  if (values.dir === '') fail('--dir boş olamaz.')
  return { dir: resolve(values.dir ?? join(homedir(), 'StajDesk-yedek')), keepDays: Number(values.keep) }
}

/** Servisin içinde komut çalıştırır. stdin/stdout dosya tanıtıcısı olabilir; ikili veri kabuktan geçmediği için bozulmaz. */
function inService(service, command, { stdin = 'ignore', stdout = 'pipe' } = {}) {
  const r = spawnSync('docker', ['compose', 'exec', '-T', service, ...command], {
    cwd: root, stdio: [stdin, stdout, 'inherit'], timeout: STEP_TIMEOUT_MS, maxBuffer: 256 * 1024 * 1024, windowsHide: true,
  })
  if (r.error) throw new Error(`${service}: ${r.error.code === 'ETIMEDOUT' ? 'zaman aşımı' : r.error.message}`)
  if (r.status !== 0) throw new Error(`${service}: komut ${r.status} koduyla bitti`)
  return r.stdout?.toString('utf8') ?? ''
}

/** Önce ".yarim" adıyla yazar, geri okuyup doğrular, sonra asıl adını verir: yarım kalan dosya yedek sanılmaz. */
function save(path, service, command, verify) {
  const partial = `${path}.yarim`
  const out = openSync(partial, 'wx', 0o600)
  try {
    try {
      inService(service, command, { stdout: out })
    } finally {
      closeSync(out)
    }
    chmodSync(partial, 0o600)
    const input = openSync(partial, 'r')
    try {
      verify(input)
    } finally {
      closeSync(input)
    }
    renameSync(partial, path)
  } catch (e) {
    rmSync(partial, { force: true })
    throw e
  }
  console.log(`✓ ${path} (${(statSync(path).size / 1024).toFixed(0)} KB)`)
}

const pad = (n) => String(n).padStart(2, '0')
const stamp = (d) => `${d.getFullYear()}${pad(d.getMonth() + 1)}${pad(d.getDate())}-${pad(d.getHours())}${pad(d.getMinutes())}${pad(d.getSeconds())}`

/** Yaş, dosyanın adındaki tarihten hesaplanır: kopyalama ya da eşitleme dosya tarihini değiştirebilir. */
function removeOld(dir, now, keepDays) {
  const limit = new Date(now)
  limit.setDate(limit.getDate() - keepDays)
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const m = entry.isFile() && entry.name.match(OWN_FILE)
    if (!m) continue
    const [y, mo, d, h, mi, s] = m.slice(1).map(Number)
    if (new Date(y, mo - 1, d, h, mi, s) >= limit) continue
    rmSync(join(dir, entry.name))
    console.log(`• Eski yedek silindi: ${entry.name}`)
  }
}

const { dir, keepDays } = options()
// Klasör henüz yoksa var olan en yakın üst klasöre bakılır: reddedilen yerde boş klasör bırakılmaz, bağlantılar da çözülmüş olur.
let existing = dir
while (!existsSync(existing)) existing = dirname(existing)
const inside = relative(root, realpathSync(existing))
if (!/^\.\.([\\/]|$)/.test(inside) && !isAbsolute(inside)) fail('Yedek klasörü deponun içinde olamaz: yedekler kişisel veri içerir.')
mkdirSync(dir, { recursive: true, mode: 0o700 })
const target = realpathSync(dir)

const now = new Date()
const base = join(target, `stajdesk-gunluk-${stamp(now)}`)
try {
  // Sıra önemli: veritabanı önce. Arada yüklenen bir dosya arşivde fazladan bulunur; kaydı olup dosyası olmayan yedek oluşmaz.
  save(`${base}.dump`, 'postgres', ['sh', '-c', 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc'], (stdin) => {
    // Yalnızca içindekiler listesi değil bütün veri okunur: sonu eksik dosya burada hata verir. Hiçbir yere yüklenmez.
    inService('postgres', ['sh', '-c', 'set -o pipefail; pg_restore -f - | grep "^COPY public.users "'], { stdin })
  })
  save(`${base}-dosyalar.tar.gz`, 'api', ['tar', '-C', '/app/data', '-czf', '-', 'uploads', 'keys'], (stdin) => {
    if (!inService('api', ['tar', '-tzf', '-'], { stdin }).split('\n').includes('uploads/')) throw new Error('dosya yedeğinde uploads klasörü yok')
  })
} catch (e) {
  fail(`Yedek alınamadı, eski yedeklere dokunulmadı. ${e.message}`)
}

try {
  removeOld(target, now, keepDays)
} catch (e) {
  fail(`Yedek alındı ama eski yedekler temizlenemedi: ${e.message}`)
}
console.log('Yedek tamam. .env dosyası yedeğe dahil değildir; onu ayrı ve güvenli bir yerde saklayın.')
