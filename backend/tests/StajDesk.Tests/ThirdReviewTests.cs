using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>26 Aralık 2026 incelemesinde bulunan hataların tekrarını önler.</summary>
public class ThirdReviewTests
{
    private readonly TestWorld w = new();
    private UserService Users => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), new FakeSessions(), new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);
    private CollaborationService Collaboration => new(w.Db, w.Events, new NullCache(), w.Clock);

    private async Task<int> SubmitAsync()
    {
        w.Db.Add(new FormDefinition { Key = "d", Name = "D", Module = "M", Fields = [new FormField { Key = "not", Label = "Not", Type = FieldTypes.Text }], Steps = [new WorkflowStep { Name = "Yönetici", ApproverType = ApproverType.Manager }] });
        await w.Db.SaveChangesAsync();
        return (await w.Workflow().SubmitAsync("d", new SubmitRequest([]), w.EmployeeCtx)).Id;
    }

    private async Task<User> AddAdminAsync()
    {
        var admin = new User { FirstName = "Ada", LastName = "Admin", Email = "admin@test" };
        admin.Roles.Add(new UserRole { Role = new Role { Code = RoleCodes.Admin, Name = "Admin" } });
        w.Db.Users.Add(admin);
        await w.Db.SaveChangesAsync();
        return admin;
    }

    private async Task<List<Guid>> PendingAsync(int id) => (await w.Db.FormSubmissions.AsNoTracking().FirstAsync(s => s.Id == id)).PendingApproverIds;

    // ---------------- Devir ----------------
    [Fact]
    public async Task Handover_to_the_submitter_sends_the_approval_to_the_leavers_manager()
    {
        w.Manager.ManagerId = w.OtherEmployee.Id;
        var id = await SubmitAsync();

        await Users.DeactivateAsync(w.Manager.Id, new DeactivateRequest("x", w.Employee.Id), w.AgentCtx, default);

        Assert.Equal([w.OtherEmployee.Id], await PendingAsync(id));
    }

    [Fact]
    public async Task Handover_to_the_submitter_falls_back_to_admins_when_the_leaver_has_no_manager()
    {
        var admin = await AddAdminAsync();
        var id = await SubmitAsync();

        await Users.DeactivateAsync(w.Manager.Id, new DeactivateRequest("x", w.Employee.Id), w.AgentCtx, default);

        Assert.Equal([admin.Id], await PendingAsync(id));
    }

    [Fact]
    public async Task Handover_to_the_submitter_is_refused_when_nobody_else_can_approve()
    {
        var id = await SubmitAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => Users.DeactivateAsync(w.Manager.Id, new DeactivateRequest("x", w.Employee.Id), w.AgentCtx, default));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
        Assert.Equal([w.Manager.Id], await PendingAsync(id));
    }

    [Fact]
    public async Task Department_move_does_not_hand_the_approval_to_the_submitter()
    {
        var admin = await AddAdminAsync();
        var id = await SubmitAsync();
        var handover = new AccountHandover(w.Db);

        await handover.ApplyMoverAsync(w.Manager.Id, w.Employee.Id, await handover.MoverPreviewAsync(w.Manager.Id, w.It.Id, default), default);
        await w.Db.SaveChangesAsync();

        Assert.Equal([admin.Id], await PendingAsync(id));
    }

    [Fact]
    public async Task Handover_to_someone_else_still_transfers_the_approval()
    {
        var id = await SubmitAsync();
        await Users.DeactivateAsync(w.Manager.Id, new DeactivateRequest("x", w.OtherEmployee.Id), w.AgentCtx, default);
        Assert.Equal([w.OtherEmployee.Id], await PendingAsync(id));
    }

    [Fact]
    public async Task Submitter_cannot_decide_even_if_listed_as_approver()
    {
        var id = await SubmitAsync();
        (await w.Db.FormSubmissions.FirstAsync(s => s.Id == id)).PendingApproverIds = [w.Employee.Id];
        await w.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => w.Workflow().DecideAsync(id, true, new DecisionRequest(null), w.EmployeeCtx));

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, ex.Status);
    }

    // ---------------- Etkinlik ----------------
    [Fact]
    public async Task Event_beyond_the_first_hundred_is_returned_and_listed()
    {
        w.Db.Events.AddRange(Enumerable.Range(0, 100).Select(i => new CompanyEvent { Title = $"E{i}", CreatedById = w.Manager.Id, StartsAt = TestWorld.Now.AddDays(-200 + i) }));
        await w.Db.SaveChangesAsync();

        var saved = await Collaboration.SaveEventAsync(null, new SaveEventRequest("Yeni", null, null, "Genel", TestWorld.Now.AddDays(5), null, false), w.ManagerCtx, default);

        Assert.Equal("Yeni", saved.Title);
        var list = await Collaboration.EventsAsync(w.ManagerCtx, false, default);
        Assert.Equal(100, list.Count);
        Assert.Equal(saved.Id, list[^1].Id);
    }

    // ---------------- Tarihsiz form ----------------
    [Theory]
    [InlineData(FormKinds.Revenue, true)]
    [InlineData(FormKinds.Shift, true)]
    [InlineData(FormKinds.Revenue, false)]
    [InlineData(FormKinds.Shift, false)]
    public async Task Missing_date_gives_a_clear_error(string kind, bool fieldExists)
    {
        w.Db.Stores.Add(new Store { Code = "S1", Name = "Merkez", Status = StoreStatus.Open });
        List<FormField> fields = [new() { Key = "storeName", Label = "Mağaza", Type = FieldTypes.Text }];
        if (fieldExists) fields.Add(new() { Key = "date", Label = "Tarih", Type = FieldTypes.Date, Required = false });
        w.Db.Add(new FormDefinition { Key = "t", Name = "T", Module = "M", Kind = kind, Fields = fields, Steps = [new WorkflowStep { Name = "Yönetici", ApproverType = ApproverType.Manager }] });
        await w.Db.SaveChangesAsync();
        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""{"storeName":"Merkez"}""")!;

        var ex = await Assert.ThrowsAnyAsync<AppException>(() => w.Workflow().SubmitAsync("t", new SubmitRequest(data), w.EmployeeCtx));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
        if (fieldExists) Assert.Contains("date", Assert.IsType<ValidationAppException>(ex).Errors!.Keys);
    }

    // ---------------- İç not dosyası ----------------
    private async Task<(int Ticket, Guid File)> TicketWithFileAsync(bool isInternal)
    {
        var t = await w.Tickets().CreateAsync(new("Yazıcı", "Çalışmıyor", w.Category.Id, TicketPriority.Medium, TicketType.Incident, null, null), w.EmployeeCtx);
        var file = new StoredFile { FileName = "not.pdf", ContentType = "application/pdf", Size = 1, StoragePath = "x", UploadedById = w.Agent.Id };
        w.Db.Files.Add(file);
        await w.Db.SaveChangesAsync();
        await w.Tickets().AttachAsync(t.Id, [file.Id], w.AgentCtx, default, isInternal);
        return (t.Id, file.Id);
    }

    [Fact]
    public async Task Internal_file_is_hidden_from_the_requester()
    {
        var (ticket, file) = await TicketWithFileAsync(isInternal: true);

        var seen = await w.Tickets().GetAsync(ticket, w.EmployeeCtx);
        Assert.Empty(seen.Attachments);
        Assert.DoesNotContain(seen.History, h => h.Field.StartsWith("attachment"));
        Assert.False(await w.Tickets().CanReadFileAsync(file, w.EmployeeCtx));
        Assert.Equal(0, (await w.Tickets().ListAsync(new TicketQuery(), w.EmployeeCtx)).Items.Single().AttachmentCount);

        Assert.True(Assert.Single((await w.Tickets().GetAsync(ticket, w.AgentCtx)).Attachments).IsInternal);
        Assert.True(await w.Tickets().CanReadFileAsync(file, w.AgentCtx));
    }

    [Fact]
    public async Task Public_file_stays_visible_to_the_requester_only_within_the_ticket_scope()
    {
        var (ticket, file) = await TicketWithFileAsync(isInternal: false);

        Assert.Single((await w.Tickets().GetAsync(ticket, w.EmployeeCtx)).Attachments);
        Assert.True(await w.Tickets().CanReadFileAsync(file, w.EmployeeCtx));
        Assert.False(await w.Tickets().CanReadFileAsync(file, TestWorld.Ctx(w.OtherEmployee)));
    }

    [Fact]
    public async Task Requester_cannot_add_an_internal_file()
    {
        var (ticket, _) = await TicketWithFileAsync(isInternal: false);
        var ex = await Assert.ThrowsAsync<AppException>(() => w.Tickets().AttachAsync(ticket, [], w.EmployeeCtx, default, isInternal: true));
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, ex.Status);
    }

    // ---------------- CSV ----------------
    [Fact]
    public async Task Export_uses_the_same_filters_and_scope_as_the_list()
    {
        CreateTicketRequest New(string title, TicketPriority p) => new(title, "Açıklama", w.Category.Id, p, TicketType.Incident, null, null);
        await w.Tickets().CreateAsync(New("Kritik kasa", TicketPriority.Critical), w.EmployeeCtx);
        await w.Tickets().CreateAsync(New("Sıradan istek", TicketPriority.Low), w.EmployeeCtx);
        await w.Tickets().CreateAsync(New("Başkasının kritiği", TicketPriority.Critical), TestWorld.Ctx(w.OtherEmployee));

        var csv = Encoding.UTF8.GetString(await w.Tickets().ExportAsync(new TicketQuery { Scope = "mine", Priority = TicketPriority.Critical }, w.EmployeeCtx));

        Assert.Contains("Kritik kasa", csv);
        Assert.DoesNotContain("Sıradan istek", csv);
        Assert.DoesNotContain("Başkasının", csv);
    }

    // ---------------- Mağaza ----------------
    private static SaveStoreRequest StoreReq(string code, string name, int? dept = null) => new(code, name, "Ankara", null, null, null, StoreStatus.Open, 250, dept);

    [Fact]
    public async Task New_store_can_be_created_and_used_in_a_revenue_form()
    {
        var saved = await Collaboration.SaveStoreAsync(null, StoreReq(" m001 ", " Isparta "), default);
        Assert.Equal(("M001", "Isparta"), (saved.Code, saved.Name));

        var form = new FormDefinition { Key = "c", Name = "C", Module = "M", Kind = FormKinds.Revenue, Fields = [new FormField { Key = "storeName", Label = "Mağaza", Type = FieldTypes.Text }] };
        Assert.Equal(["Isparta"], (await w.Revenue().PrepareFieldsAsync(form, default)).Single().Options);
    }

    [Theory]
    [InlineData("M001", "Başka")]
    [InlineData("M002", "ISPARTA")]
    public async Task Store_with_a_used_code_or_name_is_refused(string code, string name)
    {
        await Collaboration.SaveStoreAsync(null, StoreReq("M001", "Isparta"), default);
        var ex = await Assert.ThrowsAsync<AppException>(() => Collaboration.SaveStoreAsync(null, StoreReq(code, name), default));
        Assert.Equal(System.Net.HttpStatusCode.Conflict, ex.Status);
        Assert.Equal(1, await w.Db.Stores.CountAsync());
    }

    [Fact]
    public async Task Updating_a_store_without_a_department_keeps_the_existing_link()
    {
        var saved = await Collaboration.SaveStoreAsync(null, StoreReq("M001", "Isparta", w.Accounting.Id), default);
        var updated = await Collaboration.SaveStoreAsync(saved.Id, StoreReq("M001", "Isparta"), default);
        Assert.Equal(w.Accounting.Id, updated.Department!.Id);
    }

    // ---------------- Anket ve rol ----------------
    [Fact]
    public async Task Answered_survey_can_be_closed_but_its_options_and_anonymity_are_locked()
    {
        var editor = TestWorld.Ctx(w.Manager, Permissions.SurveysManage);
        SaveSurveyRequest Req(bool anonymous, bool active, params string[] options) =>
            new("Anket", null, anonymous, active, null, [new SurveyQuestion { Id = "q1", Text = "Soru", Type = "single", Options = [.. options], Required = true }]);
        var s = await Collaboration.SaveSurveyAsync(null, Req(true, true, "A", "B"), editor, default);
        await Collaboration.RespondAsync(s.Id, new SurveyAnswerRequest(JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""{"q1":"A"}""")!), w.EmployeeCtx, default);

        await Assert.ThrowsAsync<AppException>(() => Collaboration.SaveSurveyAsync(s.Id, Req(true, true, "B", "C"), editor, default));
        await Assert.ThrowsAsync<AppException>(() => Collaboration.SaveSurveyAsync(s.Id, Req(false, true, "A", "B"), editor, default));
        var closed = await Collaboration.SaveSurveyAsync(s.Id, Req(true, false, "A", "B"), editor, default);

        Assert.False(closed.IsPublished);
        Assert.Equal(1, closed.ResponseCount);
    }

    [Fact]
    public async Task Role_used_by_a_form_cannot_be_deleted()
    {
        var role = new Role { Code = "BOLGE", Name = "Bölge" };
        w.Db.Roles.Add(role);
        var form = new FormDefinition { Key = "r", Name = "R", Module = "M", Steps = [new WorkflowStep { Name = "Bölge", ApproverType = ApproverType.Role, RoleCode = "BOLGE" }] };
        w.Db.Add(form);
        await w.Db.SaveChangesAsync();
        var svc = new OrganizationService(w.Db, new NullCache(), new FakeSessions(), w.Clock);

        await Assert.ThrowsAsync<AppException>(() => svc.DeleteRoleAsync(role.Id, default));

        form.Steps = [];
        await w.Db.SaveChangesAsync();
        await svc.DeleteRoleAsync(role.Id, default);
        Assert.False(await w.Db.Roles.AnyAsync(r => r.Code == "BOLGE"));
    }

    // ---------------- Denetim kayıtları ----------------
    [Fact]
    public async Task Audit_date_filter_covers_whole_days_in_turkish_time()
    {
        // Türkiye'de 27 Aralık, UTC olarak 26 Aralık 21:00 ile 27 Aralık 21:00 arasıdır
        void Add(string id, DateTime at) => w.Db.AuditLogs.Add(new AuditLog { Action = "Login", EntityType = "Gün", EntityId = id, CreatedAt = at });
        Add("önceki gün", new DateTime(2026, 12, 26, 20, 59, 59, DateTimeKind.Utc));
        Add("ilk an", new DateTime(2026, 12, 26, 21, 0, 0, DateTimeKind.Utc));
        Add("son an", new DateTime(2026, 12, 27, 20, 59, 59, DateTimeKind.Utc));
        Add("ertesi gün", new DateTime(2026, 12, 27, 21, 0, 0, DateTimeKind.Utc));
        await w.Db.SaveChangesAsync();

        async Task<List<string?>> ListAsync(DateOnly? from, DateOnly? to)
        {
            var result = Assert.IsType<OkObjectResult>(await new AuditController(w.Db).List(new AuditQuery { EntityType = "Gün", From = from, To = to }, default));
            return Assert.IsType<ApiResponse<PagedResult<AuditLogDto>>>(result.Value).Data!.Items.Select(a => a.EntityId).Order().ToList();
        }
        var day = new DateOnly(2026, 12, 27);

        Assert.Equal(["ilk an", "son an"], await ListAsync(day, day));
        Assert.Equal(3, (await ListAsync(null, day)).Count);
        Assert.Equal(4, (await ListAsync(null, DateOnly.MaxValue)).Count);
    }
}
