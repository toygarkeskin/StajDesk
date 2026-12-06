# 0010. Holding / grup şirketi organizasyon şartnamesinin kapsamı

- **Durum:** Önerildi (karar bekliyor)
- **Tarih:** 2026-12-07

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

### Leaver için doğrulanmayan noktalar (açık risk, bu belgede çözülmüyor)

- Devre dışı bırakılan kullanıcının **kısa ömürlü erişim belirtecinin** (JWT) süre dolana kadar geçerli kalıp kalmadığı bu inceleme sırasında doğrulanmadı.
- Devre dışı kullanıcının **passkey** ve **E2EE cihaz** kayıtlarının silinip silinmediği doğrulanmadı; kodda bunu yapan bir adım görülmedi.
- Kullanıcının **açık talepleri, dosyaları ve atamaları** için devir süreci tanımlı değil.
- Mover (departman/unvan/yönetici değişince eski izinlerin temizlenmesi) için otomatik bir akış görülmedi.

## Karar

**Önerilen:** Holding şartnamesini StajDesk'in **içine katmadan**, ayrı bir kapsam olarak ele almak ve StajDesk'te yalnızca hesap yaşam döngüsü açıklarını (yukarıdaki dört madde) ayrı, küçük dilimler olarak kapatmak. Yeni bir İK/organizasyon modülü, kullanıcı **seçenek B'yi onaylayana kadar yazılmaz**.

Bu bir öneridir; karar kullanıcıya aittir.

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
3. Leaver açıkları (JWT süresi, passkey/E2EE kaydı temizliği, devir akışı) şimdi mi yapılsın? Her biri küçük ve geri alınabilir bir dilimdir; veritabanı değişikliği gerekirse yedek ve geri alma planıyla gelir.
4. Bordro, finans ve özlük dosyası bu ürünün **dışında** mı kalacak? (Gerçek kişisel veri ve mevzuat yükümlülüğü getirir.)

## Sonuçlar

- Bu belge kod değiştirmez; yalnızca karar kaydıdır.
- Karar gelene kadar organizasyon/İK modülü için hiçbir şema, uç nokta ya da ekran eklenmez.
- İzlenebilirlik: şartname maddeleri bu karardan sonra "uygulandı / kapsam dışı / ayrı ürün" olarak işaretlenir.
