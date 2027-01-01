#!/usr/bin/env node
// StajDesk yerel gizli değer kurulumu.
//
//   node scripts/setup-secrets.mjs            # yoksa oluşturur, varsa dokunmaz
//   node scripts/setup-secrets.mjs --force    # yeniden üretir (mevcut veritabanı parolası değişeceği için volume'leri silmeniz gerekir)
//
// Üretilenler (hepsi .gitignore kapsamındadır, depoya girmez):
//   .env                                              → docker compose
//   backend/src/StajDesk.Api/appsettings.Local.json   → API'yi yerelde (dotnet run) çalıştırırken
//   backend/src/StajDesk.Worker/appsettings.Local.json→ Worker'ı yerelde çalıştırırken
//
// Parolalar ve JWT anahtarı kriptografik rastgele üretilir. Demo parolası ekrana yazdırılmaz, yalnızca .env içinde durur.
import { randomBytes, randomInt } from 'node:crypto'
import { chmodSync, existsSync, readFileSync, writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const force = process.argv.includes('--force')
const envPath = join(root, '.env')

/** Dosyayı yalnızca sahibi okuyup yazabilsin (0600). Windows'ta etkisizdir; orada klasör izinleri geçerlidir. */
function restrict(path) {
  try {
    chmodSync(path, 0o600)
  } catch (e) {
    console.warn(`! ${path} izinleri kısıtlanamadı (${e.code}); dosyayı yalnızca sahibinin okuyabildiğini kendiniz denetleyin.`)
  }
}
/** mode yalnızca yeni dosyada geçerlidir; var olan dosyanın izni restrict ile daraltılır. */
function writeSecret(path, text) {
  writeFileSync(path, text, { mode: 0o600 })
  restrict(path)
}

const token = (bytes) => randomBytes(bytes).toString('base64url')
/** Parola politikasına uyan (≥10, büyük/küçük harf, rakam, sembol) okunabilir parola */
function demoPassword() {
  const words = ['Mavi', 'Kuzey', 'Atlas', 'Delta', 'Nova', 'Vega', 'Orion', 'Lima', 'Tango', 'Zeyna']
  return `${words[randomInt(words.length)]}-${words[randomInt(words.length)].toLowerCase()}-${randomInt(1000, 9999)}!`
}

function parseEnv(text) {
  const out = {}
  for (const line of text.split(/\r?\n/)) {
    const m = line.match(/^\s*([A-Z0-9_]+)\s*=\s*(.*)\s*$/)
    if (m) out[m[1]] = m[2]
  }
  return out
}

/** Rastgele üretilen gizli değerler. Sonradan eklenen bir anahtar mevcut .env'de yoksa yalnızca o üretilir. */
const generators = {
  POSTGRES_PASSWORD: () => token(24),
  RABBITMQ_PASSWORD: () => token(24),
  REDIS_PASSWORD: () => token(24),
  JWT_KEY: () => token(48),
  // Alan şifreleme anahtarı: tam 32 bayt, standart base64. KAYBEDİLİRSE şifreli veri geri getirilemez.
  ENCRYPTION_KEY_1: () => randomBytes(32).toString('base64'),
  SEED_DEFAULT_PASSWORD: demoPassword,
}
const isUnset = (v) => !v || v.includes('CHANGE_ME')

let env
if (existsSync(envPath) && !force) {
  restrict(envPath) // eski sürümle oluşturulmuş dosyalar için
  env = parseEnv(readFileSync(envPath, 'utf8'))
  console.log('• .env zaten var, değerleri korunuyor (yeniden üretmek için --force).')
  // Depoya yeni eklenen gizli değerler (ör. REDIS_PASSWORD) eski .env'de yoksa tamamlanır; mevcut değerlere dokunulmaz.
  const added = Object.keys(generators).filter((k) => isUnset(env[k]) && k !== 'SEED_DEFAULT_PASSWORD')
  if (added.length) {
    let text = readFileSync(envPath, 'utf8')
    for (const k of added) {
      env[k] = generators[k]()
      text = new RegExp(`^${k}=.*$`, 'm').test(text) ? text.replace(new RegExp(`^${k}=.*$`, 'm'), `${k}=${env[k]}`) : `${text.replace(/\s*$/, '')}\n${k}=${env[k]}\n`
    }
    writeSecret(envPath, text)
    console.log(`✓ .env tamamlandı: ${added.join(', ')} eklendi. Değişikliğin geçmesi için sistemi yeniden başlatın.`)
    console.log('  Geliştirme: docker compose up -d')
    console.log('  Canlı:      docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d')
  }
} else {
  const example = readFileSync(join(root, '.env.example'), 'utf8')
  env = parseEnv(example)
  for (const [k, gen] of Object.entries(generators)) env[k] = gen()
  const text = example.replace(/^([A-Z0-9_]+)=.*$/gm, (_, k) => `${k}=${env[k] ?? ''}`)
  writeSecret(envPath, text)
  console.log('✓ .env oluşturuldu (rastgele parolalar ve JWT anahtarı).')
  console.log('  Demo hesaplarının parolası .env içindeki SEED_DEFAULT_PASSWORD satırındadır.')
  console.log('  (Parola ekrana yazılmaz; yalnızca .env dosyanızda durur, depoya girmez.)')
}

// Yerel (docker dışı) çalıştırma için: compose'un dışarı açtığı portlar
const api = {
  ConnectionStrings: {
    Postgres: `Host=localhost;Port=5434;Database=${env.POSTGRES_DB};Username=${env.POSTGRES_USER};Password=${env.POSTGRES_PASSWORD}`,
    Redis: `localhost:6380,password=${env.REDIS_PASSWORD}`,
  },
  RabbitMq: { Port: 5673, User: env.RABBITMQ_USER, Password: env.RABBITMQ_PASSWORD },
  Jwt: { Key: env.JWT_KEY },
  Encryption: { CurrentVersion: Number(env.ENCRYPTION_CURRENT_VERSION || 1), Keys: { 1: env.ENCRYPTION_KEY_1, ...(env.ENCRYPTION_KEY_2 ? { 2: env.ENCRYPTION_KEY_2 } : {}) } },
  Seed: { DefaultPassword: env.SEED_DEFAULT_PASSWORD },
}
const worker = { ConnectionStrings: api.ConnectionStrings, RabbitMq: api.RabbitMq, Encryption: api.Encryption }
for (const [project, content] of [['StajDesk.Api', api], ['StajDesk.Worker', worker]]) {
  const p = join(root, 'backend', 'src', project, 'appsettings.Local.json')
  if (existsSync(p) && !force) {
    restrict(p)
    // Eski dosyada Redis parolası yoksa yalnızca bağlantı dizesi tamamlanır
    const current = JSON.parse(readFileSync(p, 'utf8'))
    if (!current.ConnectionStrings?.Redis?.includes('password=')) {
      current.ConnectionStrings = { ...current.ConnectionStrings, Redis: content.ConnectionStrings.Redis }
      writeSecret(p, JSON.stringify(current, null, 2) + '\n')
      console.log(`✓ ${project}/appsettings.Local.json: Redis parolası eklendi.`)
    }
    if (!current.Encryption?.Keys?.['1']) {
      current.Encryption = content.Encryption
      writeSecret(p, JSON.stringify(current, null, 2) + '\n')
      console.log(`✓ ${project}/appsettings.Local.json: şifreleme anahtarı eklendi.`)
    } else if (current.ConnectionStrings?.Redis?.includes('password=')) console.log(`• ${project}/appsettings.Local.json zaten var, korunuyor.`)
    continue
  }
  writeSecret(p, JSON.stringify({ '//': 'Yerel gizli değerler — depoya girmez (.gitignore). scripts/setup-secrets.mjs üretir.', ...content }, null, 2) + '\n')
  console.log(`✓ ${project}/appsettings.Local.json oluşturuldu.`)
}
