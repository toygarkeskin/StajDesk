# Yedekleme ve geri yükleme

Kalıcı veri iki yerdedir; bunları okuyabilmek için ayrıca `.env` dosyası gerekir:

| Birim | İçerik |
|---|---|
| `pgdata` | PostgreSQL: kullanıcılar, talepler, başvurular, bildirimler, denetim kayıtları |
| `uploads` | Talep ve başvurulara eklenen dosyalar |

> **`.env` dosyasını da yedekleyin.** Telefon, hakkımda ve doğum tarihi alanları `ENCRYPTION_KEY_*`
> anahtarlarıyla şifrelidir; anahtar olmadan veritabanı yedeğindeki bu veri geri getirilemez. Anahtarı
> veritabanı yedeğinden **ayrı** bir yerde (parola yöneticisi / kasa) saklayın ([Şifreleme](encryption.md)).

Redis yalnızca önbellek ve hız sınırı tutar; RabbitMQ'daki olaylar zaten veritabanındaki outbox'tan
üretilir. Bu ikisinin yedeği gerekmez.

## Yedek almak

Komutlar depo kökünde çalıştırılır; `.env` içindeki kullanıcı ve veritabanı adlarını kullanır.

Komutları Linux kabuğunda ya da Git Bash'te çalıştırın. **Windows PowerShell 5.1'de çalıştırmayın:**
`>` ikili çıktıyı metne çevirip yedeği bozar.

```bash
# Veritabanı: sıkıştırılmış, tek dosya
docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc' > stajdesk-$(date +%F).dump

# Yüklenen dosyalar
docker compose exec -T api tar -C /app/data -czf - uploads > stajdesk-uploads-$(date +%F).tar.gz
```

Yedek dosyaları kişisel veri içerir. Depoya koymayın, şifreli bir yerde saklayın.

## Geri yüklemek

Yeni bir sunucuya dönüyorsanız **önce yedeklediğiniz `.env` dosyasını** depo köküne koyun, sonra sistemi
başlatın. Anahtar veritabanıyla uyuşmazsa API açılmaz ve günlüğe
"Şifreleme anahtarı veritabanıyla uyuşmuyor" yazar (`docker compose logs api`).

```bash
# Sistemi durdurun, yalnızca veritabanını açık bırakın
docker compose stop api worker web

# Veritabanını geri yükleyin (mevcut nesneler önce silinir)
docker compose exec -T postgres sh -c 'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists' < stajdesk-2026-11-15.dump

# Dosyaları geri yükleyin
docker compose start api
docker compose exec -T api tar -C /app/data -xzf - < stajdesk-uploads-2026-11-15.tar.gz
```

Sonra tüm sistemi başlatın. **Canlıda** (nedeni: [canlıya alma](deployment.md#sonraki-başlatmalar)):

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d
```

Geliştirme kurulumunda:

```bash
docker compose up -d
```

Geri yüklemeden sonra **Sistem Durumu** ekranında (`/system`) tüm bileşenlerin sağlıklı olduğunu ve
outbox'ta başarısız olay kalmadığını kontrol edin.

## Ne sıklıkla?

Canlı kullanımda veritabanı için günlük yedek ve en az 7 günlük saklama önerilir. Yedeğin işe
yaradığından emin olmanın tek yolu düzenli aralıklarla ayrı bir ortama geri yüklemeyi denemektir.
