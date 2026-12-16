# Bilinen sorunlar ve düzeltilenler

Denetim başlangıcı: 12 Aralık 2026. Öncelikler: **P0** kritik güvenlik/veri bütünlüğü ·
Denetim: 12 Aralık 2026, başlangıç noktası `main` @ `bc56854`. Öncelikler: **P0** kritik güvenlik/veri bütünlüğü ·
**P1** önemli işlev/güvenlik · **P2** kalite/tamlık · **P3** iyileştirme.
"Doğrulandı" yalnızca testle ya da çalıştırarak gösterilen durum için kullanılır.

## Düzeltilenler

| ID | Öncelik | Bulgu ve kanıt | Etkilenen dosya | Yapılan düzeltme | Test | Durum |
|---|---|---|---|---|---|---|
| F-01 | P1 | **Yetki yükseltme:** `users.manage` (IT rolünde var) hedef hesabın ayrıcalığına bakmadan e-posta değiştirme, parola sıfırlama, devre dışı bırakma ve rol silmeye izin veriyordu; IT personeli Super Admin hesabını ele geçirebilirdi. | `UserService.cs`, `UsersController.cs` | Yönetici hesapları (Super Admin, Admin, `roles.manage` taşıyan rol) yalnızca Super Admin / rol yöneticisi tarafından değiştirilir. | `PrivilegedAccountGuardTests` (5) | Doğrulandı |
| F-02 | P1 | **Olay kaybı:** kuyruk kapalıyken baştaki olayın deneme sayısı her turda arttı; 20'de olay kalıcı olarak atlanıyordu. Birkaç dakikalık RabbitMQ kesintisi bildirim kaybettirirdi. | `OutboxDispatcher.cs` | Hiçbir olay elenmez; 20+ denemeli olanlar sıranın sonuna alınır. Şema değişikliği yok. | `OutboxRetryTests` | Doğrulandı |
| F-03 | P2 | Departmanı olmayan çalışan, departmansız herhangi bir varlığı talebe bağlayabiliyordu (`null == null`). | `TicketService.cs` | Departman eşleşmesi yalnızca kullanıcının departmanı varsa sayılır. | `Departmani_olmayan_…` | Doğrulandı |
| F-04 | P2 | Talebe zaten ekli dosyayı yeniden eklemek birincil anahtar ihlaliyle 500 veriyordu; genel olarak benzersizlik/yabancı anahtar ihlalleri de 500 oluyordu. | `TicketService.cs`, `ExceptionMiddleware.cs` | Ekli dosyalar atlanır; PostgreSQL `23505` → 409, `23503` → 400. | `Ayni_dosyayi_…`, `DbConstraintMappingTests` (3) | Doğrulandı |
| F-05 | P2 | Arayüzde kendi `onError`'u olmayan silmeler (doküman, makale, yönlendirme kuralı, içerik) başarısız olunca kullanıcı hiçbir şey görmüyordu. | `main.tsx`, `lib/queryClient.ts` | Genel değişiklik hata yakalayıcısı. | `queryClient.test.ts` (2) | Doğrulandı |
| F-06 | P3 | GitHub Actions eylemleri değiştirilebilir etiketlerle çağrılıyordu (yalnızca Trivy sabitliydi). | `.github/workflows/*` | 29 çağrının tamamı commit SHA'sına sabitlendi (Dependabot günceller). | CI | Doğrulandı (PR #48 CI) |
| F-07 | P3 | Belge bağlantıları hiç denetlenmiyordu; PR ile gelen açıklı bağımlılık engellenmiyordu. | `ci.yml`, `scripts/check-docs.mjs` | "Belge bağlantıları" ve "Bağımlılık incelemesi" işleri; PR'larda eski çalışmayı iptal eden `concurrency`. | Betik yerelde geçti | Doğrulandı (PR #48 CI) |
| F-08 | P2 | Ciro mükerrer kontrolü ve özeti günü UTC'ye göre başlatıyordu; 00:00–03:00 (TR) arasında girilen bildirim aynı gün için ikinci kez girilebiliyordu. | `RevenueService.cs` | Gün sınırı Türkiye saatine göre. | `RevenueDayBoundaryTests` (düzeltmeden önce kırmızı) | Doğrulandı |
| F-09 | P3 | Talep CSV'sindeki saatler sunucunun yerel saatine bağlıydı (Docker dışında UTC yazardı). | `ReportService.cs` | `BusinessTime.ToLocal`. | Derleme ve mevcut testler | Uygulandı, ayrı testi yok |
| F-10 | P1 | Form tasarımcısında "Seçenekler" kutusuna virgül ve boşluk yazılamıyordu; klavyeyle birden fazla seçenek girilemiyordu. | `FormBuilder.tsx`, `OptionsInput.tsx` | Metin ayrıca tutulur. | `OptionsInput.test.tsx` (2) | Doğrulandı |
| F-11 | P2 | Tablo satırları yalnızca fareyle açılıyordu (8 ekran); yönlendirme kuralı silme düğmesi başka bir düğmenin içindeydi ve klavyeyle çalışmıyordu. | `rowProps.ts`, 8 sayfa | Satırlar Enter/Boşluk ile açılır; ayrı silme düğmesi. | Tip kontrolü, e2e | Uygulandı, ayrı testi yok |
| F-12 | P2 | Pencere ve çekmecelerde klavye odağı arkada kalıyor, Tab dışarı çıkıyordu. | `useDialogFocus.ts`, `ui.tsx` | Odak taşınır, içeride döner, geri verilir; başlık bağlandı. | `useDialogFocus.test.tsx` | Doğrulandı |
| F-13 | P3 | HTTP üzerinden geçici parola kopyalanamıyor ama hata görünmüyordu; boş içerik sekmeleri boş kart gösteriyordu. | `Users.tsx`, `ContentAdmin.tsx` | Hata bildirimi ve boş durum. | — | Uygulandı, ayrı testi yok |
| F-14 | P2 | Envanter "Varlık ekle / düzenle" penceresi kapatılınca form sıfırlanmıyordu; sonraki açılışta önceki giriş geliyordu. | `Inventory.tsx` | Kapanınca `reset()`. | `AssetDrawer.test.tsx` (düzeltmeden önce kırmızı) | Doğrulandı |
| F-15 | P3 | Talep listesinde 1280 px genişlikte filtre yazıları kesiliyordu. | `Tickets.tsx` | Izgara 3 sütun; 6 sütun yalnız çok geniş ekranda. | Ekran görüntüsü, e2e | Doğrulandı |
| F-16 | P3 | 1024 px'ten dara geçerken içerik boşluğu 150 ms animasyonla kalkıyor, bu sırada üst çubuk taşıyordu (yöneticide 185 px'e kadar). CI'da yerleşim testini aralıklı düşürdü. | `layout.tsx` | Animasyon yalnızca `lg` ve üstünde. | `layout.spec.ts` yeni test (eski kodda kırmızı) | Doğrulandı |

## Açık bulgular

| ID | Öncelik | Bulgu | Neden düzeltilmedi / gereken |
|---|---|---|---|
| O-01 | P1 | **Giderildi (16 Aralık):** `users.manage` sahibi kendine rol verebiliyor, İK/CEO parolasını sıfırlayıp hesabı ele geçirebiliyordu. Kendi rolünü değiştirme ve hassas hesapları yönetme kapatıldı. Ayrıca müdür, form onay adımlarını silip anında onay sağlayabiliyordu; o da kapatıldı. | Testler: `SensitiveRoleGuardTests`, `ApprovalStepGuardTests`. |
| O-02 | P2 | **Giderildi (13 Aralık):** gösterge paneli tüm çözülmüş talepleri belleğe çekiyordu; özet artık tek SQL sorgusu. 2400 çözülmüş kayıtla PostgreSQL 17 üzerinde eski hesapla aynı sonucu verdi. Doğum günü listesi hâlâ tüm aktif kullanıcıları okur: doğum tarihi şifreli olduğundan SQL ile süzülemez. | Testler: `DashboardStatsTests` (3). |
| O-03 | P3 | Cihazın güncel zimmet sahibi, önceki sahiplerin ad ve e-postalarını görür. | Ürün sahibi kararı (envanter geçmişi görünürlüğü). |
| O-04 | P3 | Kullanıcı başına yükleme kotası yok; hiçbir kayda bağlanmayan dosyalar temizlenmiyor. | Saklama süresi kararı gerekir. |
| O-05 | P3 | `outbox` ve `notifications` tabloları süresiz büyür. | Saklama süresi kararı gerekir. |
| O-06 | P3 | Birden fazla API kopyası aynı outbox olayını iki kez yayınlayabilir (tüketici uygulama içi bildirimde yinelemeyi eler, e-posta elenmez). | Tek API kopyasıyla sorun yok; ölçeklemeden önce satır kilidi gerekir. |
| O-07 | P3 | `LICENSE` yok. | Lisans hakkı deponun sahibinin kararıdır; eklenmedi. |
| O-08 | P3 | Teknik belgeler Türkçe. | Mevcut dil korunarak tutarlılık tercih edildi; İngilizceye çeviri ayrı bir iş. |
| O-09 | P2 | **Giderildi (16 Aralık):** boş canlı veritabanı demo kullanıcılarıyla doluyordu. Canlı katmanda demo verisi kapalı; `ADMIN_EMAIL` ile tek yönetici açılır. | Testler: `BootstrapSeedTests`. |
| O-10 | P3 | **Giderildi (16 Aralık):** aynı mağaza ve gün için eşzamanlı iki ciro bildirimi kabul edilebiliyordu. Süreç içi kilitle sıraya alındı; birden fazla API kopyasında veritabanı kısıtı hâlâ gerekir (bkz. O-06). | `KeyedLock`, `SmallFixTests`. |
