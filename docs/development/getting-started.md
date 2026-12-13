# Başlarken

Projeyi kendi bilgisayarınızda derleyip çalıştırmak için.

## Gerekenler

| Araç | Sürüm | Ne için |
|---|---|---|
| Docker (Compose v2) | güncel | Bütün sistem ya da yalnızca altyapı |
| Node.js | 22+ (yalnızca gizli değer üretmek için 20 de yeter) | Arayüz ve betikler |
| .NET SDK | 10 | Backend'i Docker dışında çalıştırmak ve test etmek |

## İlk kurulum

```bash
git clone https://github.com/toygarkeskin/StajDesk.git
cd StajDesk
node scripts/setup-secrets.mjs      # .env ve yerel ayar dosyalarını rastgele değerlerle üretir
docker compose up -d --build
```

Portal http://localhost:3100 adresinde açılır. Giriş kodu e-postaları http://localhost:8126 (Mailpit) adresine düşer.
Demo hesapları [README](../../README.tr.md#demo-hesapları) içindedir.

## Geliştirme döngüsü

```bash
docker compose up -d postgres redis rabbitmq seq mailpit
cd backend && dotnet run --project src/StajDesk.Api --launch-profile http   # http://localhost:5100
cd backend && dotnet run --project src/StajDesk.Worker                      # ayrı terminalde
cd frontend && npm install && npm run dev                                   # http://localhost:5173
```

## Pull request açmadan önce

[Test rehberindeki](testing.md) komutları çalıştırın; kurallar için [kodlama kuralları](coding-standards.md).

## Sorun çıkarsa

[Sorun giderme](../guides/troubleshooting.md).
