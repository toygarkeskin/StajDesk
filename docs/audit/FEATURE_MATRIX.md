# Özellik matrisi

Durum: **Tam** (arayüz, API, veri, yetki ve test var) · **Kısmi** · **Karar gerekli**. "Test" sütunu otomatik testi gösterir;
"e2e" tarayıcıdan uçtan uca demektir.

| Özellik | Yetki | Test | Belge | Durum |
|---|---|---|---|---|
| Giriş: parola + e-posta kodu, passkey, zorunlu parola | Herkes | birim + e2e | README, ADR 0004 | Tam |
| Kullanıcı, rol, departman, hesap talebi, devir | `users.manage`, `roles.manage`, `org.manage`, `accounts.*` | birim + e2e | API | Tam (O-01 karar gerekli) |
| IT destek talepleri, SLA, yönlendirme kuralları, ekler | görünürlük filtresi, `tickets.*` | birim + e2e | mimari | Tam |
| Bilgi bankası | `kb.manage` | birim | — | Tam |
| Envanter, zimmet, lisans | `inventory.*` | birim + gezinti | veri modeli | Tam |
| Form tasarımcısı ve onay motoru | `forms.manage`, adım onaylayıcısı | birim + e2e | ADR 0003 | Tam |
| İzin | yönetici + `leave.manage` | birim + e2e | ADR 0010 | Tam |
| Vardiya, ciro, avans/masraf limiti | özel işleyiciler | birim | ADR 0003 | Tam |
| Duyuru, etkinlik, anket, doküman, ilan, başarı | `content.manage`, `documents.manage` | birim + gezinti | — | Tam |
| Uçtan uca şifreli mesaj | katılımcılar | birim + e2e | e2ee rehberi | Tam (sınırları belgeli) |
| Görev, proje, mağaza, nöbet | ilgili yetkiler | gezinti | — | Kısmi (ayrı iş akışı testi yok) |
| Raporlar ve CSV | `reports.*` | birim | — | Tam (O-02 performans) |
| Bildirim (uygulama içi, e-posta, anlık) | kendi bildirimleri | birim + e2e | ADR 0002/0006 | Tam |
| Sistem sağlığı, önbellek, denetim kaydı | `system.manage`, `audit.view` | gezinti | — | Tam |

## "43 departman uygulaması" ne demek?

Katalogda 43 tanım vardır (`FormCatalog`). Bunların **38'i aynı genel form + onay motorunu** kullanır: alanları ve onay
adımları farklıdır, kendilerine özgü iş kuralı yoktur. **5'inde özel sunucu mantığı** vardır: izin, vardiya, mağaza
cirosu, avans, masraf. 38 uygulama ayrı ayrı test edilmemiştir; ortak motor test edilir.
