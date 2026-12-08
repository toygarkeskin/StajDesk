# Testler

| Katman | Araç | Sayı | Nerede |
|---|---|---|---|
| Backend birim + iş akışı | xUnit, EF Core InMemory | 103 | `backend/tests/StajDesk.Tests` |
| Mimari kuralları | xUnit + yansıma | 5 | `backend/tests/StajDesk.Tests/ArchitectureTests.cs` |
| Frontend birim | Vitest + Testing Library | 107 | `frontend/src/**/*.test.ts(x)` |
| Uçtan uca | Playwright | 46 | `frontend/e2e/*.spec.ts` |

## Hızlı: altyapı gerektirmez

```bash
cd backend && dotnet test
cd frontend && npm test && npm run lint
```

## Uçtan uca: çalışan sisteme karşı

```bash
docker compose up -d --build
cd frontend && npm run e2e
```

Windows'ta kurulu Edge kullanılır, ek tarayıcı indirilmez. Başka tarayıcı için `E2E_BROWSER=chrome`
veya `chromium`.

| Dosya | Ne denetler |
|---|---|
| `auth.spec.ts` | Parola + e-posta kodu (Mailpit API'sinden okunur), yanlış kodda kalan hak, 5 hatalı parolada `429`, ilk girişte zorunlu parola, oturumsuz erişim engeli, çıkış, genel sitede çalışan bilgisi sızmaması |
| `layout.spec.ts` | 1920/1440/1366/1024/768/480 px'te taşma yok, ana sayfa ızgarası her satırda kenardan kenara dolu ve satırdaki kartlar eşit yükseklikte; sol menü (`aria-expanded`, kalıcılık, erişilebilir ipucu), mobil çekmece (Escape, odak, Tab döngüsü), açık tema; 1920 ve 2560 px'te 40 sayfanın tamamı (taşma yok, içerik genişliği dolu, altlık içeriğin altında) |
| `release.spec.ts` | Yeni sürüm bildirimi (aynı sürümde görünmez, yeni sürümde tam genişlikte, 375 px'te taşmaz, Hayır hatırlanır ve daha yeni sürümde yeniden çıkar, Evet + kaydedilmemiş form onayı, 2 denemeden sonra vazgeçme, ağ hatası, çok sekme), ortak altlık, Sürüm Geçmişi |
| `crawl.spec.ts` | 7 rol × 40 sayfa: konsol hatası ve başarısız istek yok, liste → ayrıntı geçişleri, 375 px'te yatay taşma yok |
| `photo.spec.ts` | Profil fotoğrafı: çalışan yükleme denetimlerini görmez; İK yükler ve görüntülenir, imzası tutmayan dosya `400` ile reddedilir, kaldırılır |
| `e2ee.spec.ts` | Şifreli mesaj iki ayrı tarayıcı bağlamında: gönder → alıcı çözer → yanıt → gönderende "okundu"; hiçbir istek gövdesinde düz metin yok |
| `passkey.spec.ts` | Passkey (WebAuthn) uçtan uca: tarayıcının sanal doğrulayıcısıyla (CDP) kayıt → parola yazmadan giriş → silme; Chromium/Edge gerekir |
| `lifecycle.spec.ts` | Hesap yaşam döngüsü arayüzden kaydederek (her seferinde yeni geçici kullanıcı): oluştur → ilk giriş ve zorunlu parola → IT rolü → departman değişince rol kaldırılır, oturum yenilenerek sürer → devre dışı bırak → açık oturum düşer, giriş reddedilir |
| `handover.spec.ts` | Hesap devri ve departman değişikliği onay pencereleri (yalnızca okur): devredilecek kayıtlar ve kalkacak roller gösterilir, devralan seçilmeden onaylanamaz |
| `flows.spec.ts` | Talep yaşam döngüsü ve anlık bildirim, izin onay zinciri, ciro ve vardiya kuralları, form tasarımcısı, kaydırma davranışı |

Ortam değişkenleri: `E2E_BASE_URL` (varsayılan `http://localhost:3100`), `E2E_MAILPIT`
(varsayılan `http://localhost:8126`), `E2E_PASSWORD` (varsayılan `.env` içindeki demo parolası).

## Mimari testleri

Katman kuralları belgede yazmakla kalmaz, testte kırılır:

| Kural | Neden |
|---|---|
| `Domain` hiçbir `StajDesk.*` projesine ve EF Core / ASP.NET / Npgsql'e bağlı değildir | İş kuralları çerçeveden bağımsız kalsın |
| `Infrastructure` yalnızca `Domain`'e bağlıdır | Bağımlılık yönü içeri doğru |
| Controller'lar `StajDesk.Api.Features` ad alanında ve `…Controller` adıyla durur | Giriş noktaları tek yerde |
| Form türü işleyicileri `…Service` (standart: `…Handler`) adını taşır | [ADR 0003](../architecture/decisions/0003-form-turu-isleyicileri.md) |

## CI

Her push ve pull request'te [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml):

1. **Gizli bilgi taraması:** gitleaks, tüm geçmiş
2. **Backend:** `dotnet build -warnaserror` + `dotnet test`
3. **Frontend:** `oxlint --deny-warnings`, `npm test`, `npm run build` (tip kontrolü dahil)

Ayrıca [`codeql.yml`](../../.github/workflows/codeql.yml) her push'ta ve haftada bir C# ile TypeScript kodunda güvenlik analizi yapar.

Bir sürüm yayınlandığında [`release.yml`](../../.github/workflows/release.yml) API, Worker ve Web
imajlarını `ghcr.io`'ya gönderir.

## README ekran görüntülerini yenilemek

Görüntüler **yalnızca kurgusal demo verisiyle** alınmalıdır. Gerçek kurum dosyası yüklü bir sisteme
karşı çalıştırmayın.

```bash
docker compose up -d --build          # backend/seed-private/ boşken, temiz veritabanı
cd frontend && npm run screenshots    # → docs/images/*.png
```
