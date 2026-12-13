<div align="center">

[English](README.md) · **Türkçe**

<img src="frontend/public/favicon.svg" alt="StajDesk logosu" width="72" height="72">

# StajDesk

**Kurumsal çalışan portalı ve talep yönetim sistemi.**

Destek talepleri · envanter · çok adımlı onay akışları · 43 departman uygulaması · kurum içi iletişim — tek portalda, role göre.

[![CI](https://github.com/toygarkeskin/StajDesk/actions/workflows/ci.yml/badge.svg)](https://github.com/toygarkeskin/StajDesk/actions/workflows/ci.yml)
[![Sürüm](https://img.shields.io/github/v/release/toygarkeskin/StajDesk?label=s%C3%BCr%C3%BCm)](https://github.com/toygarkeskin/StajDesk/releases)
[![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4?logo=dotnet&logoColor=white)](backend)
[![React 19](https://img.shields.io/badge/React-19-149ECA?logo=react&logoColor=white)](frontend)
[![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-336791?logo=postgresql&logoColor=white)](docker-compose.yml)
[![Docker](https://img.shields.io/badge/docker%20compose-tek%20komut-2496ED?logo=docker&logoColor=white)](#kurulum)

[Bugün ne çalışıyor](#bugün-ne-çalışıyor) · [Kurulum](#kurulum) · [Mimari](#mimari) · [Belgeler](#belgeler) · [Katkı](#katkı)

</div>

---

<p align="center">
  <img src="docs/images/dashboard.png" alt="Çalışan ana sayfası: izin bakiyesi, açık talepler, onay bekleyenler, son talepler, yaklaşan etkinlikler ve doğum günleri" width="100%">
</p>

> **Proje durumu: çalışan bir demo.** Talep, onay, envanter ve kurum içi iletişim uçtan uca çalışır ve
> testlidir. **Gerçek kullanıcılara henüz hazır değildir:** boş canlı veritabanı da demo hesaplarıyla dolar ve
> yedekten geri yükleme denenmemiştir. Ayrıntı [Bugün ne çalışıyor](#bugün-ne-çalışıyor) tablosunda ve
> [yol haritasında](docs/roadmap.md).

## StajDesk nedir?

StajDesk, bir perakende şirketinin merkez ofis, bölge ve mağaza çalışanlarının günlük işlerini tek
portalda toplar. Bir çalışan arızayı bildirir, izne çıkar, ciro girer, vardiya değiştirir; talep doğru
ekibe kendiliğinden yönlenir, onay sırası kimdeyse ona düşer, sonuç e-postayla ve **anında**
ekrana gelir.

GLPI'nin talep yönetimi yaklaşımını temel alır ve onu modern bir arayüz ile üç ilke üzerine yeniden kurar:

1. **Kurallar sunucudadır.** Arayüz yalnızca gösterir; yetki, görünürlük, izin bakiyesi, ciro
   tutarlılığı ve vardiya çakışması API'de denetlenir. Ön yüz atlansa da kural çiğnenemez.
2. **Hiçbir olay kaybolmaz.** Bildirimler veritabanıyla aynı işlemde *outbox*'a yazılır, RabbitMQ
   üzerinden Worker'a gider. Kuyruk ya da Worker kapalıyken üretilen olaylar sonra işlenir.
3. **Depoda sır yok.** Parola, anahtar ve gerçek kurum verisi depoya girmez; sistem eksik ya da
   örnek değerle açılmayı reddeder.

## Ekran görüntüleri

<table>
  <tr>
    <td width="50%"><img src="docs/images/tickets.png" alt="IT destek talep listesi: durum, öncelik, talep sahibi, atanan kişi ve SLA kalan süresi sütunları"></td>
    <td width="50%"><img src="docs/images/ticket-detail.png" alt="Talep ayrıntısı: işlem düğmeleri, etkinlik geçmişi, yanıt ve dosya ekleme, atama paneli"></td>
  </tr>
  <tr>
    <td align="center">Talep kuyruğu: sekmeli görünümler, filtreler, SLA geri sayımı</td>
    <td align="center">Talep ayrıntısı: üstlen, işleme al, yanıtla, çöz</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/submission.png" alt="İzin başvurusu ayrıntısı: başvuru, yönetici onayı ve İK onayı adımlarından oluşan onay zinciri"></td>
    <td width="50%"><img src="docs/images/form-builder.png" alt="Form tasarımcısı: form bilgileri ve onay adımları sekmesi"></td>
  </tr>
  <tr>
    <td align="center">Çok adımlı onay: her adımın kimde olduğu görünür</td>
    <td align="center">Form tasarımcısı: kodsuz yeni uygulama ve onay zinciri</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/reports.png" alt="Raporlar: toplam, açık, çözülen talep ve SLA uyumu kartları, günlük oluşturulan ve çözülen talep grafiği"></td>
    <td width="50%"><img src="docs/images/system.png" alt="Sistem durumu: PostgreSQL, Redis, RabbitMQ, Worker ve Seq sağlık kartları"></td>
  </tr>
  <tr>
    <td align="center">Raporlar: filtrelenebilir, CSV dışa aktarım</td>
    <td align="center">Sistem durumu: altyapının canlı sağlık kontrolü</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/login.png" alt="Çalışan girişi ekranı"></td>
    <td width="50%"><img src="docs/images/landing.png" alt="Genel tanıtım sitesi: banner, piyasa verileri ve hava durumu"></td>
  </tr>
  <tr>
    <td align="center">Giriş: parola + e-postaya gelen 6 haneli kod</td>
    <td align="center">Genel site: TCMB kurları, gram altın, hava durumu</td>
  </tr>
</table>

<p align="center">
  <img src="docs/images/mobile.png" alt="Telefon görünümü: ana sayfa kartları tek sütunda" width="260">
  &nbsp;&nbsp;
  <img src="docs/images/leave.png" alt="İzin uygulaması: bakiye, takvim ve başvuru formu" width="560">
</p>
<p align="center"><sub>375 px'ten masaüstüne her ekran taşmadan çalışır (uçtan uca testlerle denetlenir) · açık ve koyu tema</sub></p>

Görüntüler gerçek arayüzden, kurgusal demo verisiyle
[`frontend/e2e/screenshots/readme.shots.ts`](frontend/e2e/screenshots/readme.shots.ts) tarafından alınır
(`npm run screenshots`).

## Kurulum

Gerekenler: **Docker** (Compose v2) ve **Node.js 20+** (yalnızca gizli değerleri üretmek için).

```bash
node scripts/setup-secrets.mjs   # .env: rastgele parolalar ve JWT anahtarı (demo parolası SEED_DEFAULT_PASSWORD satırında)
docker compose up -d --build
```

İlk açılış şemayı kurar ve boş veritabanını demo verisiyle doldurur.

| Ne | Adres |
|---|---|
| **Portal** | http://localhost:3100 |
| **E-postalar (Mailpit)** — giriş kodu burada | http://localhost:8126 |
| API belgesi (Swagger) | http://localhost:3100/swagger |
| Günlükler (Seq) | http://localhost:5342 |
| Kuyruklar (RabbitMQ) | http://localhost:15673 |
| Sağlık | http://localhost:3100/health/ready |

Yönetim arayüzleri ve altyapı yalnızca bu bilgisayardan açılır; ağdan yalnızca portal erişilebilir.
Canlı ortam için HTTPS katmanı: [docs/guides/deployment.md](docs/guides/deployment.md) · Telefondan denemek: [docs/guides/phone.md](docs/guides/phone.md)

### Demo hesapları

Parola: `.env` içindeki `SEED_DEFAULT_PASSWORD`. Parolanın ardından hesabın e-postasına **6 haneli
doğrulama kodu** gider; kodu Mailpit'te görürsünüz (giriş ekranında bağlantısı vardır).

| E-posta | Rol | Ne görür |
|---|---|---|
| `calisan@devoplus.local` | Çalışan | Kendi talepleri, izin/masraf başvuruları, zimmetli cihazlar |
| `mudur@devoplus.local` | Departman yöneticisi | Ekip onayları, departman talepleri ve raporları |
| `it.destek@devoplus.local` | IT destek | Talep kuyruğu, envanter, hesap onayları |
| `ik.uzman@devoplus.local` | İK | Hesap talebi, izin bakiyeleri, içerik ve anketler |
| `superadmin@devoplus.local` | Süper yönetici | Tüm yönetim ekranları, rol/izin matrisi, sistem durumu |
| `ceo@devoplus.local` | CEO | Şirket geneli raporlar |
| `magaza.yonetici@devoplus.local` | Mağaza müdürü | Mağaza personeli onayları |
| `yeni.personel@devoplus.local` | Yeni çalışan | İlk girişte zorunlu parola belirleme |

Demoyu adım adım nasıl göstereceğiniz: [docs/guides/demo.md](docs/guides/demo.md)

## Bugün ne çalışıyor

| Alan | Çalışıyor |
|---|---|
| **Destek talepleri** | Açık → İşlemde → Beklemede → Çözüldü → Kapandı. Öncelik bazlı SLA ve geri sayım, grup/kişi ataması, iç not, dosya eki, tam geçmiş, liste ve kanban görünümü, CSV dışa aktarım |
| **Otomatik yönlendirme** | Kategori, departman, anahtar kelime ve öncelik koşullarıyla gruba/kişiye/önceliğe yönlendirme; kuralı kaydetmeden deneme aracı |
| **Bilgi bankası** | Makale ve SSS, "yararlı" oyu, görüntülenme sayısı |
| **Envanter** | Donanım ve yazılım lisansı, zimmet/iade geçmişi, garanti takibi, kurulum sayısı |
| **Form ve onay motoru** | Kodsuz form tasarımcısı (12 alan tipi, kişi seçici dahil). Onaylayıcı: başvuranın yöneticisi, departman yöneticisi, rol, belirli kişi, sorumlu birim veya **formda seçilen kişi**. Onaylayıcı başvuranın kendisiyse adım kendiliğinden geçilir |
| **İzin** | Kıdeme göre hak ediş, iş günü ve resmî tatil hesabı, bakiye ve çakışma kontrolü, onayda bakiyeden düşme, ekip takvimi |
| **Avans / masraf** | Yönetilebilir tutar limitleri; limiti aşan başvuru sunucuda reddedilir |
| **Ciro** | Yalnızca açık mağazalar, nakit + kart = toplam kontrolü, aynı mağaza/gün için mükerrer engeli, ortalama sepet, 30 günlük panel ve mağaza sıralaması |
| **Vardiya** | 60 güne kadar ileri tarih, izinli güne ve aynı güne ikinci talep engeli; takas edilen kişi aynı departmandan olmalı ve **önce onun onayı** alınır |
| **Güvenlik** | Parolalar PBKDF2 (100.000 tekrar) ile özetlenir; canlıda HTTPS + HSTS, sıkı içerik güvenlik politikası (CSP), altyapı servisleri parolalı ve dışarıya kapalı. Ayrıntı: [şifreleme özeti](SECURITY.md#şifreleme-özeti) |
| **Passkey** | Parmak izi, yüz tanıma veya cihaz PIN'i ile parolasız giriş (WebAuthn). Biyometrik veri cihazdan çıkmaz; sunucu yalnızca açık anahtarı saklar |
| **Şifreli mesajlaşma** | Birebir mesajlar uçtan uca şifreli (Olm); sunucu içeriği okuyamaz. [Ayrıntı ve sınırlar](docs/guides/e2ee.md) |
| **Kişisel veri şifreleme** | Telefon, doğum tarihi ve "hakkımda" veritabanında AES-256-GCM ile şifreli. [Alan şifreleme](docs/guides/encryption.md) |
| **Hesap yaşam döngüsü** | Departman değişince departmana bağlı roller kalkar; ayrılan çalışanın açık işleri devredilir, oturumları ve cihazları kapatılır |
| **Giriş ve hesap** | Dışarıdan kayıt yok: İK talep eder → IT onaylar → geçici parola → ilk girişte zorunlu değişiklik. E-posta doğrulama kodlu iki adımlı giriş, 5 dk'da 5 hatalı denemede `429` |
| **Yetki** | 10 sistem rolü, izin matrisi; görünürlük veri sorgusunda uygulanır (talep, başvuru, dosya, doküman, zimmet) |
| **Bildirim** | Uygulama içi kayıt + SignalR ile anlık sayaç ve bildirim + SMTP e-posta. Anlık bağlantı koparsa arayüz periyodik sorguya döner |
| **İletişim** | Duyuru, etkinlik ve katılım, doğum günleri, çalışan başarıları, anonim anket, mesajlaşma, doküman, iş ilanı, nöbetçi, mağazalar, proje ve görev panosu |
| **Raporlar** | Talep, iş akışı, envanter, İK; tarih/departman/kategori/durum filtresi, CSV |
| **Genel site** | Yönetilebilir banner'lar, herkese açık haberler ve ilanlar; **gerçek** TCMB kurları, gram altın ve hava durumu. Kaynak erişilemezse değer uydurulmaz, hata gösterilir |
| **Sürümler** | Altlıkta ve kullanıcı menüsünde sürüm numarası, **Sürüm Geçmişi** sayfası; yeni sürüm yayımlanınca ekranın üstünde "Sistem güncellendi! Güncellemek ister misiniz?" şeridi (kaydedilmemiş veri korunur). [Yayınlama rehberi](docs/guides/releases.md) |
| **Arayüz** | Açık/koyu tema, komut paleti (Ctrl K), Escape ile katmanlı pencere kapatma, 375 px'e kadar duyarlı düzen |

**Henüz yok:** Ciro, Vardiya, İzin, Avans ve Masraf dışındaki 38 departman uygulaması ortak form +
onay motoruyla çalışır, kendine özel hesaplama içermez. Kurumsal dizin (LDAP/Entra ID) entegrasyonu ve
nesne depolama (S3) yoktur; dosyalar Docker biriminde tutulur. Yüklenen dosyalar ve yukarıdaki üç alan
dışındaki veriler diskte şifrelenmez; sunucu disk şifrelemesi önerilir ([SECURITY.md](SECURITY.md#şifreleme-özeti)).

## Mimari

```mermaid
flowchart LR
    B[Tarayıcı] -->|HTTPS| W[web · nginx<br/>React SPA]
    W -->|/api · /hubs| A[api · ASP.NET Core 10]
    A -->|EF Core| P[(PostgreSQL)]
    A -->|önbellek · hız sınırı| R[(Redis)]
    A -->|outbox| Q[[RabbitMQ]]
    Q --> K[worker · .NET]
    K -->|bildirim kaydı| P
    K -->|pub/sub| R
    R --> A
    A -->|SignalR| B
    K -->|SMTP| M[Mailpit / SMTP]
    A -. günlük .-> S[Seq]
    K -. günlük .-> S
```

**Bağımlılık yönü içeri doğrudur:** `Domain` hiçbir şeye bağımlı değildir, `Infrastructure` yalnızca
`Domain`'e bakar, `Api` ve `Worker` en dıştadır. Bu kural yalnızca belgede yazmaz:
[`ArchitectureTests`](backend/tests/StajDesk.Tests/ArchitectureTests.cs) kuralı çiğneyen kodda kırılır.

**Açık/kapalı iş akışı motoru:** `WorkflowService` form türünden bağımsızdır. İzin, limit, ciro ve
vardiya kuralları kendi `IFormKindHandler` sınıflarındadır; yeni tür eklemek motoru değiştirmez.

Ayrıntılar: [Mimari](docs/architecture/overview.md) · [Veri modeli](docs/architecture/data-model.md) ·
[Karar kayıtları](docs/architecture/decisions/README.md) · [API](docs/api/README.md) ·
[Güvenlik](SECURITY.md)

### Klasörler

```text
backend/
├── src/
│   ├── StajDesk.Domain/          saf iş kuralları, bağımlılığı yok
│   │   ├── Common/               Entity, DomainException, izin kodları, roller
│   │   ├── Helpdesk/  Inventory/  Organization/  Workflow/  Collaboration/
│   ├── StajDesk.Infrastructure/  EF Core, migration'lar, outbox, RabbitMQ, e-posta, seed
│   ├── StajDesk.Api/
│   │   ├── Common/               Http/ · Security/ · Caching/ · Storage/ · Realtime/ · Messaging/
│   │   └── Features/<Alan>/      <Ad>Controller.cs · <Ad>Service.cs · Contracts.cs · Validators.cs
│   └── StajDesk.Worker/          kuyruk tüketicisi, Notifications/Channels/ (uygulama içi, anlık, e-posta)
└── tests/StajDesk.Tests/         birim, iş akışı ve mimari testleri

frontend/
├── src/
│   ├── components/               ortak arayüz parçaları, düzen, form alanları
│   ├── lib/                      API istemcisi, sorgular, form şeması, anlık bağlantı
│   ├── store/                    oturum ve arayüz durumu (Zustand)
│   └── pages/                    tickets/ · workflow/ · admin/ · comms/ · inventory/ · …
└── e2e/                          Playwright uçtan uca testleri ve README ekran görüntüleri

docs/                             mimari, karar kayıtları, API, rehberler, görseller
scripts/setup-secrets.mjs         yerel gizli değerleri üretir
```

Her C# dosyasında tek bir tip bulunur; bir alanın controller'ı, servisi, sözleşmeleri ve doğrulayıcıları
aynı klasördedir.

## Neden bu teknolojiler?

- **ASP.NET Core 10 ve EF Core:** bütün kurallar sunucuda, tipli kodda ve migration'larla.
- **PostgreSQL** tek doğru kaynaktır; **Redis** yalnızca önbellek ve hız sınırı tutar.
- **RabbitMQ + outbox:** kuyruk ya da Worker kapalıyken bildirim kaybolmaz, gecikir.
- **React, TypeScript, TanStack Query:** arayüz API'nin ince bir istemcisidir.


| Katman | Teknoloji |
|---|---|
| Arayüz | React 19, TypeScript, Vite, Tailwind CSS 4, React Router, TanStack Query, Zustand, React Hook Form + Zod, Recharts |
| API | ASP.NET Core 10 (LTS), EF Core 10 (Npgsql), FluentValidation, JWT + döndürmeli yenileme jetonu, OpenAPI |
| Veri | PostgreSQL 17 · **Önbellek:** Redis 7 · **Kuyruk:** RabbitMQ 4 (outbox, dead-letter) |
| Arka plan | .NET Worker Service: uygulama içi, SignalR ve SMTP bildirim kanalları |
| Gözlem | Serilog → Seq, sağlık uçları, sistem durumu ekranı |
| Altyapı | Docker Compose, Caddy (HTTPS, canlı katman), GitHub Actions (CI + ghcr.io imajları) |

## Belgeler

| Nerede | Ne |
|---|---|
| [docs/README.md](docs/README.md) | Bütün belgelerin haritası ve nereden başlanacağı |
| [docs/features/](docs/features/) | Her alanın ne yaptığı |
| [docs/architecture/](docs/architecture/overview.md) | Bileşenler, veri modeli, karar kayıtları |
| [docs/api/](docs/api/README.md) | Uç noktalar ve yetkiler |
| [docs/security/](docs/security/review.md) | Tehdit modeli, inceleme, olay müdahalesi |
| [docs/known-issues.md](docs/known-issues.md) | Bilinen sorunlar |

## Testler

```bash
cd backend && dotnet test        # 227 xUnit: talep, iş akışı, ciro/vardiya, giriş, passkey, şifreleme, hesap yaşam döngüsü, mimari kuralları
cd frontend && npm test          # 114 Vitest: form şeması, biçimlendirme, yetki, dinamik form, ızgara yerleşimi, menü tercihi, sürüm bildirimi ve kayıtları
cd frontend && npm run e2e       # 47 Playwright: çalışan sisteme karşı uçtan uca (passkey, şifreli mesaj, yerleşim, sürüm bildirimi dahil)
```

Uçtan uca testler gerçek girişi (e-posta kodu Mailpit'ten okunur), **7 rol × 40 sayfa** taramasını,
telefon genişliğinde taşmayı, talep/izin/ciro/vardiya akışlarını, anlık bildirimi ve kaydırma
davranışını denetler. Her push'ta CI; derleme (uyarı = hata), birim ve uçtan uca testler, lint ve gizli
bilgi taraması çalıştırır; CodeQL kod güvenlik analizi yapar. Ayrıntı: [docs/guides/testing.md](docs/guides/testing.md)

## Geliştirme

```bash
node scripts/setup-secrets.mjs                              # .env + appsettings.Local.json
docker compose up -d postgres redis rabbitmq seq mailpit    # yalnızca altyapı
cd backend && dotnet run --project src/StajDesk.Api --launch-profile http   # http://localhost:5100
cd backend && dotnet run --project src/StajDesk.Worker
cd frontend && npm install && npm run dev                   # http://localhost:5173
```

Ayarlar, kurum verisini yükleme ve yedekleme: [docs/guides/](docs/README.md#rehberler)

## Docker imajları

Her sürümde GitHub Container Registry'ye gönderilir:

```bash
docker pull ghcr.io/toygarkeskin/stajdesk-api:latest
docker pull ghcr.io/toygarkeskin/stajdesk-worker:latest
docker pull ghcr.io/toygarkeskin/stajdesk-web:latest
```

## Katkı

Değişiklik yapacaklar için yol gösterici: [CONTRIBUTING.md](CONTRIBUTING.md): katman kuralları, yeni
form türü ve yeni alan nasıl eklenir, sık düşülen tuzaklar. Değişiklik geçmişi: [CHANGELOG.md](CHANGELOG.md)

## Lisans

Henüz bir lisans seçilmedi; bütün haklar yazara aittir.

## Geliştirici

**Toygar Keskin** · Devoplus staj projesi
