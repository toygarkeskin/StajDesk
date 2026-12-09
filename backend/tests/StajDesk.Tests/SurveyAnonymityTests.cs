using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Anket yanıtlayan kimliği gizli anahtarlı: veritabanını okuyan biri anonim yanıtı kişiye bağlayamaz.</summary>
public class SurveyAnonymityTests
{
    private static CollaborationService Collab(TestWorld w) => new(w.Db, w.Events, new NullCache(), w.Clock);

    private static async Task<Survey> SurveyAsync(TestWorld w)
    {
        var s = new Survey
        {
            Title = "Anonim", IsAnonymous = true, CreatedById = w.Manager.Id,
            Questions = [new SurveyQuestion { Id = "q1", Text = "Puan", Type = "rating", Required = true }],
        };
        w.Db.Surveys.Add(s);
        await w.Db.SaveChangesAsync();
        return s;
    }

    private static SurveyAnswerRequest Answer(int n) =>
        new(JsonSerializer.Deserialize<Dictionary<string, JsonElement>>($$"""{"q1":{{n}}}""")!);

    [Fact]
    public async Task Yeni_yanit_anahtarsiz_ozetle_eslestirilemez()
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w);

        await Collab(w).RespondAsync(s.Id, Answer(5), w.EmployeeCtx, default);

        var stored = await w.Db.SurveyResponses.AsNoTracking().SingleAsync();
        Assert.Null(stored.UserId);
        Assert.NotEqual(SurveyRespondent.Legacy(w.Employee.Id, s.Id), stored.RespondentHash); // eski SHA-256 ile bulunamaz
        Assert.StartsWith("v", stored.RespondentHash);
        Assert.Equal(SurveyRespondent.Current(w.Employee.Id, s.Id), stored.RespondentHash);
    }

    [Fact]
    public async Task Ayni_kisi_ikinci_kez_yanitlayamaz_baska_kisi_yanitlayabilir()
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w);
        var svc = Collab(w);

        await svc.RespondAsync(s.Id, Answer(4), w.EmployeeCtx, default);
        var ex = await Assert.ThrowsAsync<AppException>(() => svc.RespondAsync(s.Id, Answer(1), w.EmployeeCtx, default));
        await svc.RespondAsync(s.Id, Answer(3), TestWorld.Ctx(w.OtherEmployee), default);

        Assert.Equal(System.Net.HttpStatusCode.Conflict, ex.Status);
        Assert.Equal(2, await w.Db.SurveyResponses.CountAsync());
    }

    [Fact]
    public async Task Eski_biçimdeki_yanit_hala_tekrar_yanitlamayi_engeller_ve_listede_yanitlandi_gorunur()
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w);
        w.Db.SurveyResponses.Add(new SurveyResponse { SurveyId = s.Id, RespondentHash = SurveyRespondent.Legacy(w.Employee.Id, s.Id), Answers = """{"q1":5}""" });
        await w.Db.SaveChangesAsync();
        var svc = Collab(w);

        await Assert.ThrowsAsync<AppException>(() => svc.RespondAsync(s.Id, Answer(2), w.EmployeeCtx, default));
        Assert.True((await svc.SurveysAsync(w.EmployeeCtx, default)).Single().HasResponded);
        Assert.False((await svc.SurveysAsync(TestWorld.Ctx(w.OtherEmployee), default)).Single().HasResponded);
    }

    [Fact]
    public async Task Acilista_eski_ozetler_anahtarli_bicime_cevrilir_ve_islem_tekrarlanabilir()
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w);
        var gone = Guid.NewGuid(); // artık var olmayan kullanıcının kaydı bağlanamaz, olduğu gibi kalır
        w.Db.SurveyResponses.AddRange(
            new SurveyResponse { SurveyId = s.Id, RespondentHash = SurveyRespondent.Legacy(w.Employee.Id, s.Id), Answers = """{"q1":5}""" },
            new SurveyResponse { SurveyId = s.Id, RespondentHash = SurveyRespondent.Legacy(w.OtherEmployee.Id, s.Id), Answers = """{"q1":2}""" },
            new SurveyResponse { SurveyId = s.Id, RespondentHash = SurveyRespondent.Legacy(gone, s.Id), Answers = """{"q1":3}""" });
        await w.Db.SaveChangesAsync();

        Assert.Equal(2, await SurveyRespondent.UpgradeLegacyAsync(w.Db));
        Assert.Equal(0, await SurveyRespondent.UpgradeLegacyAsync(w.Db)); // ikinci çalıştırma zararsız

        var hashes = await w.Db.SurveyResponses.AsNoTracking().Select(r => r.RespondentHash).ToListAsync();
        Assert.Contains(SurveyRespondent.Current(w.Employee.Id, s.Id), hashes);
        Assert.Contains(SurveyRespondent.Current(w.OtherEmployee.Id, s.Id), hashes);
        Assert.DoesNotContain(SurveyRespondent.Legacy(w.Employee.Id, s.Id), hashes);
        Assert.Contains(SurveyRespondent.Legacy(gone, s.Id), hashes);
        // çevrildikten sonra da tekrar yanıtlama engellenir
        await Assert.ThrowsAsync<AppException>(() => Collab(w).RespondAsync(s.Id, Answer(1), w.EmployeeCtx, default));
    }

    [Fact]
    public void Anahtar_dondurulunca_eski_surumle_yazilmis_ozet_de_taninir()
    {
        var v1 = new StajDesk.Infrastructure.Security.FieldCrypto(new Dictionary<int, byte[]> { [1] = Enumerable.Repeat((byte)1, 32).ToArray() }, 1);
        var v12 = new StajDesk.Infrastructure.Security.FieldCrypto(new Dictionary<int, byte[]> { [1] = Enumerable.Repeat((byte)1, 32).ToArray(), [2] = Enumerable.Repeat((byte)2, 32).ToArray() }, 2);

        var oldHash = v1.BlindIndex("x:survey1", "survey-respondent");
        var all = v12.BlindIndexAllVersions("x:survey1", "survey-respondent").ToList();

        Assert.Contains(oldHash, all);
        Assert.Equal(2, all.Count);
        Assert.NotEqual(v12.BlindIndex("x:survey1", "survey-respondent"), oldHash);
    }
}
