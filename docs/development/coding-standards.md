# Kodlama kuralları

## Zorlananlar (CI kırılır)

| Kural | Nasıl |
|---|---|
| Derleme uyarısı yok | `dotnet build -warnaserror` |
| Lint uyarısı yok | `oxlint --deny-warnings` |
| Katman kuralları | [`ArchitectureTests`](../../backend/tests/StajDesk.Tests/ArchitectureTests.cs) |
| Kırık belge bağlantısı yok | `node scripts/check-docs.mjs` |
| Depoda gizli değer yok | gitleaks |

## Gözle denetlenenler

- Bir C# dosyasında tek tip; dosya adı tip adıdır.
- Yetki ve görünürlük kuralı sunucuda yazılır; arayüzde gizlemek yetmez.
- Günlüğe parola, jeton, e-posta adresi ya da doğrulama kodu yazılmaz.
- Tarihler UTC saklanır; gün bazlı alanlar `DateOnly`.
- Depoya gerçek kişi, mağaza ya da kurum verisi girmez.

Nereye ne yazılacağı: [CONTRIBUTING](../../CONTRIBUTING.md).
