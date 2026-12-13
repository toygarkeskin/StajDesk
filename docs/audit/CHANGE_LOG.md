# Denetim değişiklik kaydı

Dal: `claude/denetim-ve-sertlestirme` (taban: `main` @ `bc56854`). Sürüm notları için kök dizindeki
[CHANGELOG](../../CHANGELOG.md).

| Tarih | Değişiklik | Bulgu | Dosyalar |
|---|---|---|---|
| 2026-12-12 | Yönetici hesaplarının korunması | F-01 | `UserService.cs`, `UsersController.cs` |
| 2026-12-12 | Outbox olayları artık atlanmaz | F-02 | `OutboxDispatcher.cs` |
| 2026-12-12 | Varlık seçimi, ek dosya yineleme, kısıt ihlali eşlemesi | F-03, F-04 | `TicketService.cs`, `ExceptionMiddleware.cs` |
| 2026-12-12 | Genel değişiklik hata yakalayıcısı | F-05 | `main.tsx`, `lib/queryClient.ts` |
| 2026-12-12 | SHA sabitleme, bağımlılık incelemesi, belge denetimi, `concurrency` | F-06, F-07 | `.github/workflows/*`, `scripts/check-docs.mjs` |
| 2026-12-12 | `SUPPORT.md`, denetim belgeleri | — | `SUPPORT.md`, `docs/audit/*` |
| 2026-12-13 | Panel talep özeti veritabanında hesaplanır | O-02 | `DashboardService.cs` |
| 2026-12-13 | Ciro gün sınırı, CSV saati | F-08, F-09 | `RevenueService.cs`, `ReportService.cs` |
| 2026-12-13 | Seçenek alanı, klavye erişimi, pencere odağı, kopyalama ve boş durumlar | F-10 … F-13 | `frontend/src` |
| 2026-12-13 | İngilizce README, `README.tr.md`, sorun giderme, yol haritası, migration uyum testi | — | `README*.md`, `docs/*` |
| 2026-12-13 | Envanter penceresi sıfırlanıyor | F-14 | `Inventory.tsx` |
| 2026-12-13 | Talep filtre düzeni | F-15 | `Tickets.tsx` |
| 2026-12-13 | Dar ekrana geçişte anlık taşma | F-16 | `layout.tsx`, `layout.spec.ts` |

Veritabanı şeması değişmedi (migration yok). API sözleşmesindeki tek davranış farkları: yönetici hesaplarında 403,
kısıt ihlallerinde 500 yerine 409/400.
