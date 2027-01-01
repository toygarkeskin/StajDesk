# KVKK: teknik önlemler ve veri envanteri

6698 sayılı KVKK kapsamında StajDesk'in **teknik olarak** ne yaptığını ve ne yapmadığını kaydeder.

> **Bu belge hukuki görüş değildir.** Veri sorumlusu StajDesk'i işleten kurumdur; aydınlatma metni, hukuki
> sebep, VERBİS kaydı, saklama-imha politikası ve ihlal bildirimi kararı kurumun (hukuk / KVKK sorumlusu)
> yükümlülüğüdür ve bir yazılımla karşılanmaz. Burada geçen yasal süreleri uygulamadan önce hukuk
> danışmanınızla doğrulayın. Bu depo demo veriyle gelir ([SECURITY.md](../../SECURITY.md)); gerçek kurum
> verisi yüklendiğinde bu belge geçerli olur.

## 1. Kişisel veri envanteri (teknik görünüm)

| Kategori | Alanlar | Nerede | Koruma |
|---|---|---|---|
| Kimlik ve iletişim | ad, soyad, e-posta, sicil no, konum | `users` | Düz saklanır (giriş ve arama için); erişim izinle sınırlı |
| İletişim (şifreli) | telefon | `users."Phone"` | **AES-256-GCM** ([alan şifreleme](../guides/encryption.md)) |
| Özlük | doğum tarihi (**şifreli**), işe giriş tarihi, çalışma türü, departman, unvan, yönetici, devre dışı bırakma gerekçesi | `users` | Doğum tarihi AES-256-GCM; diğerleri düz. Çalışan rehberi yalnızca iş iletişimini döner, doğum günü yalnızca gün/ay |
| Profil | "hakkımda" (**şifreli**), fotoğraf | `users."Bio"`, `files` / `uploads` birimi | Metin AES-256-GCM; fotoğraf dosyası şifresiz |
| Kimlik doğrulama | parola özeti, passkey açık anahtarı, yenileme jetonu özeti, giriş kodu özeti, doğrulama uygulaması anahtarı (şifreli) ve yedek kod özetleri, son giriş, başarısız giriş sayısı | `users`, `passkey_credentials`, `refresh_tokens`, `login_challenges` | PBKDF2 (tuzlu), jetonlar yalnızca SHA-256 özeti; parolanın kendisi saklanmaz |
| Çalışma kayıtları | talepler (yorum, ek, geçmiş), izin / avans / masraf / vardiya / ciro başvuruları, görevler, zimmet, anket yanıtları | PostgreSQL, `uploads` | Veri düzeyinde görünürlük filtresi; **diskte şifresiz** |
| Mesajlar | birebir mesaj içeriği | `e2ee_envelopes` | **Uçtan uca şifreli**; sunucu okuyamaz. Üstveri (kim, kime, ne zaman, okundu) açık ([e2ee.md](../guides/e2ee.md)) |
| Eski mesajlar | şifrelemeden önceki düz metin mesajlar | `messages` | **Sunucuda düz metin**, salt okunur |
| Denetim | kullanıcı, IP, işlem, değişiklik | `audit_logs` | Şifreli alanlar `(encrypted)` yazılır; tablo değiştirilemez değildir |
| Teknik günlük | kullanıcı GUID'i, IP (hata ve güvenlik uyarılarında) | Seq | Parola, jeton, e-posta yazılmaz |
| Anonim anket | yanıt | `survey_responses` | Kullanıcı kimliği saklanmaz; tekrar oyu engellemek için gizli anahtarlı özet (HMAC) tutulur |

**Şifrelenmeyen telefon alanları:** mağaza kaydı ve hesap talebindeki telefon alanları şifrelenmedi
([encryption.md](../guides/encryption.md#sınırlar-dürüst-notlar)). Mağaza telefonu çoğunlukla kurumsal numaradır, ama
kişisel numara girilirse korumasızdır.

### Özel nitelikli veri

Sistem özel nitelikli veri (sağlık, biyometrik vb.) toplamak için **tasarlanmamıştır**, ama bunu **teknik olarak
engellemez**: talep açıklaması, yorum, başvuru notu ve "hakkımda" serbest metindir; yüklenen dosyalar (ör. rapor)
içerik olarak denetlenmez ve virüs taramasından geçmez. Kurum, kullanıcılara hangi verinin girilmeyeceğini
**politikayla** söylemelidir. Passkey biyometriği cihazdan çıkmaz; sunucuda yalnızca açık anahtar durur.

## 2. KVKK m.12: teknik önlemlerin eşlemesi

| Önlem | Uygulama | Kanıt |
|---|---|---|
| Erişim kontrolü | İzin tabanlı yetkilendirme, veri düzeyinde görünürlük, rol atama kısıtı | `[HasPermission]`, [SECURITY.md](../../SECURITY.md) "Yetkilendirme" |
| Kimlik doğrulama | Güçlü parola politikası, e-posta ile ikinci adım, passkey, kaba kuvvet sınırı | `PasswordPolicy`, `LoginRateLimiter` |
| Şifreleme (saklama) | Seçili alanlar AES-256-GCM, anahtar döndürme | [encryption.md](../guides/encryption.md) |
| Şifreleme (aktarım) | Canlıda TLS 1.2/1.3 + HSTS; geliştirmede şifresiz | [deployment.md](../guides/deployment.md) |
| Günlük ve izleme | Denetim kaydı (kim, ne, IP), Seq günlükleri | `AuditInterceptor`, `/admin/audit` |
| Yedekleme | `pg_dump` + dosya arşivi; şifreleme anahtarı ayrı saklanır | [backup.md](../guides/backup.md) |
| Yazılım güvenliği | CodeQL, gizli bilgi taraması, bağımlılık ve imaj taraması, SBOM | `.github/workflows/` |
| Ağ güvenliği | Yönetim portları dışarı kapalı, ağ ayrımı, konteyner sertleştirme | `docker-compose*.yml` |
| Hesap yaşam döngüsü | Canlıda dışarıdan kayıt kapalı (geliştirmede açık: yalnız izinli alan adı ve Çalışan rolü); onaylı hesap açma; devre dışı bırakmada oturumlar iptal | [SECURITY.md](../../SECURITY.md) |
| Olay yönetimi | Yazılı müdahale rehberi | [incident-response.md](incident-response.md) |

Bütünsel boşluklar için [tehdit modeli](threat-model.md): diskteki verinin büyük kısmı şifresiz, gizli değer
yöneticisi yok, denetim kaydı değiştirilebilir.

## 3. İlgili kişi hakları (m.11): sistemin karşılığı

| Hak | Sistemde | Durum |
|---|---|---|
| Hangi verilerinin işlendiğini öğrenme / kopya alma | Kullanıcı kendi profilini görür (`GET /api/auth/me`). **Toplu "verilerimi indir" özelliği yoktur.** | Elle (BT, veritabanı sorgusu) |
| Düzeltme | Kullanıcı yalnızca **telefon, konum ve "hakkımda"** alanını kendisi düzenler (`PUT /api/auth/profile`); ad, e-posta, doğum tarihi ve diğer alanlar için yönetici (`users.manage`) gerekir | Kısmen var |
| Silme / yok etme | **Kullanıcı silme ya da anonimleştirme ucu yoktur.** Hesap *devre dışı bırakılır* (silinmez); kişisel veri, talepler ve denetim kayıtları kalır | Elle (veritabanı), **riskli** |
| İşlemeye itiraz, bilgilendirme | Süreç konusu, yazılımda karşılığı yok | Kurum süreci |

Başvuru **30 gün** içinde yanıtlanmalıdır (m.13); bu süre ve elle yapılacak işler için BT'de kim sorumluysa adı
bu belgeye yazılmalıdır. Silme taleplerinde bilinmesi gerekenler:
- Denetim kayıtları ve talepler başka kullanıcılarla ilişkilidir; satır silmek bütünlüğü bozabilir.
- **Yedekler** silinen veriyi içermeye devam eder; yedek saklama süresi bunu belirler.
- Yazılımda anonimleştirme özelliği eklenmedikçe güvenli yol, hesabı devre dışı bırakıp ad, e-posta ve şifreli alanları
  kontrollü bir betikle temizlemektir (şu an hazır değil).

## 4. Saklama ve imha

Oturum jetonları, giriş kodları, aktarılmış olaylar, bildirimler ve denetim kayıtları için süreli temizlik vardır ama
**varsayılan olarak kapalıdır** ([saklama süreleri](../guides/configuration.md#saklama-süreleri)). Açılmadıkça bu tablolar
süresiz büyür. Devre dışı hesaplar, talepler, başvurular, mesajlar ve yüklenen dosyalar için **otomatik silme yoktur**.
Seq günlükleri kendi saklama ayarına bağlıdır.

KVKK'nın silme, yok etme ve anonim hale getirme yönetmeliği, kurumdan yazılı bir **saklama ve imha politikası** ve periyodik imha ister.
Kurumun yapması gerekenler: süreleri belirleyip temizliği açmak ve yedeklerin saklama süresini bununla uyumlu tutmak
(silinen kayıt, eski yedeklerde durmaya devam eder).

## 5. Aktarım ve üçüncü taraflar

| Taraf | Ne gider | Not |
|---|---|---|
| SMTP sağlayıcısı | Alıcı e-postası, bildirim metni, giriş kodu | **Veri işleyendir.** Yurt dışındaysa yurt dışına aktarım sayılır, kurum değerlendirmelidir |
| Barındırma sağlayıcısı | Tüm veri (sunucu diski, yedekler) | Disk şifrelemesi kurum sorumluluğunda |
| Dış veri kaynakları (TCMB, Truncgil, gold-api, Open-Meteo) | Kullanıcı verisi **gönderilmez**; yalnızca sunucudan genel veri istenir | Sunucunun IP adresi görünür |
| Tarayıcıdaki üçüncü taraf | Yok: yazı tipleri dahil her şey uygulamayla sunulur, üçüncü taraf betik/izleyici yok | CSP ile zorlanır |

## 6. Veri ihlali bildirimi

Kişisel verilerin yetkisiz kişilerce ele geçirilmesi şüphesinde (bkz. [olay müdahale](incident-response.md)):

1. **Öğrenme anını kaydedin.** Süre bu andan işler.
2. **Kurul'a:** en kısa sürede ve **en geç 72 saat içinde** (Kurul'un ihlal bildirim usulü kararına göre);
   72 saate sığmıyorsa gecikme gerekçesiyle birlikte aşamalı bildirim yapılır.
3. **İlgili kişilere:** en kısa sürede, açık ve sade bir dille.
4. **İhlal kaydı tutun:** olay, etkisi, alınan önlemler (bildirim gerekmese de).
5. Bildirimde genellikle istenenler: ihlalin ne zaman ve nasıl olduğu, etkilenen kişi ve kayıt sayısı, veri kategorileri,
   olası sonuçlar, alınan ve alınacak önlemler, iletişim kişisi.

Etkinin kapsamını belirlemek için 1. bölümdeki envanteri kullanın. Özellikle: veritabanı ya da yedek sızdıysa
**şifreli alanlar yalnızca anahtar sızmadıysa korunur**; `.env` de gittiyse tüm envanteri etkilenmiş sayın.

## 7. Kurumun yapması gerekenler (yazılım karşılamaz)

- [ ] Çalışanlara **aydınlatma metni** ve (gerekiyorsa) açık rıza
- [ ] İşleme **hukuki sebebi** ve veri işleme envanteri (1. bölüm teknik kısmını besler)
- [ ] **VERBİS** kaydı yükümlülüğünün değerlendirilmesi (kurumun durumuna göre)
- [ ] **Saklama ve imha politikası** ve periyodik imha (4. bölüm)
- [ ] Veri işleyenlerle (SMTP, barındırma) sözleşme ve yurt dışı aktarım değerlendirmesi
- [ ] İlgili kişi başvuru süreci: kim alır, kim yanıtlar, 30 gün (3. bölüm)
- [ ] İhlal bildirim sorumlusu ve yetkisi (olay müdahale rehberindeki rol tablosu)
- [ ] Kullanıcılara özel nitelikli veri girmeme politikası (1. bölüm)

## 8. Teknik boşluklar (önerilen işler)

| Sıra | Boşluk | Öneri |
|---|---|---|
| 1 | Silme/anonimleştirme ve veri dışa aktarma yok | Yönetici için "kullanıcıyı anonimleştir" ve "verilerini dışa aktar" işlemleri; testli |
| 2 | Otomatik saklama/imha yalnızca teknik kayıtlarda var | Hesap, talep, başvuru ve dosyalar için süre kararı ve temizlik |
| 3 | Diskteki verinin çoğu şifresiz | Sunucuda disk şifrelemesi; kalan telefon alanlarını şifreleme |
| 4 | Şifreleme anahtarı ortam değişkeninde | Kasa/KMS; anahtar yedekten ayrı |
