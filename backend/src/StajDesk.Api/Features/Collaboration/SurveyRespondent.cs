using Microsoft.EntityFrameworkCore;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Security;
using StajDesk.Infrastructure.Seed;

namespace StajDesk.Api.Features;

/// <summary>
/// Anket yanıtlayan kimliği ("bu kişi bu ankete yanıt verdi mi"). Eskiden anahtarsız SHA-256 idi: veritabanını okuyan biri
/// her çalışan için aynı özeti hesaplayıp anonim yanıtı kişiye bağlayabilirdi. Artık gizli anahtarlı (HMAC) özet kullanılır.
/// </summary>
public static class SurveyRespondent
{
    private const string Context = "survey-respondent";

    private static string Plain(Guid userId, int surveyId) => $"{userId}:survey{surveyId}";

    /// <summary>Yeni yanıt kaydedilirken yazılan özet.</summary>
    public static string Current(Guid userId, int surveyId) => FieldCryptoProvider.Current.BlindIndex(Plain(userId, surveyId), Context);

    /// <summary>Sorgularda eşleşecek tüm özetler: şimdiki ve eski anahtar sürümlerinin özetleri ile eski (anahtarsız) biçim.</summary>
    public static List<string> Known(Guid userId, int surveyId)
    {
        var list = FieldCryptoProvider.Current.BlindIndexAllVersions(Plain(userId, surveyId), Context).ToList();
        list.Add(Legacy(userId, surveyId));
        return list;
    }

    public static string Legacy(Guid userId, int surveyId) => DbSeeder.Hash(Plain(userId, surveyId));

    /// <summary>
    /// Eski biçimdeki kayıtları anahtarlı biçime çevirir (açılışta, tekrar çalıştırılması zararsız). Kullanıcısı artık olmayan
    /// kayıtlar bağlanamayacağı için olduğu gibi kalır. Dönüş: çevrilen kayıt sayısı.
    /// </summary>
    public static async Task<int> UpgradeLegacyAsync(AppDbContext db, CancellationToken ct = default)
    {
        var old = await db.SurveyResponses.Where(r => !r.RespondentHash.Contains(":")).ToListAsync(ct);
        if (old.Count == 0) return 0;
        var userIds = await db.Users.Select(u => u.Id).ToListAsync(ct);
        var upgraded = 0;
        foreach (var bySurvey in old.GroupBy(r => r.SurveyId))
        {
            var owners = userIds.ToDictionary(u => Legacy(u, bySurvey.Key));
            foreach (var r in bySurvey)
            {
                if (!owners.TryGetValue(r.RespondentHash, out var userId)) continue;
                r.RespondentHash = Current(userId, bySurvey.Key);
                upgraded++;
            }
        }
        if (upgraded > 0) await db.SaveChangesAsync(ct);
        return upgraded;
    }
}
