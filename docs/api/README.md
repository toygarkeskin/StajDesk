# API Referansı

Canlı ve eksiksiz şema: **`/swagger`** (OpenAPI 3: `/openapi/v1.json`). Tüm yanıtlar standart zarfla döner:

```json
{ "success": true, "data": { }, "message": "İşlem mesajı", "errors": { "alan": ["hata"] }, "code": "VALIDATION" }
```

Kimlik doğrulama iki adımlıdır:
1. `POST /api/auth/login` `{ email, password }` → `{ requiresCode: true, challenge: { challengeId, maskedEmail, expiresAt, resendAfterSeconds, codeLength, usesApp } }`; kod e-postayla gider. `usesApp: true` ise e-posta gitmez, doğrulama uygulamasının kodu ya da yedek kod beklenir.
2. `POST /api/auth/login/verify` `{ challengeId, code }` → `accessToken` (15 dk, `Authorization: Bearer …`) + httpOnly `sd_rt` refresh çerezi (7 gün, rotasyonlu).

`POST /api/auth/login/resend` `{ challengeId }` yeni kod gönderir. `POST /api/auth/refresh` çerez yoksa `204` (oturum yok), çerez geçersiz ya da süresi dolmuşsa `401` döner. SMTP tanımlı değilse (veya `Auth:LoginCode:Enabled=false`) 1. adım doğrudan `auth` döner.
Durum kodları: `200/201/204` başarı · `400` doğrulama · `401` oturum yok/süresi doldu · `403` yetki yok (`PASSWORD_CHANGE_REQUIRED` dahil) · `404` · `409` çakışma (kayıt aynı anda başkası tarafından değiştiyse `CONCURRENCY_CONFLICT`: kaydı yenileyip tekrar deneyin) · `429` hız sınırı · `500`.

| Grup | Uç noktalar | Yetki |
|---|---|---|
| Kimlik | `POST /api/auth/login` · `POST /api/auth/login/verify` · `POST /api/auth/login/resend` · `POST /api/auth/refresh` · `POST /api/auth/logout` · `POST /api/auth/demo` (yalnızca `DEMO_LOGIN=true`) · `GET /api/auth/me` · `POST /api/auth/change-password` · `PUT /api/auth/profile` | login/refresh/logout/demo anonim |
| Passkey | `POST /api/auth/passkey/options` · `POST /api/auth/passkey/login` (anonim) · `GET /api/passkeys` · `POST /api/passkeys/register/options` · `POST /api/passkeys/register` · `DELETE /api/passkeys/{id}` | giriş: anonim · diğerleri: oturum (yalnızca kendi kayıtları) |
| Doğrulama uygulaması | `GET /api/totp` · `POST /api/totp/setup` `{ currentPassword }` · `POST /api/totp/confirm` `{ code }` · `POST /api/totp/recovery-codes` `{ currentPassword }` · `POST /api/totp/disable` `{ currentPassword }` | oturum (yalnızca kendi kaydı) |
| Kullanıcılar | `GET/POST /api/users` · `GET/PUT /api/users/{id}` · `PUT /api/users/{id}/roles` · `POST /api/users/{id}/deactivate` · `/activate` · `/reset-password` · `GET /api/users/{id}/handover` (devir önizleme) · `GET /api/users/{id}/mover?departmentId=` (departman değişikliği önizleme) | `users.manage` (roller: `roles.manage` gerekebilir). `deactivate` gövdesi `{ reason, handoverToUserId? }`, `PUT` gövdesi `handoverToUserId?` kabul eder; devredilecek kayıt varsa devralan zorunludur (`400 HANDOVER_REQUIRED`) |
| Uçtan uca şifreli mesaj | `POST/GET /api/e2ee/devices` · `DELETE /api/e2ee/devices/{id}` · `POST /api/e2ee/devices/{id}/keys` · `GET /api/e2ee/devices/{id}/key-count` · `GET /api/e2ee/users/{id}/devices` · `POST /api/e2ee/users/{id}/claim` · `POST /api/e2ee/messages` · `GET /api/e2ee/messages/{otherId}` · `POST /api/e2ee/messages/{otherId}/read` · `GET /api/e2ee/messages/{otherId}/receipt` · `GET /api/e2ee/conversations` | oturum; anahtar alma (`claim`) aynı kişi için aynı hedefe 10 dakikada 10, mesaj gönderimi kullanıcı başına dakikada 60 istekle sınırlı (`429`). Düz metin `POST /api/messages` artık `410`. Ayrıntı: [e2ee.md](../guides/e2ee.md) |
| Hesap talepleri | `GET/POST /api/account-requests` · `POST /api/account-requests/{id}/approve` · `/reject` | `accounts.request` / `accounts.approve` |
| Organizasyon | `GET/POST/PUT /api/org/departments` · `GET/POST/DELETE /api/org/titles` · `GET/POST/PUT/DELETE /api/org/groups` · `GET/POST/PUT/DELETE /api/org/roles` · `GET /api/org/permissions` | okuma: oturum · yazma: `org.manage`, `roles.manage` |
| Rehber | `GET /api/directory` · `GET /api/directory/{id}` · `GET /api/directory/birthdays` | oturum (yalnızca iş iletişim bilgileri) |
| Talepler | `GET/POST /api/tickets` · `GET /api/tickets/export` (CSV, listeyle aynı süzgeçler) · `GET/PUT /api/tickets/{id}` · `PATCH /api/tickets/{id}/status` · `PATCH /api/tickets/{id}/assign` · `POST /api/tickets/{id}/comments` · `POST /api/tickets/{id}/attachments` (`?isInternal=true`: iç dosya) · `DELETE /api/tickets/{id}` | görünürlük kuralı; atama ve iç dosya `tickets.manage`; CSV rapor yetkisi ya da `tickets.view_all`; silme `tickets.delete` |
| Talep ayarları | `GET/POST/PUT/DELETE /api/ticket-categories` · `GET/POST/PUT/DELETE /api/routing-rules` · `POST /api/routing-rules/test` | `tickets.configure` |
| Bilgi bankası | `GET/POST /api/kb` · `GET/PUT/DELETE /api/kb/{id}` · `POST /api/kb/{id}/helpful` | yazma `kb.manage` |
| Dosyalar | `POST /api/files` (multipart, ≤10 MB, tür + imza kontrolü) · `GET /api/files/{id}` (bağlı kayda erişim kontrolü) | oturum |
| Envanter | `GET/POST /api/assets` · `GET/PUT/DELETE /api/assets/{id}` · `POST /api/assets/{id}/checkout` · `/checkin` · `GET/POST/PUT /api/licenses` · `POST /api/licenses/{id}/install` · `DELETE /api/licenses/installations/{id}` | okuma: kendi zimmeti / `inventory.view` · yazma `inventory.manage` |
| Formlar | `GET /api/forms` · `GET /api/forms/{key}` · `POST/PUT /api/forms` · `POST /api/forms/{key}/submissions` | tasarım `forms.manage` (kendi birimi) |
| Başvurular | `GET /api/submissions?scope=mine|approvals|assigned|history|all` · `GET /api/submissions/{id}` · `POST …/approve` · `/reject` · `/complete` · `/cancel` · `/comments` | onaylayıcı / başvuran / sorumlu |
| Ciro / Vardiya | `GET /api/revenue/summary?days=30` · `GET /api/shifts?from=&to=` | ciro: rapor yetkisi / sorumlu birim → şirket geneli, diğerleri yalnızca kendi bildirimleri · vardiya: kendi departmanı, `leave.manage` tümü |
| İzin ve limit | `GET /api/leave/balance` · `GET /api/leave/calendar` · `GET/PUT /api/leave/balances` · `GET/PUT /api/limits` | `leave.manage`, `limits.manage` |
| İletişim | `/api/announcements` · `/api/banners` (+`PUT /order`) · `GET/PUT /api/seasonal-theme` (yılbaşı görünümü) · `/api/events` (+`/attend`) · `/api/jobs` · `/api/achievements` (+`/like`) · `/api/surveys` (+`/responses`, `/results`) · `/api/documents` · `/api/messages` | yazma `content.manage`, `surveys.manage`, `documents.manage` |
| Operasyon | `/api/projects` · `/api/tasks` (+`PATCH /status`) · `GET/POST/PUT /api/stores` · `/api/on-call` | `projects.manage`, `stores.manage`, `oncall.manage` |
| Gerçek zamanlı | SignalR hub `/hubs/notifications` (sunucu → istemci olayı: `notification`). WebSocket başlık taşıyamadığı için token yalnızca bu yolda `access_token` sorgu parametresiyle kabul edilir. | oturum (yalnızca kendi) |
| Bildirimler | `GET /api/notifications` · `GET /api/notifications/unread-count` · `POST /api/notifications/{id}/read` · `POST /api/notifications/read-all` | oturum (yalnızca kendi) |
| Panel / rapor | `GET /api/dashboard` · `GET /api/reports/tickets` (+`/export` CSV) · `/workflows` · `/inventory` · `/people` · `GET /api/apps` | rapor kapsamı yetkiye göre |
| Genel site | `GET /api/public/home` · `GET /api/public/market` · `GET /api/public/weather?city=` · `GET /api/public/theme` | anonim, IP başına 120 istek/dk (`theme`: 1200) |
| Sistem | `GET /api/system/health` · `GET/DELETE /api/system/cache` · `GET /api/audit-logs` · `GET /health/live` · `GET /health/ready` · `GET /api/health` | `system.manage`, `audit.view` |

Postman koleksiyonu: [`docs/api/StajDesk.postman_collection.json`](StajDesk.postman_collection.json) — `Login` isteği token'ı koleksiyon değişkenine otomatik yazar.
