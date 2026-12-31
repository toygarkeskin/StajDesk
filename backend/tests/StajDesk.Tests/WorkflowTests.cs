using System.Text.Json;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Tests;

public class DomainRuleTests
{
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, false)]
    [InlineData(TicketStatus.Pending, TicketStatus.Closed, false)]
    public void Ticket_transitions_follow_lifecycle(TicketStatus from, TicketStatus to, bool expected) =>
        Assert.Equal(expected, TicketRules.CanTransition(from, to));

    [Fact]
    public void Working_days_skip_weekends_and_public_holidays()
    {
        // 26-30 Ekim 2026: 29 Ekim Cumhuriyet Bayramı (Perşembe) → 4 iş günü
        Assert.Equal(4, LeaveRules.WorkingDays(new DateOnly(2026, 10, 26), new DateOnly(2026, 10, 30)));
        // Cumartesi-Pazar
        Assert.Equal(0, LeaveRules.WorkingDays(new DateOnly(2026, 11, 14), new DateOnly(2026, 11, 15)));
    }

    [Theory]
    [InlineData(-200, 0)]
    [InlineData(-400, 14)]
    [InlineData(-6 * 365, 20)]
    [InlineData(-16 * 365, 26)]
    public void Annual_entitlement_depends_on_seniority(int daysAgo, int expected)
    {
        var today = new DateOnly(2026, 11, 16);
        Assert.Equal(expected, LeaveRules.AnnualEntitlement(today.AddDays(daysAgo), today));
    }

    [Fact]
    public void Routing_rule_matches_keyword_case_insensitively()
    {
        var rule = new RoutingRule { Name = "VPN", Keyword = "vpn", MinPriority = TicketPriority.Medium };
        Assert.True(rule.Matches(1, null, "VPN kopuyor", "", TicketPriority.High));
        Assert.False(rule.Matches(1, null, "VPN kopuyor", "", TicketPriority.Low));
        Assert.False(rule.Matches(1, null, "Yazıcı", "toner", TicketPriority.High));
    }

    [Fact]
    public void Password_policy_requires_length_upper_lower_digit()
    {
        Assert.False(PasswordPolicy.IsValid("kisa1A"));
        Assert.False(PasswordPolicy.IsValid("tamamenkucuk123"));
        Assert.True(PasswordPolicy.IsValid("Guclu.Parola2026"));
        Assert.True(PasswordPolicy.IsValid(PasswordPolicy.Generate()));
    }
}

public class WorkflowServiceTests
{
    private static Dictionary<string, JsonElement> Data(object o) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

    private static FormDefinition LeaveForm(TestWorld w) => new()
    {
        Key = "leave", Name = "İzin", Module = "İK", Kind = FormKinds.Leave, OwnerDepartment = w.It,
        Fields =
        [
            new FormField { Key = "leaveType", Label = "İzin türü", Type = FieldTypes.Select, Required = true, Options = ["Yıllık İzin", "Mazeret İzni"] },
            new FormField { Key = "startDate", Label = "Başlangıç", Type = FieldTypes.Date, Required = true },
            new FormField { Key = "endDate", Label = "Bitiş", Type = FieldTypes.Date, Required = true },
        ],
        Steps = [new WorkflowStep { Name = "Yönetici Onayı", ApproverType = ApproverType.Manager }],
    };

    [Fact]
    public async Task Leave_calendar_hides_the_leave_type_from_colleagues()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w));
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = 14 });
        await w.Db.SaveChangesAsync();
        await w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Mazeret İzni", startDate = "2026-11-23", endDate = "2026-11-24" })), w.EmployeeCtx);

        async Task<string> SeenBy(UserContext viewer) =>
            Assert.Single(await w.Leave().LeaveCalendarAsync(viewer, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), default)).LeaveType;

        var colleague = new UserContext(Guid.NewGuid(), "İş arkadaşı", w.Employee.DepartmentId, new HashSet<string>(), new HashSet<string>());
        var hr = colleague with { Roles = new HashSet<string> { RoleCodes.Hr } };

        Assert.Equal("İzinli", await SeenBy(colleague));
        Assert.Equal("Mazeret İzni", await SeenBy(w.EmployeeCtx));
        Assert.Equal("Mazeret İzni", await SeenBy(TestWorld.Ctx(w.Manager)));
        Assert.Equal("Mazeret İzni", await SeenBy(hr));
    }

    [Fact]
    public async Task Leave_is_routed_to_manager_and_deducted_from_balance_after_approval()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w));
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = 14 });
        await w.Db.SaveChangesAsync();
        var svc = w.Workflow();

        var s = await svc.SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Yıllık İzin", startDate = "2026-11-23", endDate = "2026-11-27" })), w.EmployeeCtx);
        Assert.Equal(SubmissionStatus.Pending, s.Status);
        Assert.Contains("5 iş günü", s.Summary);
        Assert.Equal(w.Manager.Id, Assert.Single(s.Steps[0].Approvers).Id);

        s = await svc.DecideAsync(s.Id, true, new DecisionRequest("Uygundur"), TestWorld.Ctx(w.Manager));
        Assert.Equal(SubmissionStatus.Approved, s.Status);
        Assert.Equal(5, (await w.Leave().MyLeaveAsync(w.Employee.Id, default)).Used);
    }

    [Fact]
    public async Task Leave_exceeding_balance_is_rejected()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w));
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = 2 });
        await w.Db.SaveChangesAsync();
        var ex = await Assert.ThrowsAsync<AppException>(() => w.Workflow().SubmitAsync("leave",
            new SubmitRequest(Data(new { leaveType = "Yıllık İzin", startDate = "2026-11-23", endDate = "2026-11-27" })), w.EmployeeCtx));
        Assert.Contains("bakiyeniz yetersiz", ex.Message);
    }

    [Fact]
    public async Task Required_fields_are_validated_on_server()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w));
        await w.Db.SaveChangesAsync();
        var ex = await Assert.ThrowsAsync<ValidationAppException>(() => w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Uydurma" })), w.EmployeeCtx));
        Assert.Contains("leaveType", ex.Errors.Keys);
        Assert.Contains("startDate", ex.Errors.Keys);
    }

    [Fact]
    public async Task Only_pending_approver_can_decide()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w));
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = 14 });
        await w.Db.SaveChangesAsync();
        var s = await w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Mazeret İzni", startDate = "2026-11-23", endDate = "2026-11-23" })), w.EmployeeCtx);
        await Assert.ThrowsAsync<AppException>(() => w.Workflow().DecideAsync(s.Id, true, new DecisionRequest(null), TestWorld.Ctx(w.Agent)));
    }

    [Fact]
    public async Task Step_is_skipped_when_approver_is_the_submitter_and_someone_else_approved()
    {
        var w = new TestWorld();
        w.Manager.ManagerId = w.OtherEmployee.Id;
        await AddFormAsync(w, Step(ApproverType.Manager), Step(ApproverType.ResponsibleDepartment));

        var s = await w.Workflow().SubmitAsync("self", new SubmitRequest([]), w.ManagerCtx);
        Assert.Equal(w.OtherEmployee.Id, Assert.Single(s.Steps[0].Approvers).Id);

        s = await w.Workflow().DecideAsync(s.Id, true, new DecisionRequest(null), TestWorld.Ctx(w.OtherEmployee));
        Assert.Equal(SubmissionStatus.Approved, s.Status);
        Assert.Equal("skipped", s.Steps[1].State);
    }

    [Fact]
    public async Task First_step_is_skipped_when_a_later_step_has_an_approver()
    {
        var w = new TestWorld();
        await AddFormAsync(w, Step(ApproverType.ResponsibleDepartment), new WorkflowStep { Name = "BT", ApproverType = ApproverType.User, UserId = w.Agent.Id });

        var s = await w.Workflow().SubmitAsync("self", new SubmitRequest([]), w.ManagerCtx);

        Assert.Equal("skipped", s.Steps[0].State);
        Assert.Equal(w.Agent.Id, Assert.Single(s.Steps[1].Approvers).Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Own_submission_goes_to_own_manager_or_admins_instead_of_being_auto_approved(bool hasManager)
    {
        var w = new TestWorld();
        var admin = await AddAdminAsync(w);
        w.Manager.ManagerId = hasManager ? w.OtherEmployee.Id : null;
        await AddFormAsync(w, Step(ApproverType.ResponsibleDepartment));
        var expected = hasManager ? w.OtherEmployee : admin;

        var s = await w.Workflow().SubmitAsync("self", new SubmitRequest([]), w.ManagerCtx);
        Assert.Equal(SubmissionStatus.Pending, s.Status);
        Assert.Equal("current", s.Steps[0].State);
        Assert.Equal(expected.Id, Assert.Single(s.Steps[0].Approvers).Id);
        await Assert.ThrowsAsync<AppException>(() => w.Workflow().DecideAsync(s.Id, true, new DecisionRequest(null), w.ManagerCtx));

        s = await w.Workflow().DecideAsync(s.Id, true, new DecisionRequest(null), TestWorld.Ctx(expected));
        Assert.Equal(SubmissionStatus.Approved, s.Status);
    }

    [Fact]
    public async Task Submission_is_refused_when_nobody_else_can_approve()
    {
        var w = new TestWorld();
        w.Manager.ManagerId = null;
        await AddFormAsync(w, Step(ApproverType.ResponsibleDepartment));

        var ex = await Assert.ThrowsAsync<AppException>(() => w.Workflow().SubmitAsync("self", new SubmitRequest([]), w.ManagerCtx));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
        Assert.DoesNotContain(w.Events.Events, e => e is WorkflowEvent { Kind: "approved" });
    }

    [Fact]
    public async Task Approval_by_the_person_picked_in_the_form_does_not_replace_the_mandatory_step()
    {
        var w = new TestWorld();
        var admin = await AddAdminAsync(w);
        w.Manager.ManagerId = null;
        await AddFormAsync(w, new WorkflowStep { Name = "Seçilen kişi", ApproverType = ApproverType.FieldUser, FieldKey = "kisi" }, Step(ApproverType.ResponsibleDepartment));

        var s = await w.Workflow().SubmitAsync("self", new SubmitRequest(Data(new { kisi = w.OtherEmployee.Id })), w.ManagerCtx);
        Assert.Equal(w.OtherEmployee.Id, Assert.Single(s.Steps[0].Approvers).Id);
        await w.Workflow().DecideAsync(s.Id, true, new DecisionRequest(null), TestWorld.Ctx(w.OtherEmployee));

        s = await w.Workflow().DetailAsync(s.Id, w.ManagerCtx);
        Assert.Equal(SubmissionStatus.Pending, s.Status);
        Assert.Equal(admin.Id, Assert.Single(s.Steps[1].Approvers).Id);
    }

    [Fact]
    public async Task Earlier_approval_is_read_from_the_database_in_a_new_request()
    {
        var w = new TestWorld();
        w.Manager.ManagerId = w.OtherEmployee.Id;
        await AddFormAsync(w, Step(ApproverType.Manager), new WorkflowStep { Name = "Seçilen kişi", ApproverType = ApproverType.FieldUser, FieldKey = "kisi" }, Step(ApproverType.ResponsibleDepartment));
        var id = (await w.Workflow().SubmitAsync("self", new SubmitRequest(Data(new { kisi = w.Agent.Id })), w.ManagerCtx)).Id;
        await w.Workflow().DecideAsync(id, true, new DecisionRequest(null), TestWorld.Ctx(w.OtherEmployee));
        w.Db.ChangeTracker.Clear();

        var s = await w.Workflow().DecideAsync(id, true, new DecisionRequest(null), TestWorld.Ctx(w.Agent));

        Assert.Equal(SubmissionStatus.Approved, s.Status);
    }

    [Fact]
    public async Task Form_defined_without_steps_is_still_approved_immediately()
    {
        var w = new TestWorld();
        await AddFormAsync(w);
        Assert.Equal(SubmissionStatus.Approved, (await w.Workflow().SubmitAsync("self", new SubmitRequest([]), w.ManagerCtx)).Status);
    }

    private static WorkflowStep Step(ApproverType type) => new() { Name = type.ToString(), ApproverType = type };

    /// <summary>Sahibi Muhasebe olan form: Muhasebe müdürü (Mira) başvurursa sorumlu birim adımının onaycısı kendisidir.</summary>
    private static async Task AddFormAsync(TestWorld w, params WorkflowStep[] steps)
    {
        w.Db.FormDefinitions.Add(new FormDefinition
        {
            Key = "self", Name = "Deneme", Module = "M", OwnerDepartment = w.Accounting, Steps = [.. steps],
            Fields = [new FormField { Key = "kisi", Label = "Kişi", Type = FieldTypes.User }],
        });
        await w.Db.SaveChangesAsync();
    }

    private static async Task<User> AddAdminAsync(TestWorld w)
    {
        var admin = new User { FirstName = "Ada", LastName = "Admin", Email = "admin@test" };
        admin.Roles.Add(new UserRole { Role = new Role { Code = RoleCodes.Admin, Name = "Admin" } });
        w.Db.Users.Add(admin);
        await w.Db.SaveChangesAsync();
        return admin;
    }
}
