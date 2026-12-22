# Uçtan uca şifreli mesajlaşma (E2EE)

Birebir mesajlar **uçtan uca şifrelidir**: içerik gönderenin tarayıcısında şifrelenir, yalnızca alıcının cihazlarında çözülür. Sunucu içeriği okuyamaz; yalnızca **kimin kime, ne zaman yazdığını** (üstveri) görür.

## Protokol

Kendi protokolümüzü yazmadık. **Olm** kullanılır (Double Ratchet; Matrix'in `libolm` kütüphanesi, `@matrix-org/olm` 3.2.15, WebAssembly). libolm 2016'da bağımsız bir güvenlik denetiminden geçmiştir (NCC Group). Matrix projesi libolm'u kullanımdan kaldırıp yerine Rust ile yazılmış **vodozemac**'ı koymuştur; vodozemac'ın bağımsız bir npm paketi yoktur (yalnızca büyük `matrix-sdk-crypto-wasm` paketinin içinde, Matrix sunucusu varsayan bir arayüzle gelir), bu yüzden bu projede libolm seçildi. **Bu bilinçli bir ödündür:** libolm'a yeni özellik gelmez, yalnızca düzeltme yapılır; ileride vodozemac'a geçiş değerlendirilmelidir. Olm'un yerini alacak bir sürüm çıkarsa değişimi `lib/e2ee/engine.ts` tek dosyada yapılır.

- Her tarayıcı profili bir **cihazdır**; kendi kimlik anahtarı (Curve25519) ve imza anahtarı (Ed25519) vardır. Özel anahtarlar cihazdan çıkmaz.
- Sunucuya yalnızca açık anahtarlar ve **tek kullanımlık anahtarlar** yüklenir. Bir kişiye ilk mesaj yazılırken alıcının her cihazı için bir tek kullanımlık anahtar alınır (sunucu aynı anahtarı iki göndericiye vermez).
- Mesaj, alıcının **her cihazı** ve gönderenin **diğer cihazları** için ayrı şifrelenir (cihaz başına bir "zarf"). Gönderen bu cihaza zarf yazmaz; kendi gönderdiğini yerel kayıttan okur.
- Sunucu, bir mesajın alıcının ve gönderenin **tüm** aktif cihazlarını kapsamasını zorunlu kılar; eksik cihaz mesajı hiç alamayacağı için istek `E2EE_DEVICES_CHANGED` ile reddedilir ve istemci anahtarları yenileyip bir kez daha dener.
- Mesaj gövdesi `{v, from, to, body, ts}` JSON'udur; alıcı `from/to` değerlerini sunucunun bildirdiğiyle karşılaştırır (mesaj başka sohbete kaydırılamaz).
- Aynı tarayıcının sekmeleri aynı anahtarları kullanır; şifreleme işlemleri tarayıcının sekmeler arası kilidiyle (Web Locks) sıraya girer.
- Düz metin gönderim yolu **kapatıldı** (`POST /api/messages` → 410 `PLAINTEXT_DISABLED`); hiçbir istemci sessizce şifresiz yola düşemez.

## Cihazda saklanan

IndexedDB (`stajdesk-e2ee-{kullanıcıId}`): Olm hesabı ve oturumları (Olm "pickle", cihazda üretilen rastgele anahtarla), çözülmüş mesaj geçmişi. Aynı tarayıcıda iki kullanıcının anahtarları ayrı veritabanlarındadır.

## Sunucuda saklanan

`e2ee_devices`, `e2ee_one_time_keys` (açık anahtarlar), `e2ee_messages` (gönderen, alıcı, zaman, okundu) ve `e2ee_envelopes` (cihaz başına şifreli metin). Bildirimler içerik taşımaz ("size şifreli bir mesaj gönderdi").

## Doğrulama (kimlik)

Sunucu anahtar dağıtıcısıdır; kötü niyetli bir sunucu sahte anahtar verebilir. Bunu yakalamak için **Güvenlik** panelinde her cihazın parmak izi (kimlik anahtarı) gösterilir: karşınızdaki kişiyle bu kodları başka bir kanaldan (yüz yüze/telefon) karşılaştırın. **Otomatik çapraz imzalama ve anahtar değişimi uyarısı yoktur**; karşılaştırma elle yapılır.

## Sınırlar (bilmeniz gerekenler)

- **Yeni cihaz eski mesajları okuyamaz.** Mesajlar yalnızca eklendikleri andaki cihazlara şifrelenir; cihaz eklemek ya da tarayıcı verisini silmek o cihazdaki geçmişi kaybettirir. Anahtar yedeği/geri yükleme **yoktur**.
- Bir kişinin hiç cihazı yoksa (Mesajlar sayfasını hiç açmadıysa) ona mesaj gönderilemez; açık bir hata gösterilir.
- Tek kullanımlık anahtar alma (`claim`) aynı kişi için aynı hedefe 10 dakikada 10 istekle, mesaj gönderimi kullanıcı başına dakikada 60 istekle sınırlıdır; böylece biri başkasının anahtarlarını mesaj göndermeden tüketemez. Normal kullanım (yeni sohbet, yeni cihaz) bunun çok altındadır; sınır aşılırsa `429` döner ve bir süre sonra tekrar denenir.
- Tek kullanımlık anahtar stoğu bittiğinde ve oturum yoksa yeni sohbet başlatılamaz; cihaz Mesajlar sayfasını açtıkça stoğu 50'ye tamamlar.
- Cihaz anahtarları sayfa betiğine karşı korunmaz: sayfada çalışan kötü amaçlı bir betik (XSS) anahtarlara erişebilir. Bu yüzden CSP sıkı tutulur (`script-src 'self' 'wasm-unsafe-eval'`; `eval` yok) ve üçüncü taraf betik yüklenmez.
- Üstveri (kim, kime, ne zaman, okundu) sunucuda açıktır. Yalnızca birebir mesajlar şifrelidir; grup sohbeti, dosya eki ve duyurular bu kapsamda değildir.
- Çıkışta, tarayıcıda cihaz anahtarı varsa "ortak bilgisayar mı?" diye sorulur; "Evet" cihazı kaldırır ve yerel anahtarlarla mesaj geçmişini siler. Oturum süresi kendiliğinden dolarsa soru sorulmaz.
- Eski (şifrelemeden önceki) mesajlar sunucuda düz metindir; salt okunur gösterilir ve "şifresiz (eski)" etiketi taşır.

## Geliştirici notları

- Motor: `frontend/src/lib/e2ee/engine.ts` (gerçek Olm ile `engine.test.ts`: şifreleme, ratchet, tekrar oynatma, kurcalama, çoklu cihaz, depodan geri yükleme).
- Sunucu: `E2eeService`/`E2eeController` (`api/e2ee/*`), testler `E2eeTests`.
- Bozuk bir ön anahtar mesajı tek kullanımlık anahtarı **tüketmez**: anahtar yalnızca çözme başarılı olunca silinir (testle doğrulanmıştır).
