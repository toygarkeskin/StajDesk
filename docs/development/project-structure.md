# Proje yapısı

```text
StajDesk/
├─ backend/
│  ├─ src/StajDesk.Domain           varlıklar ve saf iş kuralları (hiçbir şeye bağlı değil)
│  ├─ src/StajDesk.Infrastructure   EF Core, migration, seed, kuyruk, önbellek, şifreleme
│  ├─ src/StajDesk.Api              Features/<Alan>: controller, servis, sözleşme, doğrulayıcı
│  ├─ src/StajDesk.Worker           kuyruktan bildirim ve e-posta
│  └─ tests/StajDesk.Tests          xUnit ve mimari testleri
├─ frontend/
│  ├─ src/components                ortak arayüz parçaları
│  ├─ src/pages/<alan>              sayfalar
│  ├─ src/lib                       API çağrıları ve yardımcılar
│  ├─ src/store                     oturum ve tema durumu
│  └─ e2e/                          Playwright testleri ve ekran görüntüsü betiği
├─ deploy/                          canlı ortam ters vekil ayarı
├─ docs/                            belgeler
└─ scripts/                         gizli değer üretimi, belge bağlantı denetimi
```

Bir alanın API tarafındaki her dosyası kendi `Features/<Alan>/` klasöründedir. Bağımlılık yönü içeri
doğrudur: `Domain` ← `Infrastructure` ← `Api` / `Worker`. Ayrıntı: [mimari genel bakış](../architecture/overview.md).
