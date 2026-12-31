# Yeni sürüm yayınlama

Arayüzün sürümü, kullanıcıya görünen sürüm numarası ve "Sistem güncellendi!" bildirimi bu rehberdeki adımlarla
yönetilir. Gerekçe: [ADR 0009](../architecture/decisions/0009-surum-bildirimi-ve-gecmisi.md).

> **Kural:** Kullanıcıya görünen her güncelleme sürüm numarasını artırır; bildirim yalnızca sürüm değişince çıkar.
> Arayüz dosyaları son sürüm etiketinden beri değişip `package.json` sürümü aynı kaldıysa, `main`'e her push'ta
> CI "Sürüm hatırlatması" uyarısı verir (engellemez).

## Ne zaman, hangi numara?

[Semantic Versioning](https://semver.org/lang/tr/): `MAJOR.MINOR.PATCH`

| Değişiklik | Örnek |
|---|---|
| Geriye uyumlu hata düzeltmesi | `1.1.0` → `1.1.1` |
| Uyumlu yeni işlev veya iyileştirme | `1.1.1` → `1.2.0` |
| Kırıcı değişiklik (veri, davranış, arayüz) | `1.2.0` → `2.0.0` |

Her deploy bir sürüm değildir; kullanıcıya sunulan, notu yazılan yayın numaralanır. Aynı numara iki farklı içerik
için **asla** yeniden kullanılmaz (kullanıcıda bildirim çıkmaz).

## Adımlar

1. **Sürümü artırın** (tek kaynak):

   ```bash
   cd frontend && npm version 1.2.0 --no-git-tag-version
   ```

2. **Kullanıcı notunu ekleyin:** [`frontend/src/releases/releases.json`](../../frontend/src/releases/releases.json)
   dosyasında `releases` listesinin **en üstüne** yeni kayıt (sürüm, tarih `YYYY-AA-GG`, `features`,
   `improvements`, `fixes`). Yalnızca gerçekten yayımlanan ve kullanıcıya görünen değişiklikleri, kullanıcının
   diliyle yazın; boş kategori için boş liste bırakın. Planlanan ya da yarım özellik yazılmaz.
3. **Geliştirici notu:** [CHANGELOG.md](../../CHANGELOG.md) içinde `## [Yayınlanmadı]` başlığının altındaki
   maddeleri yeni `## [1.2.0] - YYYY-AA-GG` başlığına taşıyın ve sondaki karşılaştırma bağlantılarını güncelleyin.
4. **Doğrulayın:**

   ```bash
   cd frontend && npm test && npm run lint && npm run build
   ```

   `releases.test.ts`, sürüm / sürüm geçmişi / CHANGELOG tutarlılığını denetler; biri eksikse kırılır.
5. **Yayınlayın:** commit'i gönderin, `v1.2.0` etiketiyle GitHub'da sürüm (release) oluşturun. `release.yml`
   önce etiketin `package.json` sürümü ve CHANGELOG ile aynı olduğunu denetler, sonra imajları `ghcr.io`'ya gönderir.
6. **Dağıtın:** canlı sunucuda yeni sürümü iki compose dosyasıyla derleyip başlatın
   ([neden](../guides/deployment.md#sonraki-başlatmalar)):

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
   ```

## Kullanıcı tarafında ne olur?

- Yeni `dist/version.json` yayına girince, açık sekmeler en geç 30 dk içinde (ya da sekmeye dönünce) şeridi gösterir.
- **Evet:** kaydedilmemiş veri varsa önce onay istenir; sonra sayfa yenilenir ve yeni sürüm doğrulanır.
- **Hayır:** o sürüm için bir daha sorulmaz; daha yeni bir sürüm yayımlanınca yeniden sorulur.
- Sürüm notları herkese açık **Sürüm Geçmişi** sayfasında (`/releases`; altlıktaki sürüm numarası ve kullanıcı menüsü) görünür.

## Geri alma

Eski bir arayüzü yeniden yayımlamak kullanıcıda bildirim üretmez (yayımlanan sürüm çalışandan eski olur).
Bir sürümde sorun çıkarsa düzeltmeyi **yeni bir PATCH sürümü** olarak yayımlayın.

## Sorun giderme

| Belirti | Neden / çözüm |
|---|---|
| Bildirim hiç çıkmıyor | `/version.json` yayındaki sürümü gösteriyor mu? (`curl -s https://<alan-adı>/version.json`) Sürüm, kullanıcıdakinden **büyük** olmalı |
| "Güncelleme yüklenemedi" | Aradaki bir önbellek (CDN/vekil) eski `index.html`'i sunuyor; `index.html` ve `version.json` için önbelleği kapatın, kullanıcıya Ctrl+F5 söyleyin |
| `releases.test.ts` kırıldı | Sürüm artırıldı ama not ya da CHANGELOG başlığı eklenmedi (ya da tersi) |
