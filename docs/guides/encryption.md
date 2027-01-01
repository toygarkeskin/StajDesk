# Alan şifreleme (kişisel veriler)

Kişisel veriler (KVKK) veritabanında **uygulama katmanında AES-256-GCM** ile şifreli saklanır. Bu, veritabanı yöneticisinin, yedeğin ya da SQL erişiminin düz veriyi görmesini engeller. Uygulama sunucusunun kendisi ele geçirilirse anahtar da ele geçmiş olur; bu yüzden anahtar kodda değil ortam gizli değerlerindedir.

## Şifrelenen alanlar

| Alan | Sütun | Not |
|---|---|---|
| Telefon | `users."Phone"` | uzunluk sınırı (30) doğrulayıcıda |
| Hakkımda | `users."Bio"` | uzunluk sınırı (500) doğrulayıcıda |
| Doğum tarihi | `users."BirthDate"` | `date` → `text` (`enc:v1:…`) |
| Doğrulama uygulaması anahtarı | `totp_credentials."Secret"` | `text` |

Şifrelenmeyenler bilerek dışarıda bırakıldı: e-posta ve personel numarası (giriş, arama ve benzersizlik için kullanılır), ad, departman, unvan. Şifreli alanlarda SQL ile arama/sıralama yapılamaz; şu an bunlarda arama yoktur. Arama gerekirse `FieldCrypto.BlindIndex` (HMAC-SHA256, ayrı anahtar) ayrı sütunda saklanmalıdır. **Şu an hiçbir alan blind index kullanmıyor**; yalnızca hazır ve testli.

## Nasıl çalışır

- Depolama biçimi: `enc:v{sürüm}:{base64url(nonce‖şifreli‖etiket)}`. Her değer için rastgele 12 baytlık nonce.
- Her alanın veri anahtarı, ana anahtardan HKDF-SHA256 ile `"field/Varlık.Alan"` bağlamıyla türetilir. Bağlam ve sürüm AAD olarak bağlanır; bir alanın şifreli değeri başka alanda çözülemez, kurcalanan değer reddedilir.
- Ana anahtarlar `Encryption__Keys__{sürüm}` ortam değişkenlerinden gelir; API ve Worker aynı anahtarlara sahip olmalıdır. Anahtar yoksa uygulama **açılmaz**.
- EF Core dönüştürücüleri `AppDbContext` içindedir. Şifrelemeden önce yazılmış düz değerler okunabilir (kademeli geçiş); açılışta `FieldEncryptionMigrator` onları yeniden şifreler.
- Denetim günlüğü bu alanların değerini yazmaz, yalnızca `(encrypted)` yazar. Şifrelenmeyen ama kişisel bilgi taşıyabilen alanlarda (hesap talebindeki telefon, not ve ret nedeni; mağaza telefonu; başvuru içeriği ve özeti; hesap kapatma nedeni) değer yerine `(masked)` yazar (`AuditInterceptor.Masked`). Bu maskeleme eklenmeden önce yazılmış kayıtlar değişmez.
- Bu bir "envelope" (sarmalanmış veri anahtarı) yapısı **değildir**: veri anahtarları HKDF ile türetilir, ayrıca saklanmaz. Donanım/bulut KMS gerekirse ana anahtarın KMS'ten gelmesi yeterlidir (`FieldCrypto`'ya dokunmadan).

## Anahtar üretimi ve yedeği

```powershell
node scripts/setup-secrets.mjs
```

`.env` içine `ENCRYPTION_KEY_1` (32 bayt, base64) yazar; yerel çalıştırma için `appsettings.Local.json` dosyalarına da ekler. **Anahtar kaybolursa şifreli veri geri getirilemez.** Anahtarı veritabanı yedeğinden **ayrı** ve güvenli bir yerde (parola yöneticisi / kasa) saklayın. Aynı yere koymak şifrelemenin amacını ortadan kaldırır. API açılışta mevcut şifreli veriden örnek çözer; anahtar uyuşmazsa hiçbir şey yazmadan durur.

Canlıda (`docker-compose.prod.yml`) değeri gizli değer yöneticisinden verin; depoya girmemelidir.

## Anahtar döndürme (rotation)

1. Yeni anahtar üretin: `node -e "console.log(require('crypto').randomBytes(32).toString('base64'))"`.
2. Yeni anahtarı `ENCRYPTION_KEY_2` olarak ekleyin, `ENCRYPTION_CURRENT_VERSION=2` yapın. **`ENCRYPTION_KEY_1`'i silmeyin.**
3. API/Worker'ı yeniden başlatın. Açılışta `FieldEncryptionMigrator` tüm kayıtları v2 ile yeniden şifreler (`enc:v2:`).
4. `select count(*) from users where "Phone" like 'enc:v1:%' or "Bio" like 'enc:v1:%' or "BirthDate" like 'enc:v1:%';` ve `select count(*) from totp_credentials where "Secret" like 'enc:v1:%';` sonuçları 0 olduktan **sonra** eski anahtarı kaldırabilirsiniz. Bundan önce kaldırırsanız eski kayıtlar açık bir hatayla çözülemez.

## Geri alma (rollback)

Migration `EncryptPersonalData` şifreli veri varken geri alınmayı **reddeder** (veriyi bozmamak için). Geri almadan önce:

1. Uygulamayı durdurun ve veritabanı yedeği alın (`pg_dump`).
2. Alanları düz metne çevirin: geçici olarak `FieldEncryptionMigrator`'ın tersini çalıştıran bir betik/komut gerekir (şu an hazır değildir). Yedekten dönmek daha güvenlidir.
3. Ardından `dotnet ef database update <önceki migration>`.

Pratikte geri alma yolu **yedekten dönmektir**: migration'dan önce `pg_dump` alın.

## Sınırlar (dürüst notlar)

- Şifreli alanlar satır kimliğine bağlanmaz (AAD'de satır yok): bir satırın şifreli değerini aynı alanda başka satıra kopyalayabilen biri bunu tespit ettirmeden yapabilir. Bu, veritabanı yazma erişimi gerektirir.
- Arama ve sıralama yapılamaz; raporlar veritabanında bu alanlara göre filtreleyemez.
- Dosyalar (yüklenen belgeler) ve diğer tablolardaki telefon alanları (mağaza, hesap talebi) bu turda şifrelenmedi.
- Yeni bir alan şifrelenecekse: `AppDbContext`'e dönüştürücü ekleyin, `FieldEncryptionMigrator`'a alanı ekleyin, denetim günlüğü listesine (`AuditInterceptor.Encrypted`) ekleyin ve migration'da yedek + tür değişikliğini düşünün.
