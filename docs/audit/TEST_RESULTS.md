# Test sonuçları

12 Aralık 2026, `claude/denetim-ve-sertlestirme` dalı, Windows 11 + Docker 29.

| Komut | Sonuç |
|---|---|
| `cd backend && dotnet build -warnaserror` | 0 uyarı, 0 hata |
| `cd backend && dotnet test` | 222 / 222 geçti (11'i bu denetimde eklendi) |
| `cd frontend && npm run lint` | temiz |
| `cd frontend && npx tsc -b` | temiz |
| `cd frontend && npx vitest run` | 110 / 110 geçti (2'si bu denetimde eklendi) |
| `node scripts/check-docs.mjs` | tüm göreli bağlantılar geçerli |
| `docker compose up -d --build` + `cd frontend && npx playwright test` | 46 testin 45’i geçti; 1’i (Super Admin sayfa taraması) bilgisayar uyku moduna geçtiği için `ERR_NETWORK_IO_SUSPENDED` ile kaldı, tek başına yeniden çalıştırılınca geçti |
| `cd frontend && npm audit` | bilinen açık yok |
| `dotnet list StajDesk.slnx package --vulnerable --include-transitive` | 5 projede açıklı paket yok |

E2e, geliştirme ortamıyla çakışmaması için ayrı proje adı ve portlarla (3101/8127) çalıştırıldı.

## Kapsanmayanlar

- Frontend üretim derlemesi ayrı komutla değil, `web` imajı derlenirken çalışır.
- Yük testi ve sızma testi bu turda yapılmadı.
- Yedekten geri yükleme denenmedi.
- F-01 için tarayıcıdan uçtan uca senaryo yok; servis düzeyinde testlidir.
- F-02 çalışan RabbitMQ kesintisiyle denenmedi; sorgu sırası birim testlidir.
