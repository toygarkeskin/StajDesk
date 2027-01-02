# Değişiklik günlüğü

Biçim [Keep a Changelog](https://keepachangelog.com/tr-TR/1.1.0/), sürüm numaraları
[Semantic Versioning](https://semver.org/lang/tr/) kurallarına uyar.

## [Yayınlanmadı]

### Düzeltildi

- Yıl içinde kıdemi 1, 5 ya da 15 yılı dolan çalışanın yıllık izin hakkı kendiliğinden yükseliyor. Önceden bir sonraki yılı bekliyordu. İK'nın elle girdiği farklı değere dokunulmaz.
- Formun sahibi departmanın müdürü, görebildiği başvurunun ekini de açabiliyor.
- Kapalı bir hesap departman müdürü olarak seçilemiyor; müdürü ya da yöneticisi kapalı olan başvurular o kişide takılmıyor.
- Tek bir departmana yönelik duyuru genel tanıtım sitesinde gösterilemiyor.

### Güvenlik

- Passkey eklemek mevcut parolayı istiyor. Parola değiştirilirken kayıtlı passkey'ler de istenirse silinebiliyor.
- Duyuru, banner, etkinlik, ilan, doküman, nöbet, grup, makale, talep kategorisi ve yönlendirme kuralı silinince denetim kaydı oluşuyor.
- Destek talebinin açıklaması denetim kaydına yazılmıyor. Eski kayıtlar olduğu gibi kalır.
- Departmanı olmayan çalışan, departmansız diğer kişilerin vardiya değişikliklerini görmüyor.
- Oturumu iptal edilen ya da hesabı kapatılan kişinin açık sayfasındaki anlık bildirim bağlantısı hemen kesiliyor.
- Müdür, departman yöneticisi ve direktör hesaplarının e-posta adresini yalnızca Super Admin ya da Admin değiştirebiliyor. IT bu hesaplarda parola sıfırlamaya ve diğer bilgileri düzenlemeye devam ediyor.

## [1.6.0] - 2027-01-01

### Eklendi

- Yılbaşı görünümü: kar, ışıklar ve kar örtüsü. İçerik & Banner sayfasındaki "Yılbaşı görünümü" sekmesinden açılır; kapatılana ya da isteğe bağlı bitiş tarihine kadar sürer.
- `scripts/backup.mjs`: veritabanını ve yüklenen dosyaları yedekler, yedeğin okunabildiğini denetler ve 7 günden eski günlük yedekleri siler.
- Doğrulama uygulamasıyla giriş: profildeki "Parola ve güvenlik" sekmesinden açılırsa girişte e-posta kodu yerine telefondaki uygulamanın kodu istenir. Telefon yanınızda değilse tek kullanımlık yedek kodlar kullanılır.
- Süresi dolan oturum, giriş kodu, kuyruk, bildirim ve denetim kayıtları için günlük temizlik. Varsayılan olarak kapalı; `RETENTION_MODE=Preview` yalnızca sayar, `Delete` kalıcı olarak siler.
- Herkese açık tanıtım kurulumu için parolasız, salt okunur demo girişi (`DEMO_LOGIN=true`). Varsayılan olarak kapalı; demo oturumu hiçbir veriyi değiştiremez ve ziyaretçinin IP adresi veritabanına yazılmaz. Demo açıkken dışarıdan kayıt kapanır; demo kapatılınca açık demo oturumları sona erer.

### Güvenlik

- Yönetim ekranından bir hesabın e-posta adresi değiştirilince eski adrese haber gidiyor. Haber gönderilemezse ekran bunu söylüyor.
- `ws` paketi 7.5.16 ve 8.23.4 sürümlerine yükseltildi; önceki sürümlerde hizmet reddi açıkları vardı.
- Denetim kaydına başvuru içeriği, hesap talebi ve mağaza telefonu, hesap talebi notu, ret ve hesap kapatma nedeni yazılmıyor; yalnızca alanın değiştiği görünüyor. Eski kayıtlar olduğu gibi kalır.
- `setup-secrets` gizli değer dosyalarını yalnızca sahibinin okuyabileceği izinle yazıyor.
- Onaylayıcısı başvuranın kendisi olan başvuru kendiliğinden onaylanmıyor: başvuranın yöneticisine, o da yoksa sistem yöneticisine gidiyor. Formda seçilen kişinin onayı, zorunlu onayın yerine geçmiyor.

## [1.5.3] - 2026-12-27

### Düzeltildi

- İzin bakiyesi düzenlenirken boş bırakılan kutu 0 olarak kaydedilmiyor; kutu dolana kadar kaydetme kapalı.
- Denetim kayıtlarındaki işlem süzgecinde eksik olan işlem türleri (geçiş anahtarı, şifreleme cihazı, birim değişikliği, erişim kapatma, hesap devri) var.
- Denetim kayıtlarında bitiş tarihi seçilince o günün kayıtları da listeleniyor; günler Türkiye saatine göre hesaplanıyor.
- Rehberde bir kişiye giden bağlantı, kişi ilk 200 çalışan arasında değilse de açılıyor; kişi bulunamazsa nedeni yazıyor.

## [1.5.2] - 2026-12-27

### Eklendi

- Mağaza Yönetimi ekranından yeni mağaza eklenebiliyor. Canlıda demo verisi kapalı olduğu için mağaza açmanın yolu yoktu.
- Yazılım lisansı ekleme ve düzenleme, cihaza yazılım ekleme ve kaldırma ekranları.
- Yayınlanmış anket düzenlenebiliyor ve kapatılabiliyor. Yanıt geldiyse sorular, seçenekler ve anonimlik değiştirilemez.
- Kullanılmayan rol ekrandan silinebiliyor; bir formda geçen rol silinemez.

### Düzeltildi

- 100'den fazla etkinlik varken yeni etkinlik kaydedilip hata gösterilmiyor; yönetim listesi en yeni 100 etkinliği gösteriyor.
- Tarih alanı boş ya da eksik ciro ve vardiya formu "beklenmeyen hata" yerine nedenini söylüyor.
- Yazılıp gönderilmemiş mesaj ya da talep yanıtı, başka kişiye veya talebe geçince orada görünmüyor.
- Bir ekran açılamazsa boş sayfa yerine açıklama ve yenileme düğmesi çıkıyor.
- Görevler ve talep panosu, kayıtların tamamı gösterilmiyorsa bunu söylüyor. Projelerdeki "Görevler" bağlantısı tüm görevleri açıyor.
- Talep CSV'si ekrandaki sekme, arama ve tüm süzgeçlerle aynı kayıtları indiriyor.

### Güvenlik

- Kimse kendi başvurusunu onaylayamıyor. İşten ayrılan ya da birim değiştiren onaycının işleri başvuru sahibine devredilirse onay, yöneticiye ya da sistem yöneticisine geçiyor.
- İç nota eklenen dosyayı talep sahibi göremiyor ve indiremiyor. Önceden eklenmiş dosyalar görünür kalır.

## [1.5.1] - 2026-12-23

### Düzeltildi

- Başvuru, destek talebi, anket ve hesap onayı kaydedilirken bağlantı koparsa yarım kayıt kalmıyor: ya tamamı kaydedilir ya hiçbiri.

## [1.5.0] - 2026-12-23

### Eklendi

- Onaylanmış izin iptal edilebiliyor: çalışan izin başlamadan, İK sonrasında da. Neden yazmak zorunlu; yıllık izin günleri bakiyeye döner, onaylayanlara bildirim gider.

### Düzeltildi

- Uzun ret gerekçesi ya da açıklama yazılınca bildirim kaybolmuyor; bildirimde kısaltılır, tam metin başvuruda kalır.
- Alana sığmayan metin ya da sayı "beklenmeyen hata" yerine anlaşılır bir uyarı veriyor.
- Oturum yenilenirken kısa bir ağ ya da sunucu kesintisi olursa kullanıcı çıkışa atılmıyor.

### Güvenlik

- Parola sıfırlanınca kişinin kayıtlı passkey'leri de siliniyor.
- Parola değiştirirken mevcut parola 5 kez yanlış girilirse 5 dakika bekletiliyor.
- Kişinin rolü ya da rolün yetkileri değişince eski yetkiler 15 dakika daha çalışmıyor; açık oturum hemen yenileniyor.
- IT personeli kendi yöneticisini, departmanını ve işe giriş tarihini değiştiremiyor.

## [1.4.1] - 2026-12-22

### Düzeltildi

- Yeni yılda izin bakiyeleri kendiliğinden açılıyor: hak ediş kıdemden hesaplanır, kullanılmayan günler devreder. Önceden 1 Ocak'ta herkesin bakiyesi 0 görünüyor ve İK listesi boşalıyordu.
- Geçmiş yıla ait bekleyen izin, yeni yılda onaylanınca devreden günlerden düşüyor.
- Mesajlar iki sekmede açıkken gelen mesaj "çözülemedi" olarak kalmıyor; aynı anda açılan sekmeler tek cihaz kaydediyor.
- Şifreli mesaj anahtarları yüklenirken bağlantı koparsa mesajlaşma o tarayıcıda kilitlenmiyor.
- Redis kapalıyken talep açmak ya da kullanıcı güncellemek, kayıt yapıldığı hâlde hata döndürmüyor.

## [1.4.0] - 2026-12-16

### Eklendi

- Kendi kendine kayıt (`POST /api/auth/register`, `/register` sayfası). Yalnızca izinli e-posta alan adından ve Çalışan rolüyle; canlı katmanda kapalı.
- `GET /api/stats`: duruma göre talep sayıları, 60 saniye önbellekli.
- Geçici parola (hesap açma, talep onayı, parola sıfırlama) çalışanın kurumsal e-postasına da gönderiliyor; gönderilemezse ekranda uyarı çıkıyor.
- Formlarda hazır seçimler: departmana göre unvanlar ve yönetici, kayıtlı lokasyonlar, il listesi.
- Arayüze yeni tasarım ve animasyonlar; telefon alanları yalnız rakam ve telefon işaretlerini kabul ediyor.

### Düzeltildi

- Dini bayram tatilleri 2033 sonuna kadar tanımlı (Diyanet listesi); izin en fazla bir yıl sürebiliyor ve 2033 sonrasına alınamıyor.
- Aynı anda gelen iki istek artık çakışan izin, çift ciro, fazla lisans kurulumu, çakışan nöbet ya da fazla cihaz oluşturamıyor (tek API kopyasında).
- Çıkışta, tarayıcıda şifreli mesaj varsa "ortak bilgisayar mı?" diye soruluyor; istenirse cihaz ve mesaj geçmişi siliniyor.
- İkon paketi küçüldü (732 KB yerine yaklaşık 49 KB); sayfa daha hızlı açılıyor.
- Onay beklerken formun adımları kısaltılırsa onay/ret artık sunucu hatası vermiyor.
- Departman çalışanı, göremediği başvuruyu tamamlayamıyor (önceden işlem kaydedilip "yetkiniz yok" dönüyordu).
- Yanıt alınmış ankette soru tipi değiştirilemiyor; aynı kimlikli sorular ayrı kimlik alıyor (sonuç ekranı bozulabiliyordu).

### Güvenlik

- Boş canlı veritabanı artık demo hesap üretmiyor; `ADMIN_EMAIL` ile tek yönetici açılıyor ve ilk girişte parola değiştiriliyor. Giriş ekranı demo listesini canlıda göstermiyor.
- Kullanıcı yönetimi yetkisi (IT) artık kendi rollerini değiştiremez; İK, CEO ve Genel Müdür gibi hassas yetkili hesapları yönetemez ve bu rolleri atayamaz (Super Admin / Admin yapar).
- Departman müdürü onay adımı olmayan (ya da yalnızca "formdaki kişi" adımlı) form kaydedemez; bu tür form başvuruyu anında onaylıyordu. Sistem yöneticisi tanımlayabilir.
- Giriş istemeyen sağlık uçları (`/health/ready`) artık hata metni döndürmez; yalnızca bileşen adı, durumu ve süresi.

## [1.3.1] - 2026-12-14

### Düzeltildi

- Veritabanı ya da ağ kısa süre kesildiğinde bildirimler ölü kuyruğa düşüp kaybolmuyor; bağlantı dönünce işleniyor.
- Sistem sağlığı ekranı ölü kuyruktaki mesaj sayısını gösteriyor.
- Hatalı giriş sayacı süresiz kalamıyor.

## [1.3.0] - 2026-12-14

### Düzeltildi (yerleşim)

- Pencere daraltılınca ya da tablet döndürülünce üst çubuk anlık olarak taşmıyor.

### Düzeltildi (ikinci denetim turu)

- Form tasarımcısında seçim alanının seçenekleri virgülle yazılabiliyor.
- Gece yarısından sonra (00:00–03:00) girilen ciro, aynı mağaza ve gün için ikinci kez girilemiyor.
- Talep CSV'sindeki saatler her ortamda Türkiye saati.
- Klavye erişimi: tablo satırları, yönlendirme kuralı silme ve pencerelerde odak.
- Kopyalanamayan geçici parola için hata; boş içerik sekmelerinde açıklama.
- Envanter penceresi kapatılınca yarım kalan giriş sonraki açılışta görünmüyor.
- Talep listesindeki filtre yazıları dizüstü ekranında kesilmiyor.

### İyileştirildi

- Gösterge panelinde çözülmüş taleplerin SLA oranı ve ortalama süresi artık veritabanında hesaplanır; talep sayısı büyüdükçe panel yavaşlamaz.

### Güvenlik

- **Yönetici hesapları korunur:** "kullanıcı yönetimi" yetkisi artık Super Admin, Admin ya da rol yönetme yetkili bir hesabın e-postasını değiştirmeye, parolasını sıfırlamaya, hesabı kapatıp açmaya veya rollerini değiştirmeye yetmez; bu işlemler Super Admin'e aittir. Önceden IT personeli bu yolla bir yönetici hesabını ele geçirebilirdi.
- **GitHub Actions eylemleri commit SHA'sına sabitlendi;** PR'lara bağımlılık incelemesi ve belge bağlantı denetimi eklendi.
- **API yanıtları önbelleğe alınmaz:** `/api` altındaki tüm yanıtlara (hata yanıtları dahil) `Cache-Control: no-store` eklendi; kişisel veri tarayıcıda ya da aradaki bir önbellekte saklanmaz. Kendi başlığını yazan uçlara (profil fotoğrafı: `private, max-age=3600`) dokunulmaz.

### Düzeltildi

- **Mesaj kuyruğu kesintisinde bildirim kaybı:** 20 kez yayınlanamayan olay kalıcı olarak atlanıyordu; artık sıranın sonunda yeniden denenir. Dağıtımdan sonra daha önce atlanmış olaylar da gönderilir.
- Departmanı olmayan çalışan, departmansız herhangi bir varlığı talebe bağlayamaz.
- Ekli bir dosyayı yeniden eklemek artık 500 vermez; benzersizlik ve ilişki ihlalleri 409/400 döner.
- Silme gibi işlemler başarısız olduğunda arayüz her durumda hata gösterir.
- **RabbitMQ sağlık kontrolü yoğun makinede yanlış alarm veriyordu:** kontrolün zaman aşımı 5 saniyeydi, yoğun bir Docker ortamında `rabbitmq-diagnostics ping` 16 saniyeye kadar sürdüğü için sağlıklı aracı "sağlıksız" görünüyor ve ona bağlı olan API açılmıyordu. Zaman aşımı 20 saniyeye, kontrol aralığı 30 saniyeye çıkarıldı (toplam tolerans süresi aynı: 5 dakika).

## [1.2.7] - 2026-12-10

### Güvenlik

- **Parola değişince açık oturumlar da kapanır:** kullanıcı parolasını değiştirdiğinde ya da yönetici sıfırladığında yalnızca yenileme jetonları değil, süresi dolmamış erişim jetonları da anında geçersiz olur. Önceden çalınmış bir erişim jetonu parola değişse bile en çok 15 dakika çalışırdı. Değiştirmeyi yapan kullanıcının o istekte aldığı yeni jeton etkilenmez. Parola sıfırlamadaki yenileme jetonu iptali de artık parola değişikliğiyle aynı kayıt işleminde yapılır. Daha önce testi olmayan iki yol için test eklendi.
- **Bağımlılık açıkları kapatıldı (10 Aralık'ta yayımlanan iki bildirim):** `Microsoft.Extensions.Identity.Core` 10.0.15 → 10.0.16 (GHSA-47j5-f64q-w7xc, hizmet reddi, orta) ve `Microsoft.Bcl.Cryptography` 10.0.2 → 10.0.16 (GHSA-jhxf-6qff-p2jg, hizmet reddi, yüksek). İkincisi `Fido2` ve `JwtBearer` üzerinden dolaylı geliyordu; yamalı sürüme doğrudan referansla sabitlendi. **1.2.6 ve öncesi imajlar etkilenen derlemeleri içerir.**

### Eklendi

- **Güvenlik belgeleri** (`docs/security/`): tehdit modeli (bilinen boşluklarıyla), olay müdahale rehberi ve KVKK teknik önlemleri / veri envanteri. Yalnızca belge; yazılım davranışı değişmedi.

## [1.2.6] - 2026-12-10

### Güvenlik

- **İmaj taraması ve SBOM:** Yeni "Tedarik zinciri" iş akışı (`.github/workflows/supply-chain.yml`) her gönderimde, her çekme isteğinde ve haftada bir üç imajı (api, worker, web) derler; düzeltmesi çıkmış HIGH/CRITICAL zafiyet varsa başarısız olur ve her imaj için CycloneDX biçiminde SBOM üretip 90 gün saklar. Tarama aracı (Trivy eylemi) etiket yerine commit'e sabitlidir.
- **Web imajı:** Taban imaj `nginx:1.27-alpine`'den `nginx:1.30-alpine`'e yükseltildi; eski taban imajda düzeltmesi çıkmış 80 HIGH/CRITICAL zafiyet vardı (3'ü CRITICAL).
- **Alpine paketleri:** api, worker ve web imajları derleme sırasında `apk upgrade` çalıştırır; taban imaj yayımlanmış güvenlik düzeltmelerinin gerisinde kalsa da (örn. `busybox` CVE-2026-140044) düzeltme imaja girer. Üç imajda düzeltmesi çıkmış HIGH/CRITICAL zafiyet kalmadı.

## [1.2.5] - 2026-12-10

### Güvenlik

- **Docker sertleştirme:** `api`, `worker` ve `web` konteynerleri artık tüm Linux yeteneklerini bırakır (`cap_drop: ALL`; nginx için yalnızca başlangıçta gereken dört yetenek geri verilir), kök dosya sistemi salt okunurdur (yazılabilir yerler yalnızca `/tmp` ve birimler), bellek ve işlem sayısı sınırlıdır. Tüm servislerde ayrıcalık yükseltme kapalıdır (`no-new-privileges`). Ağ ikiye ayrıldı: portal (`web`) yalnızca API'nin bulunduğu `edge` ağındadır; PostgreSQL, Redis ve RabbitMQ yalnızca `data` ağındadır, yani ele geçirilen bir portal konteyneri veritabanına ağdan ulaşamaz. Canlı katmanda Caddy de yetenekleri bırakır (yalnızca 80/443 için `NET_BIND_SERVICE` kalır).
- **Anonim anketler:** Yanıtlayan kimliği anahtarsız SHA-256 ile tutuluyordu; veritabanını okuyan biri her çalışan için aynı özeti hesaplayıp anonim yanıtı kişiye bağlayabilirdi. Artık gizli anahtarlı (HMAC) özet kullanılır (şifreleme anahtarından türetilir, yeni gizli değer gerekmez). Mevcut kayıtlar açılışta otomatik çevrilir; "zaten yanıtladınız" denetimi eski ve yeni biçimde çalışmaya devam eder, anahtar döndürülünce de bozulmaz.
- **CSV dışa aktarma:** Başlığı `=`, `+`, `-` veya `@` ile başlayan bir talep, raporu Excel'de açan kişinin bilgisayarında formül olarak çalışabiliyordu (örn. `=HYPERLINK(...)`). Bu hücrelerin başına artık `'` konur.
- **Önbellek temizleme:** Yönetici ekranındaki önek koruması, `stajdesk:r` gibi kısa bir önekle giriş hız sınırı sayaçlarının silinmesine izin veriyordu; artık reddedilir.
- **Anketler:** Pasif (taslak/kapatılmış) bir anketin soruları, kimliği bilen herhangi bir çalışan tarafından açılabiliyordu; artık yalnızca anket yöneticileri görür.
- **E2EE anahtar tüketimi:** Giriş yapmış biri, başkasının tek kullanımlık anahtarlarını mesaj göndermeden tüketip yeni sohbet başlatılmasını engelleyebiliyordu. `claim` ucu artık aynı kişi için aynı hedefe 10 dakikada 10 çağrıyla, mesaj gönderimi kullanıcı başına dakikada 60 ile sınırlı. Hız sınırlayıcı kimlik doğrulamadan sonra çalışır (kullanıcı başına sınırlar için).
- **Banner bağlantısı:** `//evil.com` ve `/\evil.com` gibi protokolsüz adresler site içi yol sayılıp kabul ediliyordu (genel ana sayfada başka siteye yönlendirme). Artık yalnızca `https://`, `/yol` ve `#` kabul edilir.
- **İzin takvimi:** Departmanı olmayan kullanıcı, departmanı olmayan herkesin iznini görüyordu; artık yalnızca kendi iznini görür.
- **Form devri:** Form yöneticisi, formun sahibi departmanını başka departmana değiştirebiliyordu; artık yalnızca sistem yöneticisi değiştirebilir.
- **Refresh yarışı:** İki sekme aynı çerezle aynı anda oturum yenileyince ikincisi "token yeniden kullanımı" sayılıp kullanıcının tüm oturumlarını kapatıyordu. Yenileme artık atomik sahiplenilir; döndürmeden sonraki 10 saniyede gelen eski token oturumları kapatmaz (`REFRESH_IN_PROGRESS`), arayüz yeni çerezle bir kez daha dener. Süre sonrasında yeniden kullanım yine çalıntı sayılır ve tüm oturumlar kapanır.
- **Hesap varlığı sızıntısı:** Olmayan e-postada parola karması hesaplanmadığı için yanıt daha hızlıydı; artık sahte bir karma doğrulanır, süre hesabın var olup olmadığını belli etmez.
- **Sahte `X-Forwarded-For`:** Başlık artık yalnızca özel ağlardaki (127/8, 10/8, 172.16/12, 192.168/16, ::1, fc00::/7) ara katmandan kabul edilir; API yanlışlıkla doğrudan internete açılsa bile hız sınırı ve denetim kaydındaki IP sahtelenemez.
- **Swagger** varsayılan olarak kapalıdır (`Swagger:Enabled=false`); geliştirme ve Docker geliştirme kurulumu açıkça açar.
- **Canlıda `AllowedHosts`** yalnızca `<DOMAIN>` ve `localhost` olarak kısıtlandı.
- **Dosya yolu:** Kök klasör kontrolü dizin ayracıyla yapılır; `uploads` köküne `uploads-evil` gibi aynı önekli kardeş klasör artık kabul edilmez.

- **Giriş hız sınırı:** Sayaç yalnızca e-postaya bakıyordu; biri başkasının e-postasıyla 5 hatalı deneme yaparak o kişiyi 5 dakika girişten engelleyebiliyordu. Artık e-posta+IP (5 dk'da 5), IP (5 dk'da 30, `Auth:RateLimit:MaxAttemptsPerIp`) ve hesap (15 dk'da 25) ayrı sayılır. Docker geliştirme kurulumunda IP sayacı kapalıdır (herkes tek ağ geçidi IP'siyle görünür), canlıda açıktır.
- Redis erişilemezse giriş sayaçları süreç içi belleğe düşer; sınır tamamen kalkmaz.
- `/api/auth/refresh` ve `/api/auth/logout` uçlarına hız sınırı eklendi.

### Düzeltildi

- **Beğeni ve "yararlı" oyları:** Takdir beğenisi ve bilgi bankası "yararlı" oyu için kişi başına sınır yoktu; tek kişi sayacı sınırsız artırabiliyordu. Artık kişi başına bir kez sayılır (tekrar tıklamak hata vermez, sayı artmaz). **Veritabanı değişikliği:** `achievement_likes` ve `knowledge_votes` tabloları eklenir; mevcut sayaçlar korunur.
- **Zimmet çakışması:** Aynı varlığa aynı anda iki zimmet/iade/düzenleme yazılabiliyor, son yazan öncekini eziyordu. Varlığa eşzamanlılık belirteci (`Version`) eklendi; çakışan ikinci işlem 409 alır. **Veritabanı değişikliği:** `assets` tablosuna `Version` sütunu eklenir (mevcut kayıtlar etkilenmez).
- Ankete beklenmeyen türde yanıt (seçime sayı, puana `3.5`, metne sayı) "beklenmeyen hata" (500) veriyordu; artık ilgili soruda doğrulama hatası (400) döner.
- Proje ve mağaza kodu, kayıtta büyük harfe çevrilip kırpıldığı hâlde benzersizlik kontrolü ham değerle yapılıyordu (`prj-1` kontrolü geçip veritabanı hatası verirdi); artık "kod kullanılıyor" (409) döner.
- **Eşzamanlı işlemler:** İki onaylayıcı aynı başvuruya aynı anda karar verince veya onay ile iptal çakışınca son yazan öncekini sessizce eziyor, iki izin aynı anda onaylanınca bakiyeden düşülen gün kayboluyordu. Başvuru ve izin bakiyesine eşzamanlılık belirteci (`Version`) eklendi; çakışan ikinci işlem "kayıt değişti, sayfayı yenileyip tekrar deneyin" (409) yanıtı alır, ilk işlem korunur. **Veritabanı değişikliği:** `form_submissions` ve `leave_balances` tablolarına birer `Version` sütunu eklenir (mevcut kayıtlar etkilenmez; açılışta otomatik uygulanır).
- `startDate`/`endDate` alanı olmayan bir izin formu başvuruda "beklenmeyen hata" (500) veriyordu; artık eksik alanı söyleyen açık bir hata (400) dönüyor.

- **Yıllık izin bakiyesi yıl sınırında:** Başvuru her zaman bu yılın bakiyesine karşı doğrulanıyor, onayda ise iznin başlangıç yılının bakiyesinden düşülüyordu. Aralıkta verilen Ocak izni, bu yılın hakkına bakılarak onaylanıp hakkı 0 olan yeni bir bakiye açarak negatife düşüyor, bu yılın hakkı da dokunulmadan kalıyordu (aynı hak iki kez kullanılabiliyordu). Artık iznin yazılacağı yıl tek kuralla belirlenir ve doğrulama, bekleyen toplamı ve düşüm aynı yılı kullanır: başlangıç yılının bakiyesi tanımlıysa o yıl, değilse bu yıl. Yıl sınırını aşan izin tamamen başlangıç yılına yazılır.
- Sayı ve para alanlarına çok büyük bir değer girilince "beklenmeyen hata" (500) yerine alan hatası (400) dönüyor.
- Erişilebilirlik: kişi arama ve "İlgili cihaz" alanları ile limit kaydet düğmesinin ekran okuyucu adı yoktu; logo aynı kimliği sayfada iki kez kullanıyordu.
- Görev, duyuru, nöbet ve mağaza kaydında, kayıt listenin sınırı ya da süzgeci dışında kalırsa veri yazılıyor ama ekranda "beklenmeyen hata" çıkıyordu; yeniden deneme çift kayda yol açabiliyordu.

- Belgeler güncellendi: veri modeli (eşzamanlılık belirteci, beğeni/oy tabloları, anket özeti), E2EE hız sınırları ve `409 CONCURRENCY_CONFLICT` yanıtı.

## [1.2.4] - 2026-12-08

### Güvenlik

- **İzin takvimi:** İzin türü (ör. hastalık izni) aynı departmandaki herkese görünüyordu. Artık yalnızca izin sahibi, yöneticisi, İK ve admin görür; diğerleri "İzinli" görür.

### Değiştirildi

- CI, uçtan uca testleri her gönderimde sıfır veritabanıyla çalıştırır.
- README ve güvenlik özeti güncel özellikleri ve test sayılarını yansıtır.

## [1.2.3] - 2026-12-08

### Güvenlik

- **Canlıda CORS:** Canlı yapılandırma yalnızca ilk geliştirme adresini eziyordu; `http://localhost:3000` izinli kalıyordu. Artık yalnızca `https://<DOMAIN>` izinlidir.

### Değiştirildi

- API, veritabanındaki şifreli veriyi çözemeyen bir anahtarla artık açılmaz ve nedenini günlüğe yazar. Önceden sağlıklı görünüyor ama giriş "beklenmeyen hata" veriyordu.
- Yedekleme rehberi `.env` ve şifreleme anahtarının yedeğini, Windows PowerShell uyarısını ve geri yükleme sırasını anlatır; canlıya alma listesi güncellendi.

## [1.2.2] - 2026-12-08

### Güvenlik

- **Günlüğe sahte satır ekleme (log forging):** İstek yolundaki satır sonu (`%0D%0A`) API günlüğünde yeni bir satır başlatabiliyordu; giriş yapmadan da denenebiliyordu. Tüm günlük olaylarındaki metin artık tek satırda tutulur (`SingleLineEnricher`).
- `scripts/setup-secrets.mjs` demo parolasını artık ekrana yazmaz; parola `.env` içindeki `SEED_DEFAULT_PASSWORD` satırından okunur.
- Depoya CodeQL kod güvenlik analizi (C# ve TypeScript) eklendi; bulduğu 8 uyarı kapatıldı.

## [1.2.1] - 2026-12-08

### Düzeltildi

- **Erişilebilirlik:** Form alanlarının etiketleri alanlara bağlı değildi (165 alandan yalnızca 5'i); ekran okuyucular alan adlarını okuyamıyor, etikete tıklamak alana odaklamıyordu. Ortak `Field` bileşeni artık etiketi, hata ve yardım metnini (`aria-describedby`) otomatik bağlar, hatalı alanı `aria-invalid` ile işaretler; zorunlu "*" işareti ekran okuyucudan gizlenir.
- **Kullanıcılar › Roller:** Departman değişikliği departmana bağlı rolü sunucuda kaldırdıktan sonra ekran eski rol seçimini göstermeye devam ediyordu; ardından "Rolleri kaydet" kaldırılan rolü sessizce geri ekliyordu. Kayıttan sonra roller sunucudan yeniden okunur.

## [1.2.0] - 2026-12-07

### Güvenlik

- **İşten ayrılış (leaver):** hesap devre dışı bırakılınca süresi dolmamış erişim belirteci artık hemen reddedilir (önceden en çok 15 dk açık kalıyordu; Redis iptal işareti, belirteçlere `iat` eklendi), passkey kayıtları silinir, E2EE cihazları iptal edilir ve `AccessRevoked` denetim kaydı yazılır. Yeniden etkinleştirilen kullanıcı passkey ve E2EE cihazını yeniden eklemelidir. Karar: `docs/architecture/decisions/0010-holding-ik-kapsami.md`.
- **Uçtan uca şifreli birebir mesajlaşma** (Olm / Double Ratchet, `@matrix-org/olm`): mesajlar tarayıcıda şifrelenir, yalnızca alıcının cihazlarında çözülür; sunucu içeriği göremez, yalnızca kimin kime ne zaman yazdığını bilir. Çoklu cihaz, tek kullanımlık anahtarlar, cihaz kaldırma ve karşılaştırma için güvenlik kodları (Güvenlik paneli). Düz metin gönderim kapatıldı (`POST /api/messages` → 410); eski mesajlar salt okunur ve "şifresiz (eski)" etiketlidir. **Yeni eklenen cihaz eski şifreli mesajları okuyamaz.** CSP'ye yalnızca WebAssembly için `'wasm-unsafe-eval'` eklendi (`eval` yok). Veritabanı: `e2ee_devices`, `e2ee_one_time_keys`, `e2ee_messages`, `e2ee_envelopes` (yeni tablolar, ek yönlü migration `AddE2ee`). Ayrıntı ve sınırlar: `docs/guides/e2ee.md`.
- Kişisel veriler (telefon, hakkımda, doğum tarihi) veritabanında AES-256-GCM ile şifreli saklanır: alan başına HKDF ile türetilen anahtar, rastgele nonce, sürümlü anahtar (`enc:v1:…`) ve anahtar döndürme. Anahtar `ENCRYPTION_KEY_1` ortam değişkenindedir (`node scripts/setup-secrets.mjs` üretir); **kaybedilirse veri geri getirilemez, yedeğinizi veritabanı yedeğinden ayrı saklayın**. Mevcut kayıtlar açılışta otomatik şifrelenir (migration `EncryptPersonalData`: `users."BirthDate"` `date` → `text`; `Phone` ve `Bio` `text`). Denetim günlüğü bu alanların değerini artık yazmaz. Ayrıntı: `docs/guides/encryption.md`.

### Eklendi

- **Departman değişikliği (mover):** Kullanıcının departmanı değişince departmana bağlı roller (Yönetici, Departman müdürü, Direktör, İK, IT) otomatik kaldırılır; kurum geneli roller kalır. Eski departmanın müdürüyse bağlı çalışanları ve bekleyen onayları seçilen devralana geçer (zorunlu). Kaydetmeden önce sonuçlar gösterilir ve onaylatılır; açık erişim belirteci iptal edilir, yenilenen belirteç yeni rollerle gelir. API: `GET /api/users/{id}/mover?departmentId=`, `PUT /api/users/{id}` gövdesine `handoverToUserId`.
- **Hesap devri:** Kullanıcıyı devre dışı bırakırken devralacak kişi seçilir (Kullanıcılar › Devre dışı bırak); ayrılanın açık talepleri, görevleri, projeleri, bekleyen onayları, bağlı çalışanları ve yönettiği departman/mağaza tek işlemde devralana geçer. Devredilecek kayıt varsa devralan zorunludur; hiçbir kayıt silinmez. Zimmetli cihazlar devredilmez (IT iade bildirimi alır). API: `GET /api/users/{id}/handover` (önizleme), `POST /api/users/{id}/deactivate` gövdesine `handoverToUserId`.
- Passkey (WebAuthn) ile giriş: giriş ekranında "Passkey ile giriş yap" (kullanıcı adı gerekmez), Profil › Parola ve güvenlik altında passkey ekleme/silme (en çok 10). Cihazda biyometrik/PIN doğrulaması zorunlu; sunucuya yalnızca açık anahtar kaydedilir. Meydan okuma sunucuda üretilir, 5 dakika geçerli ve tek kullanımlıktır; kaynak (origin) ve RP kimliği yapılandırmadan doğrulanır (`Auth:Passkey:RpId`, `Auth:Passkey:Origins`; varsayılan `Cors:Origins`). Parola ve e-posta kodu girişi alternatif olarak kalır. Veritabanı: `passkey_credentials`, `passkey_challenges` (yeni tablolar, ek yönlü migration `AddPasskeys`). Kütüphane: Fido2NetLib (`Fido2.AspNet`).

- Profil fotoğrafı (yalnızca İK): yeni `users.photo_manage` yetkisi yalnızca İK rolündedir; çalışan, IT, Admin ve Super Admin fotoğraf yükleyemez/değiştiremez. Fotoğraf Çalışan Rehberi'nden yüklenir (PNG/JPG/WEBP, en çok 2 MB, imza doğrulamalı); herkes görüntüleyebilir. Veritabanı: `users."PhotoFileId"` (boş olabilir, ek yönlü migration `AddUserPhoto`; dosya silinirse boşalır).

## [1.1.0] - 2026-12-06

### Güvenlik

- Redis artık parolalı; `setup-secrets` eski `.env` dosyalarına eksik parolayı kendisi ekler.
- PostgreSQL, Redis, RabbitMQ, Seq, Mailpit ve API portları yalnızca `127.0.0.1`'e açılır (önceden tüm ağa açıktı).
- Arayüze içerik güvenlik politikası (CSP), `Permissions-Policy` ve `Cross-Origin-Opener-Policy` eklendi.
- JS/CSS dosyalarında güvenlik başlıkları eksikti (nginx başlık mirası); tüm yanıtlara uygulanıyor.
- Yazı tipleri uygulamayla sunuluyor; Google Fonts'a istek gitmiyor.
- Canlı ortam katmanı: Caddy ile otomatik HTTPS, HSTS, kapalı yönetim portları, Swagger kapalı.

### Eklendi

- **Yeni sürüm bildirimi:** yayımlanmış sürüm `/version.json`'dan okunur; çalışandan kesin yeniyse ekranın üstünde tam genişlikte şerit çıkar ("Sistem güncellendi! Güncellemek ister misiniz?" · Evet / Hayır). Evet: kaydedilmemiş veri varsa önce onay, sonra yenileme ve yeni sürümün yüklendiğinin doğrulanması (en fazla 2 deneme, döngü yok). Hayır: o sürüm hatırlanır, diğer sekmelerde de kapanır, daha yeni sürümde yeniden çıkar. Ağ hatası sessizce yok sayılır.
- **Sürüm Geçmişi** sayfası (`/releases`, kullanıcı menüsü ve altlıktaki sürüm numarasından): en yeniden eskiye, yayın tarihi, "Güncel sürüm" / "Kullandığınız sürüm" etiketleri, Yenilikler / İyileştirmeler / Düzeltmeler. Kayıtlar `frontend/src/releases/releases.json`'dan gelir; sürüm, bu dosya ve CHANGELOG tutarlılığı testle denetlenir.
- Ortak sayfa altlığı: logo, marka adı, ince ayırıcı çizgi, sürüm numarası.
- CI "Sürüm hatırlatması": arayüz son sürüm etiketinden beri değişip sürüm artırılmadıysa `main`'e her push'ta (engellemeyen) uyarı verir.
- Sürüm tek kaynağı `frontend/package.json`; derlemede `__APP_VERSION__` ve `dist/version.json` üretilir. Sürüm etiketi ile `package.json` uyuşmazsa sürüm iş akışı imajları basmaz.
- Mimari testleri: katman bağımlılıkları ve adlandırma kuralları derlemede denetlenir.
- README için gerçek arayüzden, kurgusal veriyle ekran görüntüsü alan betik (`npm run screenshots`).
- Belgeler: karar kayıtları (ADR), demo, ayarlar, test ve yedekleme rehberleri.
- GitHub şablonları: hata bildirimi, özellik önerisi, pull request, Dependabot.
- Data Protection anahtarları kalıcı birimde (`dpkeys`) saklanır.

### Değişti

- **Düzen:** İçerik, menü ve üst çubuktan kalan genişliği kullanır (1500 px sınırı kalktı; üst sınır 2400 px). Ana sayfa kartları tek, dengeli ızgarada: satırlar kenardan kenara dolar, satırdaki kartlar eşit yükseklikte olur, son satırdaki boş sütun kapanır.
- **Koyu tema:** OLED esintili derin siyah zemin ve katmanlı yüzeyler (zemin, kenar çubuğu, kart, yükseltilmiş yüzey); marka kırmızısı aynen korundu. Üst çubuğun altında ince gradient ayırıcı, aktif menü öğesinde ve karşılama kartında 1 px gradient kenarlık, tıklanabilir kartlarda hover/odak parıltısı.
- **Sol menü:** daraltılmışken ikon ipuçları hover ve klavye odağında görünür; `aria-expanded`; mobil çekmece Escape ile kapanır, odağı yönetir ve Tab ile dışına çıkılamaz.

- Tanıtım sayfası canlı: haber, banner, ilan ve etkinlikler dakikada bir, hava durumu 10 dakikada bir kendiliğinden yenilenir.
- Bağımlılıklar güncellendi: 10 NuGet paketi, 8 GitHub Actions eylemi (küçük sürümler).

- API, Domain ve Worker kodu özellik klasörlerine ayrıldı; her dosyada tek tip.

### Düzeltildi

- Masaüstünde menü daraltılmışsa telefondaki menü çekmecesi etiketsiz (yalnızca ikon) açılıyordu.
- Koyu temada menü grup başlıkları ve form placeholder'ları WCAG AA kontrastının altındaydı (3,4–4,0); artık ≥ 5,1.

- Edge'de parola kutusunda tarayıcının kendi göz düğmesi uygulamanınkiyle birlikte görünüyordu.
- Demo verisindeki izin başvurusu özeti, hesaplanan iş günüyle uyuşmuyordu.
- Yoğun saatlerde TCMB 6 saniyeden geç yanıt verince döviz kurları gösterilemiyordu; kur ve altın kaynakları artık aynı anda istenir.
- Boş veritabanı doldurulurken EF Core sırasız `Take` uyarısı veriyordu.
- Postman koleksiyonundaki örnek istekte gerçek bir mağaza adı geçiyordu.
- Docker yeniden açıldığında PostgreSQL, Redis, RabbitMQ, Seq ve Mailpit kendiliğinden başlamıyordu; portal açılıyor ama veri gelmiyordu. Tüm servisler `restart: unless-stopped`.
- "Bugün" bazı yerlerde UTC'ye göre hesaplanıyordu: gece 00:00-03:00 arası günün cirosu "ileri tarihli" sayılıyor, raporlar ve panodaki günlük grafikler günü 3 saat kaydırıyor, doğum günleri bir gün geç görünüyordu. Takvim günü artık her yerde Türkiye saatine göre (`BusinessTime`).
- Adında "İ" ya da "I" geçen mağazalar (İstanbul, İzmir, Isparta, Iğdır…) ciro bildiremiyordu: veritabanı ve C# Türkçe harfleri farklı küçültüyordu. Eşleşme artık Türkçe kurallarla yapılıyor; uçtan uca test bu mağazaları öncelikli seçiyor.
- RabbitMQ konteyneri her yeniden oluşturulduğunda farklı düğüm adıyla açıldığı için kuyrukta bekleyen bildirimler kayboluyordu; servise sabit ad (`hostname: rabbitmq`) verildi.
- Giriş yapmamış her ziyaretçide tarayıcı konsoluna 401 hatası düşüyordu: oturum çerezi yokken `/api/auth/refresh` artık `204` döner (çerez geçersizse `401` sürer). Uçtan uca test ziyaretçi sayfalarında hiç konsol hatası olmadığını denetler.
- Raporlar sayfasının varsayılan tarih aralığı gece 00:00-03:00 arası bir gün geriden başlıyordu.
- Telefondan ağ adresiyle (HTTP) girişte oturum çerezi `Secure` olduğu için saklanmıyor, her yenilemede oturum düşüyordu. Geliştirme kurulumunda kapalı, HTTPS canlı katmanda zorunlu.

## [1.0.0] - 2026-11-15

İlk sürüm.

### Eklendi

- Destek talepleri: SLA, otomatik yönlendirme, grup/kişi ataması, iç not, dosya eki, kanban, CSV.
- Envanter: donanım, yazılım lisansı, zimmet geçmişi.
- Form tasarımcısı ve çok adımlı onay motoru; formda seçilen kişiye onay.
- Departman uygulamaları: izin, avans, masraf, ciro, vardiya ve 38 standart form.
- E-posta doğrulama kodlu iki adımlı giriş.
- SignalR ile anlık bildirim, SMTP e-posta (geliştirmede Mailpit).
- İletişim modülleri, raporlar, genel tanıtım sitesi.
- CI (derleme, test, lint, gizli bilgi taraması) ve sürümde `ghcr.io` imajları.

[Yayınlanmadı]: https://github.com/toygarkeskin/StajDesk/compare/v1.6.0...HEAD
[1.6.0]: https://github.com/toygarkeskin/StajDesk/compare/v1.5.3...v1.6.0
[1.5.3]: https://github.com/toygarkeskin/StajDesk/compare/v1.5.2...v1.5.3
[1.5.2]: https://github.com/toygarkeskin/StajDesk/compare/v1.5.1...v1.5.2
[1.5.1]: https://github.com/toygarkeskin/StajDesk/compare/v1.5.0...v1.5.1
[1.5.0]: https://github.com/toygarkeskin/StajDesk/compare/v1.4.1...v1.5.0
[1.4.1]: https://github.com/toygarkeskin/StajDesk/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/toygarkeskin/StajDesk/compare/v1.3.1...v1.4.0
[1.3.1]: https://github.com/toygarkeskin/StajDesk/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.7...v1.3.0
[1.2.7]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.6...v1.2.7
[1.2.6]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.5...v1.2.6
[1.2.5]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.4...v1.2.5
[1.2.4]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.3...v1.2.4
[1.2.3]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.2...v1.2.3
[1.2.2]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.1...v1.2.2
[1.2.1]: https://github.com/toygarkeskin/StajDesk/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/toygarkeskin/StajDesk/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/toygarkeskin/StajDesk/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/toygarkeskin/StajDesk/releases/tag/v1.0.0
