# Depo envanteri

`main` @ `bc56854` üzerinde sayıldı (12 Aralık 2026). Yaklaşık 12 bin satır C# (migration hariç), 9 bin satır TypeScript.

| Klasör | İçerik |
|---|---|
| `backend/src/StajDesk.Api` | 40 denetleyici sınıfı, yaklaşık 186 uç; özellik klasörleri (Identity, Helpdesk, Workflow, FormKinds, Collaboration, Inventory, Insights, LoginCode) |
| `backend/src/StajDesk.Domain` | Varlıklar ve iş kuralları |
| `backend/src/StajDesk.Infrastructure` | EF Core (53 `DbSet`, 8 migration), outbox, RabbitMQ, e-posta, alan şifreleme, seed |
| `backend/src/StajDesk.Worker` | Bildirim tüketicisi (uygulama içi, e-posta, anlık) |
| `backend/tests` | xUnit |
| `frontend/src` | React + TypeScript + Vite; 50 sayfa bileşeni dosyası |
| `frontend/e2e` | 10 Playwright dosyası, 46 test |
| `deploy/`, `docker-compose*.yml` | Geliştirme ve canlı katman (Caddy) |
| `scripts/` | Gizli değer kurulumu, belge bağlantı denetimi |
| `.github/` | CI, CodeQL, tedarik zinciri (Trivy + SBOM), sürüm, Dependabot, şablonlar, CODEOWNERS |
| `docs/` | Mimari + 11 ADR dosyası, API, rehberler, güvenlik |

## Denetimin derinliği (dürüst kayıt)

- **Satır satır okunan:** kimlik, kullanıcı/rol, talep, dosya, envanter, gösterge paneli, genel site, outbox, worker,
  hata/güvenlik ara katmanları, `Program.cs`'in güvenlik bölümleri, frontend API/oturum/yönlendirme çekirdeği.
  Önceki turda (#26–#47): iş akışı, izin, iletişim modülleri, hız sınırı, E2EE uçları.
- **Desen taramasıyla bakılan:** frontend sayfaları (hata yönetimi, silme onayı, tehlikeli HTML), e2e gezintisiyle birlikte.
- **Satır satır okunmayan:** migration dosyaları, seed verisinin tamamı, tüm sayfa bileşenlerinin görsel/erişilebilirlik kodu.

## Referans depolar

`bbesli` (7 depo) ve `abdullahkaragoz` (38 depo) herkese açık listeleri incelendi. Topluluk/CI düzeni en olgun olan
`bbesli/Remoter`: yanıt süreli güvenlik politikası, CI'da belge bağlantı denetimi, "neyi yapmadım" bölümlü PR şablonu,
eski çalışmayı iptal eden `concurrency`. `abdullahkaragoz` depoları çoğunlukla README + LICENSE düzeyinde.
StajDesk'e uyarlanan: belge denetimi ve `concurrency`. Kod ya da metin kopyalanmadı.
