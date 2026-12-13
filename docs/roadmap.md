# Yol haritası

Tarih verilmez; sıra önceliktir. Ayrıntı ve kanıtlar: [bilinen sorunlar](known-issues.md).
Tamamlananlar için [CHANGELOG](../CHANGELOG.md).

## Tamamlananlar

| Sürüm | Ne geldi |
|---|---|
| ✅ 1.0 | Portalın ilk yayını |
| ✅ 1.1 – 1.2 | Yeni özellikler ve güvenlik sertleştirmesi |
| ✅ 1.2.x | Güvenlik ve yerleşim düzeltmeleri |

Ayrıntı: [CHANGELOG](../CHANGELOG.md).

## Canlıya almadan önce

| İş | Bitti sayılması için |
|---|---|
| Demo hesapları yerine ilk yönetici kurulumu | Boş canlı veritabanı demo kullanıcısı üretmeden açılır ve yönetici güvenli biçimde oluşturulur |
| Yedekten geri yükleme denemesi | Veritabanı ve anahtarlar temiz bir sunucuda geri yüklenip giriş yapılır |
| Lisans | Depoda `LICENSE` |

## Teknik borç

| İş | Bitti sayılması için |
|---|---|
| Outbox satır kilidi | İki API kopyasıyla her olay bir kez yayınlanır |
| Yükleme kotası ve sahipsiz dosya temizliği | Saklama süresi kararı ve testli temizlik işi |
| Eski outbox / bildirim kayıtları | Saklama süresi kararı ve testli temizlik işi |
| Ciro mükerrer kontrolünün veritabanında zorlanması | Aynı anda iki istek tek kayıt üretir |

## Ürün kararı bekleyenler

- Kullanıcı yönetimi yetkisi olan biri kendine yönetici olmayan rol verebilmeli mi?
- Cihazın güncel sahibi önceki sahipleri görmeli mi?
- [ADR 0010](architecture/decisions/0010-holding-ik-kapsami.md) kapsamında kalan şartname maddeleri.
