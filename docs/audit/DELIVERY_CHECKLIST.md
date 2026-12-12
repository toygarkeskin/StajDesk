# Teslim listesi

Sınıflar: **DOĞRULANDI** · **UYGULANDI, DOĞRULANMADI** · **ENGELLİ** · **UYGULANMADI** · **BİLİNÇLİ KAPSAM DIŞI**

| Madde | Durum |
|---|---|
| F-01 … F-05 düzeltmeleri ve testleri | DOĞRULANDI (birim) |
| Denetim belgeleri, `SUPPORT.md`, değişiklik günlüğü | DOĞRULANDI (bağlantı denetimi) |
| SHA sabitleme, bağımlılık incelemesi, belge işi, `concurrency` | UYGULANDI, DOĞRULANMADI (GitHub'da PR açılınca çalışır) |
| Masaüstü / tablet / mobil düzen | DOĞRULANDI (mevcut `layout` ve `crawl` e2e testleri; elle görsel inceleme yapılmadı) |
| `LICENSE` | ENGELLİ (lisans kararı deponun sahibinindir) |
| Üretim dağıtımı, gerçek SMTP/HTTPS, yedek geri yükleme | ENGELLİ (üretim altyapısı ve erişimi yok) |
| O-01 … O-06 ([bulgular](INITIAL_FINDINGS.md)) | UYGULANMADI (karar ya da ayrı çalışma gerekir) |
| Yeni özellik | BİLİNÇLİ KAPSAM DIŞI (gereksinim uydurulmadı) |
| Belgelerin İngilizceye çevrilmesi, arayüzün yeniden tasarımı | BİLİNÇLİ KAPSAM DIŞI |

## Üretim için gerekenler

`docs/guides/deployment.md` adımları; güçlü gizli değerler; veritabanı ve şifreleme anahtarı yedeği; ilk açılışta
`/health/live`, bir giriş ve bir bildirim denemesi; [güvenlik incelemesindeki](SECURITY_REVIEW.md) üç not.
