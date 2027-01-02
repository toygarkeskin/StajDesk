# Tehdit modeli

Bu belge StajDesk 1.2.7'nin **neye karşı nasıl korunduğunu** ve **nerede korunmadığını** tek yerde toplar.
Kod ve belgelerin okunmasından türetilmiştir; **penetrasyon testi ya da bağımsız bir denetim değildir**.
Yöntem: güven sınırları boyunca STRIDE. Kontrollerin ayrıntısı [SECURITY.md](../../SECURITY.md)'dedir;
burada yalnızca tehdit → kontrol → **artık risk** eşlemesi vardır.

## Güven sınırları

```mermaid
flowchart LR
    I((İnternet<br/>güvenilmez)) -->|HTTPS| C[Caddy / web · nginx<br/>edge ağı]
    C -->|/api| A[api · Worker<br/>uygulama]
    A --> D[(PostgreSQL · Redis · RabbitMQ<br/>data ağı, dışarı kapalı)]
    A -->|HTTPS| X((Dış veri<br/>TCMB · hava))
    U[Yönetici / BT] -. SSH tüneli .-> D
```

- `web` konteyneri veri ağına bağlı değildir (PostgreSQL'e erişemez); `edge` ve `data` ağları ayrıdır.
- Konteynerler `cap_drop: ALL`, salt okunur dosya sistemi, `no-new-privileges`, bellek ve işlem sınırıyla çalışır.
- Tarayıcı **güvenilmezdir**: görünürlük ve yetki her istekte sunucuda denetlenir; arayüz yalnızca gizler.

## Korunan varlıklar

| Varlık | Neden önemli |
|---|---|
| Hesap kimlik bilgileri (parola özeti, passkey, jetonlar) | Kimliğe bürünme; tüm yetkilerin kapısı |
| Kişisel veri (telefon, doğum tarihi, hakkımda, fotoğraf, ad, e-posta) | KVKK; bkz. [kvkk-teknik-onlemler.md](kvkk-teknik-onlemler.md) |
| Birebir mesajlar | Gizlilik; yalnızca E2EE ile korunur |
| İş akışı kayıtları (izin, avans, masraf, ciro, vardiya, zimmet) | Parasal ve idari sonuç; bütünlük kritik |
| Yüklenen dosyalar | Serbest içerik; zararlı dosya riski |
| Gizli değerler (`.env`: `JWT_KEY`, `ENCRYPTION_KEY_*`, veritabanı parolaları) | Ele geçerse korumaların çoğu düşer |
| Yedekler | Kişisel veri içerir; şifreli alan anahtarı ayrı tutulmazsa şifreleme anlamsız |

## Saldırgan profilleri

1. **Anonim dış saldırgan**: yalnızca internetten erişir.
2. **Kötü niyetli çalışan**: geçerli hesabı var, yetkisinin ötesine geçmeye çalışır.
3. **Ele geçirilmiş hesap**: parolası/oturumu çalınmış gerçek kullanıcı.
4. **Kötü niyetli ya da ele geçirilmiş yönetici**: geniş yetkili hesap.
5. **Altyapıya erişen kişi**: veritabanı, yedek, disk ya da sunucu kabuğu.
6. **Tedarik zinciri**: bağımlılık, taban imaj, CI eylemi.

## Tehditler, kontroller, artık riskler

Önem: **Y** yüksek · **O** orta · **D** düşük (etki × olasılık, bu belgeyi yazanın yargısı).

### Kimlik sahtekârlığı (Spoofing)

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| S1 | Parola tahmini / kaba kuvvet | 5 dk'da 5 hatalı giriş → `429` (parola değiştirirken mevcut parola için de ayrı sayaçla); e-posta+IP, yalnızca IP ve yalnızca e-posta sayaçları; ikinci adım e-posta ya da uygulama kodu (5 hatada kilit, tek kullanımlık; uygulama kodunda ayrıca kullanıcı bazında sayaç) | Redis kapalıyken sayaçlar **süreç belleğine** düşer; birden fazla API örneğinde sınır örnek başınadır ve yeniden başlatmada sıfırlanır | O |
| S2 | Çalınan oturum | 15 dk JWT yalnızca bellekte; yenileme jetonu httpOnly, `SameSite=Strict`, veritabanında özet, her kullanımda döner; **eski jeton yeniden kullanılırsa tüm oturumlar kapanır** | Hesap devre dışı bırakılınca ve (1.2.7'den itibaren) parola değiştirilince/sıfırlanınca erişim jetonu anında düşer. Redis kapalıyken iptal işareti okunamaz ve istek **engellenmez** (kasıtlı; yalnızca yenileme jetonu iptali geçerli kalır, açık jeton süresi dolana kadar, en çok 15 dk + 30 sn çalışır). **1.2.6 ve öncesinde** parola değişimi erişim jetonunu kesmiyordu | O |
| S3 | E-posta kutusunun ele geçirilmesi | İsteyen kullanıcı doğrulama uygulaması (TOTP) açar: kod e-postayla gitmez, e-posta koduna düşürülemez; passkey kullanıcıya özeldir | Uygulamayı **açmayan** kullanıcıda ikinci adımın gücü e-posta kutusunun gücüne eşittir; açmak zorunlu değildir | O |
| S4 | Kimlik sahteciliği ile E2EE anahtar değişimi | Parmak izi karşılaştırma paneli | Kötü niyetli sunucu sahte anahtar dağıtabilir; **anahtar değişimi uyarısı ve otomatik çapraz imzalama yok** ([e2ee.md](../guides/e2ee.md)) | O |
| S5 | Kullanıcı yöneten biri hesabın e-postasını değiştirip parolayı sıfırlayarak girer | Yönetici ve hassas yetkili hesapları yalnızca aynı yetkilere sahip olan değiştirebilir; müdür, departman yöneticisi ve direktörün adresini yalnızca Super Admin ya da Admin değiştirir; adres değişince **eski adrese** haber gider; denetim kaydı | Diğer çalışanlarda değişiklik engellenmez, yalnızca fark edilir. E-posta kapalıysa ya da gönderilemezse haber gitmez; ekran bunu işlemi yapana söyler, gönderim hatası günlüğe yazılır. Kısıt role bakar: rolü Çalışan ya da IT olan yönetici unvanlı hesap kapsam dışıdır. IT önce rolü ya da departmanı değiştirip rolü kaldırırsa adresi değiştirebilir; hesap o sırada onay yetkisini yitirmiştir, işlemler denetim kaydına düşer | O |

### Kurcalama (Tampering)

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| T1 | Yetkisiz yazma / veri görme | `ApiController` sınıf düzeyinde `[Authorize]` taşır (uç varsayılan olarak kapalı); ayrıcalıklı eylemlerde `[HasPermission]`; görünürlük sorgu filtresiyle; Admin rolünü yalnızca Super Admin atar; FluentValidation. `AuthorizationCoverageTests` her controller'ın bu tabandan türediğini ve **anonim uçların sabit bir liste olduğunu** denetler | Testle denetlenemeyenler: bir eyleme **doğru** `[HasPermission]`'ın seçilmesi (hassas eylemde yalnızca "giriş yapmış" bırakılması CI'da görünmez) ve `Program.cs`'teki minimal API uçları (ör. `/api/health`) | O |
| T2 | Eşzamanlı çifte işlem (oy, zimmet) | Kişi başına tek oy kısıtı; zimmette eşzamanlılık belirteci | — | D |
| T3 | Şifreli alanı başka satıra kopyalama | AES-256-GCM, alan bağlamı AAD'de | AAD'de **satır kimliği yok**; veritabanı yazma erişimi olan biri değeri satırlar arası taşıyabilir ([encryption.md](../guides/encryption.md)) | D |
| T4 | CSV formül enjeksiyonu (dışa aktarma) | Dışa aktarmada formül önekleri etkisizleştirilir | — | D |
| T5 | Mesajı başka sohbete kaydırma | Alıcı `from/to` değerini sunucunun bildirdiğiyle karşılaştırır | — | D |

### İnkâr (Repudiation)

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| R1 | "Ben yapmadım" | `AuditInterceptor` kullanıcı + IP ile değişiklikleri; giriş, parola değişimi/sıfırlama, passkey ve E2EE cihaz olayları kaydedilir | **Denetim tablosu değiştirilemez değildir**: veritabanı yazma erişimi olan biri kayıt silebilir/değiştirebilir; imza, hash zinciri ya da dış arşiv yok. **Başarısız girişler `audit_logs`'a değil yalnızca Seq'e** (uyarı düzeyi) yazılır | O |
| R2 | Denetim kaydı sızıntısı | Kayıt görüntüleme `audit.view` iznine bağlı; şifreli alanlar `(encrypted)`, başvuru içeriği ve telefon gibi alanlar `(masked)` yazılır | Maskelemeden önceki kayıtlar eski değerleri taşır. Ad, e-posta ve destek talebi başlığı maskelenmez | D |

### Bilgi ifşası (Information disclosure)

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| I1 | Veritabanı / yedek sızıntısı | Telefon, doğum tarihi, hakkımda AES-256-GCM; parolalar PBKDF2; jetonlar yalnızca özet | **Diğer tüm veri** (ad, e-posta, talepler, dosyalar, mesaj üstverisi) diskte düz durur; disk şifrelemesi sunucu sorumluluğundadır. Mağaza ve hesap talebi tablolarındaki telefon alanları şifrelenmedi | Y |
| I2 | `.env` sızıntısı | `.gitignore`, `SecretGuard`, gitleaks CI taraması, rastgele üretim | Anahtar ve veri aynı sunucudaysa yedek + `.env` birlikte çalınabilir; **gizli değer yöneticisi (KMS/kasa) yok**, anahtar ortam değişkenidir | Y |
| I3 | XSS ile E2EE anahtarı çalma | Sıkı CSP (`script-src 'self' 'wasm-unsafe-eval'`, satır içi betik yok), üçüncü taraf betik yok | Cihaz anahtarları sayfa betiğine karşı korunmaz; tek bir XSS tüm mesaj geçmişini açar | Y |
| I4 | Mesaj üstverisi | — | Kim kime ne zaman yazdı sunucuda açıktır (tasarım gereği) | O |
| I5 | Sunucuda yetkisiz konteyner erişimi | Salt okunur kök dosya sistemi, `cap_drop: ALL`, ağ ayrımı, yönetim portları yalnızca `127.0.0.1` | Sunucu kabuğu ele geçerse `.env` okunabilir | O |
| I6 | Hata/günlükte sızıntı | Parola, jeton, e-posta loglanmaz; kullanıcı GUID ile anılır; günlük satırları temizlenir (`LogText.Clean`) | Seq canlıda SSH tüneliyle erişilir; erişim yetkisi sunucu erişimine eşittir | D |
| I7 | E-postadaki geçici parola | Parola ilk girişte değiştirilmek zorunda; günlüğe ve kuyruğa yazılmaz | Posta kutusuna erişen, parola değişene kadar okuyabilir |

### Hizmet reddi (Denial of service)

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| D1 | İstek seli | Genel site uçları IP başına dakikada 120 istek; giriş sınırı; konteyner bellek ve işlem sınırı | Tek sunucu; CDN/WAF yok; sınır Redis'e bağlı, kapalıyken bellek içi | O |
| D2 | Büyük/çok dosya yükleme | 10 MB sınırı, uzantı beyaz listesi | Kullanıcı başına **kota yok**; `uploads` birimi dolabilir | O |
| D3 | RabbitMQ / Redis arızası | Outbox: olay kaybolmaz; Redis kapalıyken API çalışır; DLQ | Worker kapalıyken bildirimler gecikir | D |

### Yetki yükseltme (Elevation of privilege)

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| E1 | Çalışan yönetici yetkisi alır | İzin kodları sunucuda; rol atama kısıtı; rol değişince eski jeton düşer; IT kendi yönetici/departmanını değiştiremez; denetim kaydı | Yönetici hesabı için **zorunlu passkey/ek doğrulama yok** | O |
| E2 | Yüklenen dosya ile kod çalıştırma | Dosya imzası + MIME + uzantı beyaz listesi, rastgele ad, kök dizin kontrolü; indirmede erişim kontrolü | **Zararlı yazılım (virüs) taraması yok**; zararsız uzantılı ama içinde zararlı belge (ör. makrolu ofis dosyası) indiren kullanıcıya ulaşabilir | O |
| E3 | Konteynerden kaçış | `no-new-privileges`, `cap_drop: ALL`, salt okunur dosya sistemi; API ve Worker root olmayan kullanıcıyla çalışır | Docker çekirdek açığı bu katmanın dışındadır | D |

### Tedarik zinciri

| # | Tehdit | Mevcut kontrol | Artık risk | Önem |
|---|---|---|---|---|
| Z1 | Açıklı taban imaj / paket | CI'da Trivy (düzeltmesi çıkmış HIGH/CRITICAL'de başarısız), haftalık tarama, SBOM, Dependabot, CodeQL | Düzeltmesi **çıkmamış** açıklar kapıyı geçer; tarama yalnızca imaj düzeyinde | O |
| Z2 | Zehirli CI eylemi | Üçüncü taraf eylem commit'e sabit; `permissions: contents: read` | Bazı resmî eylemler etiketle kullanılır | D |
| Z3 | Sürüm imajının doğrulanması | Sürüm iş akışı etiket–`package.json`–CHANGELOG tutarlılığını denetler | İmaj **imzalanmıyor** (cosign vb.); SBOM sürüme eklenmiyor | O |

## Öncelikli boşluklar

Sıra, önem ve çabaya göre önerilendir; hiçbiri bu belgeyle kapanmaz.

| Sıra | Boşluk | Öneri |
|---|---|---|
| 1 | ~~Parola değişimi/sıfırlama canlı erişim jetonunu kesmiyor (S2)~~ | **Kapandı (1.2.7)**, testli |
| 2 | Anahtarlar ortam değişkeninde, gizli değer yöneticisi yok (I2) | Canlıda kasa/KMS; anahtar ve yedek ayrı yerde |
| 3 | Diskteki veri şifresiz (I1) | Sunucuda disk şifrelemesi; kalan telefon alanlarını şifreleyin |
| 4 | Başarısız girişler kalıcı denetimde yok, denetim tablosu değiştirilebilir (R1) | Başarısız girişi `audit_logs`'a yazın; denetimi dış arşive aktarın |
| 5 | ~~Her uçta yetki olduğunu denetleyen test yok (T1)~~ | **Kısmen kapandı:** `AuthorizationCoverageTests` tabanı ve anonim uç listesini sabitler. Kalan: eylem başına doğru izin seçimi (elle gözden geçirme) |
| 6 | Yönetici hesabında ek doğrulama zorunlu değil (E1) | Admin/Super Admin için passkey zorunluluğu |
| 7 | Yüklenen dosyalarda virüs taraması yok (E2) | ClamAV gibi bir tarayıcı yan hizmeti |
| 8 | İmaj imzası ve sürüme SBOM eki yok (Z3) | cosign + `release.yml`'de SBOM varlığı |

## Kapsam dışı ve varsayımlar

- Çalışan cihazlarının (kötü amaçlı yazılım, fiziksel erişim) güvenliği.
- Sunucu işletim sistemi ve ağ güvenlik duvarı: [canlıya alma](../guides/deployment.md) kontrol listesindedir.
- E-posta sağlayıcısının (SMTP) güvenliği.
- Model, her sürümde ya da mimari değişikliğinde gözden geçirilmelidir (en azından yılda bir).

Olay anında yapılacaklar için: [Olay müdahale rehberi](incident-response.md).
