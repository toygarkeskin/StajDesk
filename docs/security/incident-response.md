# Olay müdahale rehberi

Bir güvenlik olayından şüphelenildiğinde **sırayla** ne yapılacağını anlatır. Komutlar depo kökünde, Linux
kabuğunda ya da Git Bash'te çalıştırılır (PowerShell 5.1'de değil, bkz. [yedekleme](../guides/backup.md)).
Nedenleri ve riskleri için [tehdit modeli](threat-model.md); kişisel veri söz konusuysa
[KVKK teknik önlemleri](kvkk-teknik-onlemler.md).

> **Altın kurallar**
> 1. **Delil önce.** Müdahaleden önce günlük ve veritabanı yedeği alın (aşağıda 2. adım).
> 2. **`docker compose down -v` çalıştırmayın.** `-v` veritabanı ve yüklenen dosya birimlerini siler; hem veriyi hem delili yok eder.
> 3. **Her adımı saat ve kişiyle not alın.** KVKK bildirim süresi (72 saat) olayı öğrendiğiniz andan başlar.
> 4. Emin değilseniz **önce durdurun, sonra inceleyin**: portalı kapatmak veri kaybettirmez.

## Roller

Aşağıdaki tabloyu kurulumunuza göre doldurun; olay anında kimsenin telefon aramasına ihtiyacı olmamalı.

| Rol | Kim | Görev |
|---|---|---|
| Olay yöneticisi | `<ad, telefon>` | Karar verir, zaman çizelgesini tutur |
| Teknik sorumlu (BT) | `<ad, telefon>` | Sunucu, günlük, kısıtlama |
| İK | `<ad, telefon>` | Hesap sahibiyle iletişim, devre dışı bırakma talebi |
| KVKK / hukuk | `<ad, telefon>` | Kurul ve ilgili kişi bildirimi kararı |

## Ağırlık

| Düzey | Örnek | Hedef |
|---|---|---|
| **1 Kritik** | Veritabanı/yedek/`.env` sızdı; yönetici hesabı ele geçirildi; toplu veri çekildi | Hemen kısıtla; 1 saat içinde olay yöneticisi |
| **2 Yüksek** | Tek kullanıcı hesabı ele geçirildi; zararlı dosya yüklendi | Aynı gün kısıtla |
| **3 Orta** | Tekrarlayan başarısız giriş, şüpheli ama doğrulanmamış etkinlik | İş günü içinde incele |

## 1. Tespit: nereye bakılır

| Kaynak | Ne gösterir | Nasıl |
|---|---|---|
| **Denetim kaydı** | Başarılı girişler (IP ile), parola değişimi/sıfırlama, passkey ve E2EE cihaz ekleme/kaldırma, tüm kayıt değişiklikleri | Arayüzde `/admin/audit` (`audit.view` izni) ya da `audit_logs` tablosu |
| **Seq günlükleri** | Hatalı giriş denemesi (IP), pasif hesapla giriş, hatalı doğrulama kodu, `429`, "Parola sıfırlandı" | Canlıda SSH tüneliyle ([canlıya alma](../guides/deployment.md)) |
| **Sistem Durumu** | Bileşen sağlığı, başarısız outbox olayları | Arayüzde `/system` |
| **Kullanıcı bildirimi** | "Girmediğim bir giriş", beklenmeyen e-posta kodu | İK / BT |

> **Bilmeniz gereken sınır:** başarısız girişler **kalıcı denetim kaydına değil yalnızca Seq'e** yazılır;
> Seq'in saklama süresi dolunca eski günlükler silinebilir (süreyi kontrol edin). **Başarılı** bir girişin IP'sini `audit_logs`'tan görebilirsiniz.

Bir kullanıcının son etkinliği (`<GUID>` yerine kullanıcı kimliğini yazın):

```bash
docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' <<'SQL'
select "CreatedAt", "Action", "EntityType", "IpAddress"
from audit_logs where "UserId" = '<GUID>' order by "Id" desc limit 100;
SQL
```

## 2. Delili koru

```bash
# Klasör depo DIŞINDA olsun: içindeki dosyalar kişisel veri içerir ve yanlışlıkla commit edilmemelidir
D=../olay-$(date +%F); mkdir -p "$D"

# Günlükler (konteyner günlükleri; Seq'i ayrıca arayüzden dışa aktarın)
for s in api worker web; do docker compose logs --no-color --no-log-prefix $s > "$D/$s.log"; done

# Veritabanı anlık görüntüsü
docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc' > "$D/db.dump"
```

Bu klasörü şifreli ve erişimi kısıtlı bir yerde saklayın.

## 3. Kısıtla

Olay türüne göre **bir** senaryo seçin; birden fazlası aynı anda geçerli olabilir.

### A. Bir hesap ele geçirildi (çalınan parola/oturum)

1. **Hesabı devre dışı bırakın** (yönetim ekranında kullanıcının ayrıntısından; gerekçe girilir, `users.manage` izni gerekir). Bu tek adım:
   tüm yenileme jetonlarını iptal eder, kullanıcının passkey'lerini siler, E2EE cihazlarını iptal eder ve **açık erişim jetonunu anında düşürür**
   (anında düşme Redis çalışıyorsa geçerlidir; Redis kapalıysa jeton süresi dolana kadar, en çok 15 dk, çalışır).
2. Şüpheli etkinliği 1. adımdaki sorguyla çıkarın.
3. **Hesabı yeniden etkinleştirmeden önce en az 15 dakika bekleyin.** Yeniden etkinleştirme anlık iptal işaretini
   kaldırır; süresi dolmamış eski bir erişim jetonu o sürede yeniden geçerli olabilir.
4. Parolayı sıfırlayın (yönetim ekranından parola sıfırlama: geçici parola bir kez gösterilir, ilk girişte değişikliği zorunlu kılar)
   ve kullanıcıya **güvenli ayrı bir kanaldan** iletin.
5. Passkey'ler ve E2EE cihazları devre dışı bırakmada zaten silinir/iptal edilmiştir. Yeniden etkinleştirdikten sonra kullanıcı
   passkey'ini yeniden kaydeder, Mesajlar sayfasını açıp E2EE cihazını yeniden kaydeder ve **eski mesaj geçmişini yeni
   cihazda okuyamaz** ([e2ee.md](../guides/e2ee.md)).

> **Sürüm farkı:** **1.2.7'den itibaren** parola sıfırlama ve parola değiştirme de açık erişim jetonunu anında düşürür.
> **1.2.6 ve öncesinde** yalnızca yenileme jetonları iptal edilir; çalınmış erişim jetonu 15 dakika daha çalışır.
> Eski sürümü çalıştırıyorsanız acil durumda önce hesabı devre dışı bırakın.

### B. Bir gizli değer sızdı

Aşağıda "yeniden başlatın" denen yerde `.env` değişikliğinin geçmesi için konteyner yeniden oluşturulmalıdır; `docker compose restart`
yetmez. Canlıda: `docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d`

| Değer | Sızarsa ne olur | Yapılacak |
|---|---|---|
| `JWT_KEY` | Saldırgan geçerli jeton **üretebilir** (yönetici dahil) | Yeni rastgele değer üretin (`node -e "console.log(require('crypto').randomBytes(48).toString('base64'))"`; en az 32 karakter olmalı), yalnızca `JWT_KEY` satırını `.env`'de değiştirin, `api` ve `worker`'ı yeniden başlatın. Eski anahtarla imzalı **tüm erişim jetonları** hemen geçersiz olur; kullanıcılar yenileme jetonuyla sessizce yeni jeton alır. |
| `ENCRYPTION_KEY_*` | Anahtar **ve** veritabanı/yedek birlikte sızdıysa şifreli alanlar (telefon, doğum tarihi, hakkımda) okunur | [Anahtar döndürme](../guides/encryption.md) ile yeni anahtara geçin. **Önceden sızmış kopya eski anahtarla okunabilir kalır**; döndürme yalnızca sonraki kopyaları korur. Bunu KVKK değerlendirmesinde sızıntı sayın. |
| PostgreSQL / RabbitMQ parolası | Doğrudan veri/kuyruk erişimi | `.env`'deki değer yalnızca **ilk kurulumda** uygulanır: önce serviste değiştirin (`ALTER USER …` / `rabbitmqctl change_password`), sonra `.env`'i güncelleyip yeniden başlatın |
| `REDIS_PASSWORD` | Önbellek ve hız sınırı kurcalanabilir (oturum iptal işaretleri dahil) | `.env`'i güncelleyip `redis`, `api`, `worker`'ı yeniden oluşturun |
| `SMTP_PASSWORD` | Portal adına e-posta, giriş kodu gönderimi | Sağlayıcıda parolayı değiştirin, `.env`'i güncelleyin |
| `SEED_DEFAULT_PASSWORD` | Demo hesapları hâlâ varsa giriş | Demo hesaplarını silin ya da parolalarını değiştirin |

**Herkesi oturumdan çıkarmak** (örneğin `JWT_KEY` sızıntısında yenileme jetonları da güvenilmez sayılıyorsa):

```bash
docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' <<'SQL'
update refresh_tokens set "RevokedAt" = now() where "RevokedAt" is null;
SQL
```

Açık erişim jetonları süreleri dolana kadar (en çok 15 dk) çalışır; `JWT_KEY` döndürülmüşse hemen düşer.

### C. Veritabanı, yedek ya da sunucu ele geçirildi

1. Portalı kapatın: `docker compose stop web` (canlıda `docker compose -f docker-compose.yml -f docker-compose.prod.yml stop caddy web`).
2. 2. adımdaki delil kopyasını alın, **sonra** sunucuyu ağdan ayırın. Sunucuyu silmeyin; adli inceleme gerekebilir.
3. B senaryosundaki **tüm** gizli değerleri yeni değerlerle değiştirin: saldırgan `.env`'i de okumuş olabilir.
4. Temiz bir sunucuya, sızıntı öncesi **güvenli olduğunu bildiğiniz** yedekten dönün ([geri yükleme](../guides/backup.md)).
5. Kişisel veri sızmış olabilir: **KVKK sürecini hemen başlatın** (5. adım).

### D. Zararlı dosya yüklendi

1. Dosyanın bağlı olduğu kaydı ve yükleyeni `audit_logs`'tan bulun.
2. Dosyayı sunucudan kaldırın: `uploads` biriminde rastgele adla durur, `docker compose exec api ls /app/data/uploads`
   ile bulun. **Kullanıcıların indirmiş olabileceğini** varsayın ve etkilenenleri bilgilendirin.
3. Yükleyen hesabı A senaryosuna göre değerlendirin. **Virüs taraması yoktur**; bu yüzden indirenleri uyarmak tek yoldur.

### E. Hizmet kesintisi / istek seli

1. `docker compose ps` ve `/system` ile hangi bileşenin düştüğüne bakın.
2. Saldırı tek IP'den geliyorsa sunucu/güvenlik duvarında engelleyin (uygulama içi sınır dakikada 120 istektir).
3. Redis kapalıysa giriş ve genel sınırlar **belleğe düşer**; önce Redis'i ayağa kaldırın.
4. RabbitMQ/Worker kapalıysa olaylar **kaybolmaz**, outbox'ta bekler.

### F. Kötü niyetli ya da ele geçirilmiş yönetici

1. Hesabı **A senaryosuyla** devre dışı bırakın (başka bir Super Admin gerekir). Hiç yoksa son çare olarak veritabanında
   `update users set "IsActive" = false where "Id" = '<GUID>';` çalıştırın: giriş ve yenileme hemen reddedilir, ama bu yol
   **açık erişim jetonunu anında düşürmez** (en çok 15 dk) ve E2EE cihazlarını iptal etmez.
2. Yaptığı tüm değişiklikleri `audit_logs`'tan `UserId` ile çıkarın; rol/izin değişikliklerine ve hesap taleplerine öncelik verin.
3. Tüm yönetici hesaplarının parolalarını sıfırlayın ve **denetim tablosunun değiştirilmiş olabileceğini** varsayın ([tehdit modeli R1](threat-model.md)): yedeklerdeki eski kopyayla karşılaştırın.

## 4. Kurtar

1. Kök nedeni kapatın (zafiyet yaması, sızan değerin değiştirilmesi) **önce**, sistemi açmadan.
2. Gerekirse [yedekten geri yükleyin](../guides/backup.md); `.env`'i de aynı yedekten, şifreleme anahtarıyla birlikte alın.
3. Sistemi canlıda `docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d` ile başlatın
   (yalnızca `docker compose up -d` [geliştirme ayarlarını açar](../guides/deployment.md#sonraki-başlatmalar)). Ardından **Sistem Durumu** ekranında tüm bileşenlerin sağlıklı olduğunu ve outbox'ta başarısız olay kalmadığını doğrulayın.
4. Birkaç gün boyunca Seq'te hatalı giriş ve `429` oranını izleyin.

## 5. Bildir

Kişisel veri etkilenmiş olabilirse bildirim kararını **KVKK / hukuk rolü** verir; ayrıntı
[KVKK teknik önlemleri](kvkk-teknik-onlemler.md#6-veri-ihlali-bildirimi). Kısaca: Kurul'a **en kısa sürede ve en geç
72 saat içinde**, ilgili kişilere **en kısa sürede**. Süre, ihlali **öğrendiğiniz** andan işler; delil ve zaman
notları bu yüzden önemlidir.

Bu projedeki bir güvenlik açığı yüzündense, düzeltme yayınlandıktan sonra bir
[güvenlik bildirimi](../../SECURITY.md) yayımlayın ve [CHANGELOG](../../CHANGELOG.md)'a `### Güvenlik` olarak yazın.

## 6. Olay sonrası (en geç 1 hafta içinde)

- Zaman çizelgesi: ne zaman başladı, ne zaman fark edildi, ne zaman kısıtlandı.
- Kök neden ve neden daha erken yakalanmadı.
- [Tehdit modelini](threat-model.md) güncelleyin; yeni boşluk bulunduysa maddeye çevirin.
- Bu rehberde eksik ya da yanlış çıkan adımı düzeltin.
- Gerçek bir olay olmadan da **yılda bir tatbikat** yapın: bir test hesabını devre dışı bırakıp erişim jetonunun düştüğünü doğrulayın.
