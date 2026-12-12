# Güvenlik incelemesi

Kapsam: kaynak kod incelemesi, yerel izole ortamda temel yoklama ve otomatik taramalar. **Bağımsız sızma testi değildir**
ve hiçbir yasal uyum (KVKK, GDPR) iddiası taşımaz. Bilinen tehditler ve boşluklar için [tehdit modeli](../security/threat-model.md).

| Alan | Sonuç | Nasıl bakıldı |
|---|---|---|
| Kimlik doğrulama (parola, e-posta kodu, passkey) | Sorun görülmedi | Kod + e2e |
| JWT imza / `alg=none` / değiştirilmiş yük | Reddediliyor | Canlı yoklama |
| Yenileme jetonu döndürme ve yeniden kullanım | Uygulanıyor | Kod + testler |
| Oturum iptali (parola, devre dışı bırakma, departman değişimi) | Uygulanıyor | Kod + testler |
| Giriş hız sınırı, kullanıcı sayımı | Uygulanıyor; yanıtlar ayırt edilemiyor | Canlı yoklama |
| Rol tabanlı yetki | **F-01 bulundu ve düzeltildi**; O-01 açık | Kod + testler |
| Nesne düzeyi erişim (talep, dosya, başvuru, varlık) | F-03 düzeltildi; başka IDOR görülmedi | Kod |
| Dosya yükleme/indirme, yol gezintisi | İmza kontrolü, kök dışına çıkış engelli | Kod + yoklama |
| XSS | `dangerouslySetInnerHTML` yok, sıkı CSP, jeton yalnızca bellekte | Kod + başlık kontrolü |
| CSRF | Yenileme çerezi `SameSite=Strict`; API `Authorization` başlığı ister | Kod |
| SQL enjeksiyonu | EF Core parametreli sorgular; ham SQL'e kullanıcı girdisi verilmiyor | Kod |
| CORS, iletilen başlıklar | Yabancı kaynağa izin yok; `X-Forwarded-*` yalnızca özel ağdan | Kod + yoklama |
| Güvenlik başlıkları, önbellek | CSP, XFO, nosniff, `no-store`; HSTS canlı katmanda (Caddy) | Yoklama |
| Hata sızıntısı | 5xx'te genel mesaj | Kod + bozuk girdi yoklaması |
| Kişisel veri şifreleme, anahtar döndürme | Belgeli ve testli | Kod + testler |
| Gizli bilgiler, bağımlılıklar | gitleaks, CodeQL, Trivy, `npm audit`, NuGet taraması | CI + yerel |
| Yedekleme / geri yükleme | Belgeli; bu denetimde **geri yükleme denenmedi** | — |

## Canlıya almadan önce

1. Veritabanı ve anahtarların yedeğini alıp geri yüklemeyi deneyin.
2. Demo hesaplarını ve seed verisini kapatın; SMTP ve HTTPS'i yapılandırın.
3. F-02 sonrası: daha önce "atlanmış" (20+ denemeli, yayınlanmamış) olaylar ilk açılışta yeniden gönderilir.
   İstenmiyorsa dağıtımdan önce `outbox` tablosundaki bu satırları inceleyin.
