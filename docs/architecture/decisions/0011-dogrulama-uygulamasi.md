# 0011. İsteğe bağlı doğrulama uygulaması (TOTP)

- **Durum:** Kabul
- **Tarih:** 2027-01-01

## Bağlam

[0004](0004-eposta-dogrulama-kodu.md) ikinci adım olarak e-posta kodunu seçti; herkesin telefonuna uygulama
kurdurmak pratik değildi. Bunun bedeli, ikinci adımın e-posta kutusu kadar güçlü olmasıdır (tehdit modeli S3).
Telefonuna uygulama kurmak isteyen kullanıcıya daha güçlü bir yol gerekiyordu.

## Karar

E-posta kodu varsayılan kalır. Kullanıcı profilinden doğrulama uygulamasını açarsa ikinci adımda yalnızca
uygulama kodu ya da yedek kod kabul edilir:

- RFC 6238: HMAC-SHA1, 30 saniye, 6 hane. Telefon saati için önceki ve sonraki 30 saniye de geçerlidir.
- Gizli anahtar AES-256-GCM ile şifreli saklanır. Bir kod yalnızca bir kez kullanılır.
- Uygulama adımı e-posta koduna **düşürülemez**; yoksa parolayı ve e-postayı ele geçiren biri özelliği atlatırdı.
- Hatalı denemeler giriş başına 5 ile, ayrıca kullanıcı bazında sınırlıdır; yeniden giriş yapmak hakkı yenilemez.
- Açma, kapatma ve yedek kod yenileme mevcut parolayı ister.
- 10 adet, 80 bitlik, tek kullanımlık yedek kod verilir; yalnızca özetleri saklanır.
- Parola sıfırlama ve hesap kapatma kaydı siler.

## Sonuçlar

- Özelliği açan kullanıcının e-posta kutusu ele geçirilse de hesabına girilemez.
- Hem telefonunu hem yedek kodlarını kaybeden kullanıcı IT'ye başvurur; parola sıfırlanınca e-posta koduna döner.
  Bu nedenle parola sıfırlama yetkisi ikinci adımı da kaldırma yetkisidir.
- Passkey girişi etkilenmez; kendisi iki adım sayılır.
- Uygulama kodu, sahte giriş sayfasına yazılırsa çalınabilir. Oltalamaya dayanıklı seçenek passkey'dir.
- Karekod tarayıcıda çizilir (`qrcode.react`); anahtar dış servise gitmez.

## Değerlendirilen seçenekler

| Seçenek | Neden seçilmedi |
|---|---|
| Herkese zorunlu tutmak | 0004'teki gerekçe sürüyor: mağaza personelinin kişisel telefonuna uygulama kurdurmak gerekir |
| Telefon kaybında e-posta koduna izin vermek | İkinci adımı yeniden e-posta kutusunun gücüne indirir |
