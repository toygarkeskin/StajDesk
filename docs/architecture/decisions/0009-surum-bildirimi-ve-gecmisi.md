# 0009. Sürüm numarası, güncelleme bildirimi ve Sürüm Geçmişi

- **Durum:** Kabul
- **Tarih:** 2026-12-06

## Bağlam

Kullanıcılar sekmeyi günlerce açık tutabiliyor; yeni bir arayüz sürümü yayımlandığında eski sürüm çalışmaya
devam ediyor ve ne zaman güncelleneceği belli olmuyordu. Kullanıcıya görünen bir sürüm numarası ve neyin
değiştiğini gösteren bir kayıt yoktu. Uygulamada PWA ya da service worker yok.

## Karar

**Tek kaynak ve numaralandırma**
- Sürüm **`frontend/package.json` → `version`** alanındadır ve SemVer'dir (`MAJOR.MINOR.PATCH`): geriye uyumlu hata
  düzeltmesi PATCH, uyumlu yeni işlev MINOR, kırıcı değişiklik MAJOR. İlk sürüm `1.0.0` (15.11.2026), bu karar `1.1.0` ile gelir.
- Vite derlemede sürümü uygulamaya gömer (`__APP_VERSION__`) ve `dist/version.json` üretir. Altlık, kullanıcı menüsü
  ve Sürüm Geçmişi aynı değeri gösterir.
- Her yayın için **kullanıcı diliyle yazılmış not** [`releases.json`](../../../frontend/src/releases/releases.json)
  dosyasına, geliştirici notu [CHANGELOG.md](../../../CHANGELOG.md) dosyasına yazılır. Üçü arasındaki tutarlılık
  (sürüm = en yeni kayıt = CHANGELOG başlığı, benzersiz ve azalan sürümler) Vitest ile, sürüm etiketi ile `package.json`
  uyumu `release.yml` içindeki `verify-version` işiyle denetlenir. Her deploy sürüm sayılmaz; yalnızca yayımlanan sürüm numaralanır.
- Bu sürüm **yalnızca istemci arayüzünün** sürümüdür; API sürümü, veritabanı şeması/migration'ı ya da şifreleme
  anahtarı sürümüyle (`KeyVersion`) ilgisi yoktur ve bunlarla karıştırılmaz.

**Bildirim**
- İstemci `/version.json` dosyasını (nginx `no-store`) açılışta, sekmeye dönüşte (en az 5 dk arayla) ve 30 dk'da bir ister.
  Yayımlanan sürüm çalışandan **kesin yeniyse** ekranın en üstünde tam genişlikte ince bir şerit çıkar:
  "Sistem güncellendi! Güncellemek ister misiniz?" · **Evet** / **Hayır**. Ağ hatası ve bozuk yanıt sessizce yok sayılır.
- **Evet:** kaydedilmemiş form/mesaj varsa (`useUnsavedChanges` kaydı) önce onay istenir; sonra sayfa yenilenir ve yeni
  sürümün yüklendiği doğrulanır. Önbellek eski kalırsa 2. denemede adrese `?_v=<sürüm>` eklenir; iki denemeden sonra
  hata bildirilir ve vazgeçilir (sonsuz yenileme döngüsü yok). Tarayıcı önbelleği toptan silinmez; `index.html` zaten
  `no-cache`, `assets/` içerik özetli dosya adlarıyla sunulur.
- **Hayır:** o sürüm `localStorage`'a yazılır (diğer sekmeler `storage` olayıyla kapanır); aynı sürüm için bir daha
  çıkmaz, daha yeni bir sürümde yeniden çıkar. Oturum, veri ve ekran etkilenmez, arka planda güncelleme başlamaz.
- "Evet" yalnızca istemci dosyalarını yeniden yükler; veritabanı migration'ı, backend dağıtımı ya da altyapı işlemi
  tarayıcıdan **tetiklenmez**. Sunucu tarafı dağıtım ayrı ve kontrollü sürümleme sürecidir.

## Sonuçlar

- Kullanıcı eski sürümde kalsa bile en geç 30 dk içinde (ya da sekmeye dönünce) haberdar olur; kararı kendisi verir.
- Sürüm notu iki yerde tutulur (kullanıcı dili + geliştirici notu); sapma testle ve yayın iş akışıyla engellenir.
- Aynı numarayla farklı içerik yayımlanırsa bildirim çıkmaz: bu yüzden her yayında numara artırılır.
- Eski bir sürüme geri dönmek (rollback) kullanıcıda bildirim üretmez (yayımlanan çalışandan eski); geri dönüş
  için düzeltmeyi yeni bir PATCH sürümüyle yayımlamak gerekir.

## Değerlendirilen seçenekler

| Seçenek | Neden seçilmedi |
|---|---|
| PWA / service worker | Yalnızca bu özellik için ağır bir mimari; çevrimdışı ihtiyaç yok, önbellek hatası riski |
| Sürümü CHANGELOG'dan üretmek | Başlıklar insan diliyle yazılmış, kategoriler farklı; kırılgan ayrıştırma |
| WebSocket/SignalR ile anında itme | Sürüm yayını nadir; basit bir dosya sorgusu yeterli ve altyapıya bağımlı değil |
| Sürüm için API ucu | Statik arayüz sunucusu API'ye bağlı olmamalı; backend sürümüyle karışırdı |
