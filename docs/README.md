# StajDesk belgeleri

Ana sayfa için [README](../README.md). Bu klasör sistemin nasıl kurulduğunu, neden böyle kurulduğunu ve
nasıl işletileceğini anlatır.

## Başlangıç

Yeniyseniz sırayla: [mimari genel bakış](architecture/overview.md) → [demo rehberi](guides/demo.md) → [bilinen sorunlar](known-issues.md).

Belge ile kod çelişirse, **neyin var olduğu** konusunda kod geçerlidir.

## Geliştirme

| Belge | İçerik |
|---|---|
| [development/getting-started.md](development/getting-started.md) | Gerekenler, ilk kurulum, geliştirme döngüsü |
| [development/project-structure.md](development/project-structure.md) | Klasörlerin ne tuttuğu |
| [development/coding-standards.md](development/coding-standards.md) | CI'ın zorladığı ve gözle denetlenen kurallar |
| [development/testing.md](development/testing.md) | Birim, mimari ve uçtan uca testler; ekran görüntüleri |
| [development/releases.md](development/releases.md) | Sürüm yayınlama |

## Özellikler

| Belge | İçerik |
|---|---|
| [features/helpdesk.md](features/helpdesk.md) | Destek talepleri, SLA, yönlendirme, bilgi bankası |
| [features/workflows.md](features/workflows.md) | Form tasarımcısı, onay zinciri, izin, ciro, vardiya |
| [features/inventory.md](features/inventory.md) | Donanım, lisans, zimmet, garanti |
| [features/communication.md](features/communication.md) | Duyuru, etkinlik, mesajlaşma, bildirim |
| [glossary.md](glossary.md) | Sözlük |

## Mimari

| Belge | İçerik |
|---|---|
| [architecture/overview.md](architecture/overview.md) | Bileşenler, katmanlar, istek akışı, olay akışı, Redis kullanımı, iş akışı motoru |
| [architecture/data-model.md](architecture/data-model.md) | ER diyagramları: organizasyon, talepler, iş akışı, iletişim |
| [architecture/decisions/](architecture/decisions/README.md) | Mimari karar kayıtları (ADR): neyi neden seçtik, neyi göze aldık |
| [roadmap.md](roadmap.md) | Sıradaki işler ve tamamlanma ölçütleri |
| [guides/troubleshooting.md](guides/troubleshooting.md) | Sorun giderme |

## Durum

| Belge | İçerik |
|---|---|
| [known-issues.md](known-issues.md) | Bilinen sorunlar, öncelikleri ve düzeltilenler |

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
| [guides/backup.md](guides/backup.md) | Veritabanı ve dosya yedeği, geri yükleme |
| [guides/phone.md](guides/phone.md) | Portalı telefondan açmak: ağ, güvenlik duvarı, giriş kodu |
| [guides/deployment.md](guides/deployment.md) | Canlıya alma: HTTPS, alan adı, kapalı yönetim portları |

## Güvenlik

[SECURITY.md](../SECURITY.md): açık bildirme yolu ve uygulanan kontrollerin tam listesi.

| Belge | Kimin için |
|---|---|
| [security/review.md](security/review.md) | Güvenlik incelemesinin kapsamı ve sonucu |
| [security/threat-model.md](security/threat-model.md) | Neye karşı nasıl korunduğumuz ve **korunmadığımız** yerler; öncelikli boşluk listesi |
| [security/incident-response.md](security/incident-response.md) | Olay anında sırayla yapılacaklar: hesap ele geçirilmesi, sızan gizli değer, veri ihlali |
| [security/kvkk-teknik-onlemler.md](security/kvkk-teknik-onlemler.md) | KVKK veri envanteri, teknik önlemler, ihlal bildirimi, kurumun yapması gerekenler |
