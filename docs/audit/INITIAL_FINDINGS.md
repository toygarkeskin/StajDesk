# Bulgular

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

## Açık bulgular

| ID | Öncelik | Bulgu | Neden düzeltilmedi / gereken |
|---|---|---|---|
| O-01 | P2 | `users.manage` sahibi kendine yönetici olmayan bir rolü (ör. İK) verebilir ve o rolün yetkilerini kazanır. | **Ürün sahibi kararı:** kendi rolünü değiştirme yasaklansın mı? İş kuralı uydurulmadı. |
| O-02 | P2 | **Giderildi (13 Aralık):** gösterge paneli tüm çözülmüş talepleri belleğe çekiyordu; özet artık tek SQL sorgusu. 2400 çözülmüş kayıtla PostgreSQL 17 üzerinde eski hesapla aynı sonucu verdi. Doğum günü listesi hâlâ tüm aktif kullanıcıları okur: doğum tarihi şifreli olduğundan SQL ile süzülemez. | Testler: `DashboardStatsTests` (3). |
| O-03 | P3 | Cihazın güncel zimmet sahibi, önceki sahiplerin ad ve e-postalarını görür. | Ürün sahibi kararı (envanter geçmişi görünürlüğü). |
| O-04 | P3 | Kullanıcı başına yükleme kotası yok; hiçbir kayda bağlanmayan dosyalar temizlenmiyor. | Saklama süresi kararı gerekir. |
| O-05 | P3 | `outbox` ve `notifications` tabloları süresiz büyür. | Saklama süresi kararı gerekir. |
| O-06 | P3 | Birden fazla API kopyası aynı outbox olayını iki kez yayınlayabilir (tüketici uygulama içi bildirimde yinelemeyi eler, e-posta elenmez). | Tek API kopyasıyla sorun yok; ölçeklemeden önce satır kilidi gerekir. |
| O-07 | P3 | `LICENSE` yok. | Lisans hakkı deponun sahibinin kararıdır; eklenmedi. |
| O-08 | P3 | Teknik belgeler Türkçe. | Mevcut dil korunarak tutarlılık tercih edildi; İngilizceye çeviri ayrı bir iş. |
