# 0010. Holding / grup şirketi organizasyon şartnamesinin kapsamı

- **Durum:** Kabul (D + A)
- **Tarih:** 2026-12-07 (kabul: 2026-12-07)

## Bağlam

Kaynak gereksinimlerde iki ayrı iş vardır:

1. **StajDesk**: tek kurumluk çalışan portalı (destek talebi, onay akışları, envanter, iletişim). Bu depoda hayata geçirildi.
2. **Holding / grup şirketi organizasyon şartnamesi**: grup bünyesinde departman organizasyonu, alt birimler, görev dağılımı, sistem sahipliği ve departmanlar arası sorumluluk modeli. Şartname yalnızca yetkilendirme ya da IT erişim yönetimi değildir; "hangi departman hangi bilgiden, işlemden, sistemden ve süreçten sorumlu" sorusunu yanıtlamayı ister.

Bu iki iş aynı ürün kapsamına ait olmayabilir. Çalışma protokolü gereği ikincisi **varsayımla çözülmez ve yeni bir İK modülü yazılmaz**; önce kapsam kararı verilir. Karar verilmezse şartname ne uygulanır ne de resmen dışarıda bırakılır; gereksinim izlenebilirliği boşta kalır.

### Depoda bugün olan (doğrulanmış)

| Konu | Durum |
|---|---|
| Departman ağacı | `Department.ParentId` ile tek kurum içinde hiyerarşi var. **Şirket/holding katmanı yok** (şirket, tenant ya da grup şirketi alanı bulunmuyor). |
| Roller | `RoleCodes`: SUPER_ADMIN, ADMIN, CEO, GENERAL_MANAGER, DIRECTOR, MANAGER, DEPARTMENT_MANAGER, HR, IT, EMPLOYEE. İzinler rol bazlı; İK'ya özel `users.photo_manage` var. |
| Joiner | Hesap talebi (`AccountRequest`), ilk girişte parola belirleme zorunluluğu (`MustChangePassword`), e-posta doğrulama kodu. |
| Leaver (kısmen) | `UserService.DeactivateAsync`: `IsActive=false`, gerekçe ve zaman damgası, **refresh token'lar iptal**, BT'ye bildirim. Giriş, passkey girişi ve oturum yenileme `IsActive` denetler. |
| Sistem sahipliği, sorumluluk matrisi (RACI), şirketler arası ayrım | **Yok.** |
| Bordro, finans, sözleşme/özlük dosyası | **Yok** (StajDesk'in parçası olarak tasarlanmadı). |

### Leaver açıkları ve durumları

- ~~Erişim belirteci (JWT) 15 dk açık kalıyordu~~ **Doğrulandı ve kapatıldı (2026-12-07):** istek başına `IsActive` denetimi yoktu. Artık devre dışı bırakınca Redis'te kullanıcı başına iptal işareti yazılır; belirteç `iat` değeri işaretten önceyse reddedilir (`ISessionRevocation`). Canlıda doğrulandı: eski belirteç 401, yeniden girişle gelen yeni belirteç 200. Bilinen sınır: hesap yeniden etkinleştirilirse işaret silinir, eski belirteç kalan ömrü boyunca (en çok 15 dk) yeniden geçerli olur. Redis erişilemezse işaret okunamaz ve istek engellenmez (uyarı günlüğe yazılır); refresh token iptali yine geçerlidir.
- ~~Passkey ve E2EE cihaz kayıtları~~ **Kapatıldı:** devre dışı bırakmada passkey kayıtları silinir, E2EE cihazları iptal edilir (tek kullanımlık anahtarlar silinir), `AccessRevoked` denetim kaydı yazılır. Yeniden etkinleştirilen kullanıcı passkey'i yeniden eklemeli ve E2EE cihazını yeniden kaydetmelidir.
- ~~Devir süreci tanımlı değildi~~ **Kapatıldı (2026-12-07):** devre dışı bırakırken devralacak kişi seçilir; açık destek talepleri, açık görevler, projeler, bekleyen onaylar, üzerindeki başvurular, doğrudan bağlı çalışanlar ve yönettiği departman/mağazalar ona aktarılır. Devredilecek kayıt varsa devralan zorunludur (`HANDOVER_REQUIRED`); devralan aktif ve farklı bir kullanıcı olmalıdır; her şey tek işlemde yapılır ve `AccountHandover` denetim kaydı yazılır. Hiçbir kayıt silinmez; kapalı talepler ve biten görevler ayrılanın adında kalır (tarihçe). **Zimmetli cihazlar devredilmez**: IT'ye iade bildirimi gider. Devralan ayrılanın doğrudan raporuysa ayrılanın yöneticisine bağlanır. Yüklenen dosyalar kayıtlara bağlı olduğundan kayıtla birlikte kalır.
- ~~Mover için otomatik akış yoktu~~ **Kapatıldı (2026-12-07), departman değişikliği için:** roller küresel olduğundan departman değişince departmana bağlı roller (Yönetici, Departman müdürü, Direktör, İK, IT) otomatik kaldırılır; kurum geneli roller (Çalışan, Genel Müdür, CEO, Admin, Super Admin) değişmez, gerekirse yeni departmanda elle atanır. Kullanıcı eski departmanın müdürüyse, o departmandaki bağlı çalışanları ve bekleyen onayları devralana geçer (devralan zorunlu, `HANDOVER_REQUIRED`). Kullanıcıya önce sonuçlar gösterilir ve onaylatılır (`GET /api/users/{id}/mover`). `DepartmentMoved` denetim kaydı yazılır; açık erişim belirteci iptal edilir, yenilenen belirteç yeni rollerle gelir (canlıda doğrulandı). **Kapsam dışı kalan:** yalnızca unvan veya yönetici değişikliği rol/yetki değiştirmez (yetki unvandan değil roldendir); açık talepler ve görevler mover'da devredilmez, kullanıcıda kalır.

## Karar

**Kabul edildi (D + A):** Holding şartnamesini StajDesk'in **içine katmadan**, ayrı bir kapsam olarak ele almak ve StajDesk'te yalnızca hesap yaşam döngüsü açıklarını (yukarıdaki dört madde) ayrı, küçük dilimler olarak kapatmak. Yeni bir İK/organizasyon modülü, kullanıcı **seçenek B'yi onaylayana kadar yazılmaz**.

Karar kullanıcıya aittir ve D + A olarak verilmiştir: organizasyon şartnamesi şimdilik **kapsam dışı** (A), hesap yaşam döngüsü açıkları StajDesk içinde kapatılır (D). B veya C yönünde yeni bir istek gelirse ayrı ADR açılır.

## Seçenekler

| | Seçenek | Kazanç | Bedel / risk |
|---|---|---|---|
| A | **Şimdilik kapsam dışı**; StajDesk tek kurum olarak kalır | Sıfır risk, mevcut sürüm sağlam kalır | Şartname karşılanmaz; ileride çok şirketli yapıya geçmek daha pahalı olur |
| B | **StajDesk'in parçası**: şirket (holding) katmanı, departmanları şirkete bağlama, sistem sahipliği ve sorumluluk matrisi eklenir | Tek ürün, tek kimlik/yetki modeli | Büyük, çok tabloyu etkileyen geri dönüşü zor değişiklik (her sorgu şirket kapsamına girer); önce şema ve veri sınırı kararı (satır bazlı ayrım mı, ayrı veritabanı mı) gerekir |
| C | **Ayrı modül/ürün**, StajDesk ile yalnızca kimlik üzerinden bağlanır | StajDesk risksiz, şartname kendi hızında ilerler | İki sistemde kullanıcı/organizasyon verisi tutarlılığı sorunu |
| D | **Yalnızca hesap yaşam döngüsü** (joiner/mover/leaver) StajDesk'e eklenir, organizasyon şartnamesi A ya da C'ye gider | En somut güvenlik kazancı, küçük dilimler | Şartnamenin organizasyon tarafı karara bağlı kalır |

**Öneri: D + A** (yaşam döngüsü açıklarını kapat, organizasyon şartnamesini şimdilik kapsam dışı işaretle), karar B veya C yönünde çıkarsa ayrı ADR ile ele alınır.

## Onay beklenen kararlar

1. Holding şartnamesi: A, B, C veya D?
2. B/C seçilirse: şirketler arası veri ayrımı satır bazlı mı (tek veritabanı), ayrı veritabanı mı?
3. ~~Kalan leaver/mover açıkları~~ Tamamlandı: JWT, passkey, E2EE temizliği, devir akışı ve departman değişikliği (mover). Yaşam döngüsü açıkları kapandı; organizasyon şartnamesi karar gereği kapsam dışıdır (A).
4. Bordro, finans ve özlük dosyası bu ürünün **dışında** mı kalacak? (Gerçek kişisel veri ve mevzuat yükümlülüğü getirir.)

## Sonuçlar

- Bu belge kod değiştirmez; yalnızca karar kaydıdır.
- Karar gelene kadar organizasyon/İK modülü için hiçbir şema, uç nokta ya da ekran eklenmez.
- İzlenebilirlik: şartname maddeleri bu karardan sonra "uygulandı / kapsam dışı / ayrı ürün" olarak işaretlenir.
