using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

public class SubmissionFixTests
{
    private readonly TestWorld w = new();

    private async Task<FormDefinition> Form(int? ownerDepartmentId, params WorkflowStep[] steps)
    {
        var f = new FormDefinition
        {
            Key = "deneme", Name = "Deneme", Module = "M", OwnerDepartmentId = ownerDepartmentId,
            Fields = [new FormField { Key = "not", Label = "Not", Type = FieldTypes.Text }], Steps = [.. steps],
        };
        w.Db.Add(f);
        await w.Db.SaveChangesAsync();
        return f;
    }

    [Fact]
    public async Task Onay_beklerken_adimlar_silinirse_onaylayici_yine_karar_verebilir()
    {
        var form = await Form(null, new WorkflowStep { Name = "Yönetici", ApproverType = ApproverType.Manager });
        var submitted = await w.Workflow().SubmitAsync("deneme", new SubmitRequest(new()), w.EmployeeCtx);
        form.Steps = [];
        await w.Db.SaveChangesAsync();

        var result = await w.Workflow().DecideAsync(submitted.Id, true, new DecisionRequest(null), w.ManagerCtx);

        Assert.Equal(SubmissionStatus.Approved, result.Status);
    }

    [Fact]
    public async Task Basvuruyu_goremeyen_departman_calisani_tamamlayamaz_ve_hicbir_sey_kaydedilmez()
    {
        await Form(w.It.Id, new WorkflowStep { Name = "Yönetici", ApproverType = ApproverType.Manager });
        var submitted = await w.Workflow().SubmitAsync("deneme", new SubmitRequest(new()), w.EmployeeCtx);
        await w.Workflow().DecideAsync(submitted.Id, true, new DecisionRequest(null), w.ManagerCtx);

        var ex = await Assert.ThrowsAsync<AppException>(() => w.Workflow().CompleteAsync(submitted.Id, new DecisionRequest(null), TestWorld.Ctx(w.OtherEmployee), default));

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, ex.Status);
        Assert.Equal(SubmissionStatus.Approved, (await w.Db.FormSubmissions.AsNoTracking().SingleAsync()).Status);
    }
}

public class SurveyEditFixTests
{
    private readonly TestWorld w = new();
    private CollaborationService Svc => new(w.Db, w.Events, new NullCache(), w.Clock);

    private static SaveSurveyRequest Req(params SurveyQuestion[] q) => new("Anket", null, true, true, null, [.. q]);
    private static SurveyQuestion Q(string id, string type) => new() { Id = id, Text = "Soru", Type = type };

    [Fact]
    public async Task Ayni_kimlikli_sorular_ayri_kimlik_alir()
    {
        var s = await Svc.SaveSurveyAsync(null, Req(Q("q2", "text"), Q("q2", "text")), w.EmployeeCtx, default);
        var saved = await w.Db.Surveys.AsNoTracking().SingleAsync(x => x.Id == s.Id);
        Assert.Equal(2, saved.Questions.Select(q => q.Id).Distinct().Count());
    }

    [Fact]
    public async Task Yanit_alinmis_ankette_soru_tipi_degistirilemez()
    {
        var s = await Svc.SaveSurveyAsync(null, Req(Q("q1", "text")), w.EmployeeCtx, default);
        w.Db.SurveyResponses.Add(new SurveyResponse { SurveyId = s.Id, RespondentHash = "x", Answers = "{\"q1\":\"metin\"}" });
        await w.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => Svc.SaveSurveyAsync(s.Id, Req(Q("q1", "rating")), w.EmployeeCtx, default));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
    }
}
