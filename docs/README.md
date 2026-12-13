# StajDesk belgeleri

Ana sayfa için [README](../README.md). Bu klasör sistemin nasıl kurulduğunu, neden böyle kurulduğunu ve
nasıl işletileceğini anlatır.

## Mimari

| Belge | İçerik |
|---|---|
| [architecture/overview.md](architecture/overview.md) | Bileşenler, katmanlar, istek akışı, olay akışı, Redis kullanımı, iş akışı motoru |
| [architecture/data-model.md](architecture/data-model.md) | ER diyagramları: organizasyon, talepler, iş akışı, iletişim |
| [architecture/decisions/](architecture/decisions/README.md) | Mimari karar kayıtları (ADR): neyi neden seçtik, neyi göze aldık |
| [roadmap.md](roadmap.md) | Sıradaki işler ve tamamlanma ölçütleri |
| [guides/troubleshooting.md](guides/troubleshooting.md) | Sorun giderme |

## Denetim

| Belge | İçerik |
|---|---|
| [audit/INITIAL_FINDINGS.md](audit/INITIAL_FINDINGS.md) | Bulgular, öncelikleri ve açık kalanlar |
| [audit/SECURITY_REVIEW.md](audit/SECURITY_REVIEW.md) | Güvenlik incelemesinin kapsamı ve sonucu |
| [audit/FEATURE_MATRIX.md](audit/FEATURE_MATRIX.md) | Özelliklerin gerçek durumu |
| [audit/TEST_RESULTS.md](audit/TEST_RESULTS.md) | Çalıştırılan komutlar ve sonuçları |
| [audit/DELIVERY_CHECKLIST.md](audit/DELIVERY_CHECKLIST.md) | Teslim durumu |
| [audit/REPOSITORY_INVENTORY.md](audit/REPOSITORY_INVENTORY.md) | Depo envanteri ve denetim derinliği |
| [audit/CHANGE_LOG.md](audit/CHANGE_LOG.md) | Denetimde yapılan değişiklikler |

## API

| Belge | İçerik |
|---|---|
| [api/README.md](api/README.md) | Yanıt zarfı, iki adımlı giriş, tüm uç noktalar ve gereken yetkiler |
| [api/StajDesk.postman_collection.json](api/StajDesk.postman_collection.json) | Postman koleksiyonu; giriş isteği jetonu kendisi kaydeder |

Canlı şema: çalışan sistemde `/swagger`.

## Rehberler

| Belge | Kimin için |
|---|---|
| [guides/demo.md](guides/demo.md) | Sistemi birine 10 dakikada göstermek isteyenler |
| [guides/configuration.md](guides/configuration.md) | Ayarlar, gizli değerler, SMTP, gerçek kurum verisini yükleme |
| [guides/testing.md](guides/testing.md) | Birim, mimari ve uçtan uca testler; README görüntülerini yenileme |
| [guides/releases.md](guides/releases.md) | Yeni sürüm yayınlama: numara, sürüm notu, CHANGELOG, "Sistem güncellendi" bildirimi |
| [guides/backup.md](guides/backup.md) | Veritabanı ve dosya yedeği, geri yükleme |
| [guides/phone.md](guides/phone.md) | Portalı telefondan açmak: ağ, güvenlik duvarı, giriş kodu |
| [guides/deployment.md](guides/deployment.md) | Canlıya alma: HTTPS, alan adı, kapalı yönetim portları |

## Güvenlik

[SECURITY.md](../SECURITY.md): açık bildirme yolu ve uygulanan kontrollerin tam listesi.

| Belge | Kimin için |
|---|---|
| [security/threat-model.md](security/threat-model.md) | Neye karşı nasıl korunduğumuz ve **korunmadığımız** yerler; öncelikli boşluk listesi |
| [security/incident-response.md](security/incident-response.md) | Olay anında sırayla yapılacaklar: hesap ele geçirilmesi, sızan gizli değer, veri ihlali |
| [security/kvkk-teknik-onlemler.md](security/kvkk-teknik-onlemler.md) | KVKK veri envanteri, teknik önlemler, ihlal bildirimi, kurumun yapması gerekenler |
