using System.Text.Json;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>İkinci derin incelemenin bulguları: CSV formülü, önbellek öneki, anket girdileri, kod benzersizliği.</summary>
public class SecondReviewTests
{
    // ---------------------------------------------------------------- CSV formül enjeksiyonu
    [Theory]
    [InlineData("=HYPERLINK(\"http://x\",\"t\")", "\"'=HYPERLINK(\"\"http://x\"\",\"\"t\"\")\"")]
    [InlineData("+90 532", "\"'+90 532\"")]
    [InlineData("-5 derece", "\"'-5 derece\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("Yazıcı arızası", "\"Yazıcı arızası\"")]
    [InlineData("", "\"\"")]
    [InlineData(null, "\"\"")]
    public void Csv_hucresi_formul_olarak_calismaz(string? input, string expected) =>
        Assert.Equal(expected, ReportService.Esc(input));

    // ---------------------------------------------------------------- önbellek öneki
    private sealed class RecordingCache : ICacheService
    {
        public List<string> Removed { get; } = [];
        public Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, Func<T, TimeSpan> ttl) => factory();
        public Task RemoveAsync(params string[] keys) => Task.CompletedTask;
        public Task<long> RemoveByPrefixAsync(string prefix) { Removed.Add(prefix); return Task.FromResult(1L); }
        public Task<IReadOnlyList<(string Key, TimeSpan? Ttl)>> ListAsync(string prefix) => Task.FromResult<IReadOnlyList<(string, TimeSpan?)>>([]);
    }

    [Theory]
    [InlineData("stajdesk:ratelimit")]
    [InlineData("stajdesk:ratelimit:login:")]
    [InlineData("stajdesk:r")]
    [InlineData("stajdesk:rate")]
    [InlineData("stajdesk:ratelim")]
    public async Task Hiz_siniri_sayaclarini_silen_onekler_reddedilir(string prefix)
    {
        var cache = new RecordingCache();
        var svc = new SystemService(null!, null!, null!, cache, null!, null!);

        await Assert.ThrowsAsync<AppException>(() => svc.ClearCacheAsync(prefix));
        Assert.Empty(cache.Removed);
    }

    [Theory]
    [InlineData("stajdesk:public:")]
    [InlineData("stajdesk:stats:")]
    [InlineData("stajdesk:lookup:departments")]
    public async Task Normal_onbellek_onekleri_temizlenebilir(string prefix)
    {
        var cache = new RecordingCache();
        var svc = new SystemService(null!, null!, null!, cache, null!, null!);

        await svc.ClearCacheAsync(prefix);

        Assert.Equal([prefix], cache.Removed);
    }

    [Fact]
    public async Task Tum_onbellek_temizlenince_hiz_siniri_sayaclarina_dokunulmaz()
    {
        var cache = new RecordingCache();
        var svc = new SystemService(null!, null!, null!, cache, null!, null!);

        await svc.ClearCacheAsync(null);

        Assert.DoesNotContain(cache.Removed, p => p.Contains("ratelimit"));
        Assert.NotEmpty(cache.Removed);
    }

    // ---------------------------------------------------------------- anket
    private static CollaborationService Collab(TestWorld w) => new(w.Db, w.Events, new NullCache(), w.Clock);

    private static async Task<Survey> SurveyAsync(TestWorld w, bool active = true)
    {
        var s = new Survey
        {
            Title = "Memnuniyet", IsActive = active, CreatedById = w.Manager.Id,
            Questions =
            [
                new SurveyQuestion { Id = "q1", Text = "Puan", Type = "rating", Required = true },
                new SurveyQuestion { Id = "q2", Text = "Seçim", Type = "single", Options = ["A", "B"], Required = true },
                new SurveyQuestion { Id = "q3", Text = "Çoklu", Type = "multi", Options = ["A", "B"], Required = true },
                new SurveyQuestion { Id = "q4", Text = "Yorum", Type = "text", Required = true },
            ],
        };
        w.Db.Surveys.Add(s);
        await w.Db.SaveChangesAsync();
        return s;
    }

    private static SurveyAnswerRequest Answers(string json) =>
        new(JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!);

    [Theory]
    [InlineData("""{"q1":3.5,"q2":"A","q3":["A"],"q4":"iyi"}""")]       // ondalık puan
    [InlineData("""{"q1":3,"q2":5,"q3":["A"],"q4":"iyi"}""")]           // seçime sayı
    [InlineData("""{"q1":3,"q2":"A","q3":"A","q4":"iyi"}""")]           // çoklu seçime metin
    [InlineData("""{"q1":3,"q2":"A","q3":[1,2],"q4":"iyi"}""")]         // çoklu seçimde sayılar
    [InlineData("""{"q1":3,"q2":"A","q3":["A"],"q4":42}""")]            // metne sayı
    [InlineData("""{"q1":"3","q2":"A","q3":["A"],"q4":"iyi"}""")]       // puana metin
    public async Task Hatali_tipte_anket_yaniti_500_degil_dogrulama_hatasi_verir(string json)
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w);

        await Assert.ThrowsAsync<ValidationAppException>(() => Collab(w).RespondAsync(s.Id, Answers(json), w.EmployeeCtx, default));
        Assert.Empty(w.Db.SurveyResponses);
    }

    [Fact]
    public async Task Gecerli_anket_yaniti_kaydedilir()
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w);

        await Collab(w).RespondAsync(s.Id, Answers("""{"q1":4,"q2":"B","q3":["A","B"],"q4":"iyi"}"""), w.EmployeeCtx, default);

        Assert.Single(w.Db.SurveyResponses);
    }

    [Fact]
    public async Task Pasif_anketi_yonetici_olmayan_kimlikle_acamaz_yonetici_acar()
    {
        var w = new TestWorld();
        var s = await SurveyAsync(w, active: false);
        var manager = new UserContext(w.Manager.Id, "Y", w.Accounting.Id, new HashSet<string>(), new HashSet<string> { Permissions.SurveysManage });

        await Assert.ThrowsAsync<AppException>(() => Collab(w).SurveyAsync(s.Id, w.EmployeeCtx, default));
        Assert.Equal(s.Id, (await Collab(w).SurveyAsync(s.Id, manager, default)).Id);
    }

    // ---------------------------------------------------------------- proje kodu benzersizliği
    [Fact]
    public async Task Proje_kodu_buyuk_kucuk_harf_fark_etmeksizin_cakisma_olarak_bildirilir()
    {
        var w = new TestWorld();
        var svc = Collab(w);
        await svc.SaveProjectAsync(null, new SaveProjectRequest("prj-1", "Birinci", null, null, w.Manager.Id, ProjectStatus.Active, null, null), default);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            svc.SaveProjectAsync(null, new SaveProjectRequest(" PRJ-1 ", "İkinci", null, null, w.Manager.Id, ProjectStatus.Active, null, null), default));

        Assert.Equal(System.Net.HttpStatusCode.Conflict, ex.Status);
    }
}
