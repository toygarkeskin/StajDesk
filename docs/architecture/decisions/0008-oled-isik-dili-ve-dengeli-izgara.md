# 0008. OLED esintili koyu tema, seçici ışık dili ve dengeli kart ızgarası

- **Durum:** Kabul
- **Tarih:** 2026-12-06
- **Güncelleme (2026-12-16):** Renk bölümü artık geçerli değil. Arayüz yenilemesiyle marka rengi mor-maviye
  (`brand-600` `#5b5ce2`) döndü. Güncel değerler
  [`index.css`](../../../frontend/src/index.css) dosyasındadır; aşağıdaki metin o günkü kararı anlatır.

## Bağlam

Geniş ekranlarda içerik, 1500 px'lik sabit bir sütuna sıkışıyor ve iki yanında büyük boşluk kalıyordu
(1920 px'te her yanda ~82 px, 2560 px'te ~400 px). Ana sayfa iki bağımsız kart yığınından oluştuğu için kısa
yığının altı boş kalıyordu. Koyu tema yeterince derin değildi, vurgu ışığı yoktu; sol menüde klavye ve ekran
okuyucu desteği eksikti.

## Karar

**Yerleşim**
- `PortalLayout` içeriği menü ve üst çubuktan kalan genişlikte kullanır (üst sınır yalnızca 2400 px). Okuma
  sayfaları (duyuru, makale, form) kendi `max-w` sınırını sayfa içinde taşımaya devam eder.
- Ana sayfa kartları tek bir `BalancedGrid` içindedir: sütun sayısı kapsayıcı genişliğinden hesaplanır,
  geniş kartlar iki sütun kaplar, satırdaki kartlar eşit yükseklikte olur ve **son satırdaki boş sütunlar soldaki
  karta eklenir**. Son adım CSS ile yapılamadığı için tarayıcının yoğun yerleşimini benzeten saf bir işlevle
  hesaplanır ([`gridFill.ts`](../../../frontend/src/lib/gridFill.ts), birim testli).

**Renk ve ışık** (merkezî `@theme` belirteçleri; açık tema `ink-50…800` ile aynen sürer)

| Katman | Belirteç | Değer |
|---|---|---|
| Ana zemin | `ink-950` | `#07090d` |
| Kenar çubuğu | `ink-925` | `#0c1017` |
| Kart | `ink-900` | `#111722` |
| Yükseltilmiş (açılır panel, pencere) | `ink-850` | `#171e2a` |
| Kenarlık / ikincil metin | `line` / `mute` | `#252f3d` / `#9aa6b5` |

- **Marka rengi kırmızıda kalır** (`brand-600` `#d9143f`). İsteğin "pembe/mor" varsayımı depodaki gerçek markayla
  örtüşmüyordu; ek ışık renkleri (elektrik mavisi `#668bff`, turkuaz `#43dccb`, mor `#9b78ff`) yalnızca ince çizgi
  ve parıltıda kullanılır.
- Gradient (kırmızı → mavi → turkuaz) yalnızca üç yerde: üst çubuk altındaki 1 px ayırıcı (`.hairline`), aktif menü
  öğesi ve ana sayfa karşılama kartı (`gradient-border`, maske ile çizilir, tıklamayı engellemez).
  Parıltı (`glow`) yalnızca hover/klavye odağında ve düşük opaklıkta; sürekli animasyon yok.
- Kontrast ölçüldü: gövde metni ≥ 8,3, ikincil metin ≥ 6,7, bağlantı rengi ≥ 5,7 (hepsi AA). `ink-500` koyu
  yüzeylerde 3,4–4,0 çıktığı için iki kullanım yerinden (menü grup başlığı, input placeholder'ı) kaldırıldı.

**Sol menü**
- Mobil çekmece her zaman etiketli çizilir (daraltma yalnızca masaüstü menüsüne ait); `role="dialog"`,
  Escape (paylaşılan katman yığını), açılışta odak, Tab döngüsü ve kapanışta odağın açan düğmeye dönmesi.
- Daraltılmış menüde ikonlar için hover ve klavye odağında görünen, `aria-describedby` ile bağlı ipucu;
  daralt düğmesi `aria-expanded`/`aria-controls` taşır. Tercih mevcut `localStorage` anahtarında kalıcıdır.

## Sonuçlar

- Tüm korumalı sayfalar daha geniş çalışır; liste ve tablo sayfaları ekran genişliğinden yararlanır.
- Kart ızgarası için küçük bir bileşen (`BalancedGrid`) ve bir saf işlev bakım yüküne eklenir; karşılığında
  kart sayısı role göre değişse de ana sayfada ölü alan kalmaz.
- Kısa bir kart, uzun bir kartla aynı satıra düşerse kartın içinde boşluk kalabilir (kartlar eşit yüksekliktedir).
  Sıralama bunu azaltacak biçimde seçildi; gerçek veriyle yoğun listelerde etkisi küçüktür.
- Koyu tema yüzeyleri değiştiği için görsel regresyon taraması (6 genişlik × 2 rol) uçtan uca teste eklendi.

## Değerlendirilen seçenekler

| Seçenek | Neden seçilmedi |
|---|---|
| Yalnızca `max-w` kaldırıp CSS Grid bırakmak | Son satırda boş sütun ve eşit olmayan yığınlar kalır |
| CSS `columns` (masonry) | Geniş kart iki sütun kaplayamaz; sıra sütun sütun okunur |
| Her kartı flex ile büyütmek | Satırlar arasında sütun hizası kaybolur |
| Pembe/mor marka vurgusu | Depodaki marka kırmızı; marka kimliği değiştirilmedi |
