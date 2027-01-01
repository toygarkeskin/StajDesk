# Ayarlar ve gizli değerler

Tüm ayarlar ortam değişkenlerinden okunur. Docker ile çalışırken kaynak `.env`, yerelde `dotnet run`
ile çalışırken `appsettings.Local.json` dosyasıdır. İkisi de git dışıdır.

## Gizli değerleri üretmek

```bash
node scripts/setup-secrets.mjs            # yoksa oluşturur, varsa dokunmaz
node scripts/setup-secrets.mjs --force    # yeniden üretir
```

Üretilenler:

| Dosya | Kullanan |
|---|---|
| `.env` | `docker compose` |
| `backend/src/StajDesk.Api/appsettings.Local.json` | API'yi yerelde çalıştırırken |
| `backend/src/StajDesk.Worker/appsettings.Local.json` | Worker'ı yerelde çalıştırırken |

Betik bu dosyaları yalnızca sahibinin okuyabileceği izinle (`0600`) yazar, var olanların iznini de daraltır.
Windows'ta bu izin etkisizdir; klasör izinleri geçerlidir.

Demo hesaplarının parolası ekrana yazdırılmaz; `.env` içindeki `SEED_DEFAULT_PASSWORD`
satırından okunur.

> `--force` veritabanı parolasını da değiştirir. Mevcut PostgreSQL birimi eski parolayla kurulduğu için
> `docker compose down -v` ile birimleri silmeniz gerekir (veriler silinir; önce [yedek alın](backup.md)).

**Sunucu eksik ya da örnek değerle açılmayı reddeder.** `SecretGuard`, boş veya `CHANGE_ME` olan
zorunlu değerlerde API ve Worker'ı durdurur ve hangi değerin eksik olduğunu yazar.

## `.env` değişkenleri

| Değişken | Açıklama |
|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | Veritabanı |
| `RABBITMQ_USER`, `RABBITMQ_PASSWORD` | Kuyruk |
| `REDIS_PASSWORD` | Önbellek; eski bir `.env`'de yoksa `setup-secrets` ekler |
| `JWT_KEY` | Erişim jetonu imza anahtarı, en az 32 karakter |
| `SEED_DEFAULT_PASSWORD` | Demo hesaplarının başlangıç parolası (yalnızca boş veritabanı doldurulurken) |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD` | E-posta sunucusu; varsayılan compose içindeki Mailpit |
| `DEV_MAILBOX_URL` | Giriş ekranındaki "test posta kutusunu aç" bağlantısı; **üretimde boş bırakın** |
| `RETENTION_MODE`, `RETENTION_*_DAYS` | [Saklama süreleri](#saklama-süreleri); varsayılan `Off` |
| `DEMO_LOGIN` | [Demo girişi](#demo-girişi); varsayılan `false` |
| `DOMAIN`, `ACME_EMAIL` | Yalnızca [canlı katman](deployment.md): alan adı ve sertifika bildirimleri |

## Gerçek SMTP sunucusu

`.env` içinde `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD` değerlerini kurumsal sunucuya
göre doldurun, `DEV_MAILBOX_URL` değerini boşaltın ve yeniden başlatın:

```bash
# Canlıda
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d api worker

# Geliştirme kurulumunda
docker compose up -d api worker
```

SMTP tanımlı değilse e-posta kanalı ve [giriş doğrulama kodu](../architecture/decisions/0004-eposta-dogrulama-kodu.md)
devre dışı kalır; uygulama içi ve anlık bildirimler çalışmaya devam eder.

## Giriş doğrulama kodu

`Auth:LoginCode` bölümü (ortam değişkeninde `Auth__LoginCode__…`):

| Ayar | Varsayılan |
|---|---|
| `Enabled` | `true` |
| `CodeLength` | `6` |
| `ValidMinutes` | `5` |
| `MaxAttempts` | `5` |
| `MaxSends` | `4` |
| `ResendCooldownSeconds` | `30` |

## Demo girişi

`DEMO_LOGIN=true` giriş ekranına parolasız **Demo olarak gez** düğmesini ekler. Yalnızca kurgusal verili, herkese açık
tanıtım kurulumunda açın; gerçek çalışan verisi olan kurulumda kapalı kalmalıdır.

- Oturum `Demo:Email` hesabıyla açılır (varsayılan `calisan@devoplus.local`). Hesabın tek rolü Çalışan değilse giriş reddedilir.
- Bu hesabın her oturumu salt okunurdur: yazma istekleri `403 DEMO_READ_ONLY` döner, okuma sırasındaki sayaç ve "okundu"
  yazmaları da veritabanına gitmez.
- Ziyaretçinin IP adresi oturum ve denetim kaydına yazılmaz. Web sunucusu günlükleri bunun dışındadır.
- Demo açıkken dışarıdan kayıt (`SELF_REGISTRATION`) kapalı sayılır.
- Demo kapatılınca açık demo oturumları yenilenmez; ellerindeki erişim en geç 15 dakikada biter ve o süre de salt okunurdur.
- Hesap yoksa ya da uygun değilse düğme görünmez. [Canlı katman](deployment.md) örnek veri oluşturmadığı için `DEMO_LOGIN=true` orada tek
  başına yetmez. Gerçek veri olan kurulumda örnek veriyi açmayın; tanıtım için ayrı ve boş bir veritabanı kullanın.
- Parolalı örnek hesapların listesi giriş ekranından kalkar. Diğer hesaplarda parola ve e-posta kodu değişmez.

## Saklama süreleri

API, süresi dolan teknik kayıtları günde bir kez, Türkiye saatiyle 03.00'ten sonra temizleyebilir. **Varsayılan olarak
kapalıdır.** Talep, başvuru, mesaj, hesap ve dosyalara dokunmaz.

| `RETENTION_MODE` | Ne yapar |
|---|---|
| `Off` | Çalışmaz |
| `Preview` | Silmez; silinecek kayıt sayısını API günlüğüne yazar |
| `Delete` | **Kalıcı olarak siler** ve sayıları denetim kaydına (`RetentionCleanup`) yazar |

| `.env` değişkeni | Varsayılan (gün) | Kapsam |
|---|---|---|
| `RETENTION_SESSION_DAYS` | `30` | Süresi dolmuş oturum jetonları, giriş kodları, passkey denemeleri |
| `RETENTION_OUTBOX_DAYS` | `30` | Kuyruğa aktarılmış olaylar; aktarılmamış olay silinmez |
| `RETENTION_NOTIFICATION_DAYS` | `180` | Uygulama içi bildirimler (okunmamışlar dahil) |
| `RETENTION_AUDIT_DAYS` | `730` | Denetim kayıtları |

`0` o türü süresiz saklar. Daha kısa bir sınır yanlışlıkla yazılmasın diye en az 7 gün (denetim kaydında 90 gün) kabul
edilir; geçersiz değerde API açılmaz. Süreler yasal süre değildir, kurumunuzun saklama politikasına göre belirleyin.

Önce `Preview` ile başlayın, günlükteki sayıları kontrol edin, [yedek alın](backup.md), sonra `Delete` yapın:

```bash
docker compose logs api | grep "Saklama temizliği"
```

## Gerçek kurum verisini yüklemek

Depodaki `backend/src/StajDesk.Infrastructure/Seed/organization.json` anonim örnektir. Kendi
departman ve unvanlarınızla başlamak için:

1. Dosyayı aynı biçimde `backend/seed-private/organization.json` yoluna koyun (klasör git dışıdır).
2. Veritabanı boşken sistemi başlatın. Compose bu klasörü salt okunur bağlar; API günlüğünde
   "Organizasyon verisi dış dosyadan yükleniyor" satırını görürsünüz.

Dosya yalnızca **boş veritabanında** okunur; çalışan bir sistemin verisini değiştirmez. Çalışan
kayıtları içe aktarılmaz; departman ve unvanlar yalnızca CSV'nin bu iki sütunundan üretilir.

## Diğer ayarlar

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `Jwt:AccessTokenMinutes` | `15` | Erişim jetonu ömrü |
| `Jwt:RefreshTokenDays` | `7` | Yenileme jetonu ömrü (httpOnly çerez) |
| `Storage:Root` | `data/uploads` | Yüklenen dosyalar; Docker'da `uploads` birimi |
| `Storage:MaxBytes` | `10485760` | Dosya başına üst sınır (10 MB) |
| `DataProtection:KeysPath` | — | ASP.NET Data Protection anahtarları; Docker'da `dpkeys` birimi |
| `Auth:SecureCookie` | geliştirmede `false`, aksi hâlde `true` | Yenileme çerezinin `Secure` olması; HTTPS isteklerinde her zaman `true`. Docker geliştirme kurulumu `false`, canlı katman `true` verir |
| `Swagger:Enabled` | `false` | API belgesi (`/swagger`). Varsayılan kapalıdır; `dotnet run` (Development) ve Docker geliştirme kurulumu `true` verir, canlı katman `false` |
| `AllowedHosts` | `*` | İzin verilen `Host` başlıkları (`;` ile ayrılır). Canlı katman `<DOMAIN>;localhost` verir; başka Host başlıklı istekler 400 alır |
| `Cors:Origins` | `localhost:5173`, `localhost:3000` | Yerel geliştirmede izin verilen kökenler |
| `Auth:RateLimit:MaxAttemptsPerIp` | `30` | Bir IP'den 5 dakikada kabul edilen hatalı giriş sayısı (parola püskürtmeyi keser). `0` kapatır. İstemci IP'si çözülemiyorsa (Docker geliştirme kurulumu) herkes tek sayaç paylaşacağından orada `0` verilir; canlı katman `30` verir |
| `Auth:Passkey:Origins` | `Cors:Origins` değeri | Passkey (WebAuthn) için izinli kaynaklar. **Canlıda gerçek HTTPS adresinizi yazın**; yanlışsa passkey kaydı ve girişi reddedilir |
| `Auth:Passkey:RpId` | ilk kaynağın alan adı | Passkey bağlı olduğu alan adı. Sonradan değiştirilirse mevcut passkey'ler çalışmaz, kullanıcılar yeniden eklemelidir |
