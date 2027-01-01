using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Tests;

/// <summary>2 Ocak 2027 incelemesinde bulunan hataların testleri.</summary>
public class FullReviewTests
{
    private sealed class Actor(Guid id) : ICurrentUser
    {
        public Guid? UserId => id;
        public string? UserName => "Silen Kişi";
        public string? IpAddress => null;
        public bool IsReadOnly => false;
    }

    // ---------------------------------------------------------------- parola değişirken passkey
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task Parola_degisirken_passkeyler_istenirse_silinir(bool remove, int left)
    {
        var w = new TestWorld();
        var hasher = new PasswordHasher<User>();
        var jwt = Options.Create(new JwtOptions { Key = new string('k', 48) });
        var memory = new MemoryLoginCounterStore(w.Clock);
        var limiter = new LoginRateLimiter(memory, memory, NullLogger<LoginRateLimiter>.Instance);
        var auth = new AuthService(w.Db, hasher, new JwtTokenService(jwt, w.Clock), limiter, jwt, w.Clock, null!, null!, null!, new FakeSessions(), NullLogger<AuthService>.Instance);
        w.Employee.PasswordHash = hasher.HashPassword(w.Employee, "Eski-Parola-1");
        w.Db.PasskeyCredentials.AddRange(
            new PasskeyCredential { UserId = w.Employee.Id, CredentialId = [1], PublicKey = [1], Name = "A", CreatedAt = TestWorld.Now },
            new PasskeyCredential { UserId = w.OtherEmployee.Id, CredentialId = [2], PublicKey = [1], Name = "B", CreatedAt = TestWorld.Now });
        await w.Db.SaveChangesAsync();

        await auth.ChangePasswordAsync(w.EmployeeCtx, new ChangePasswordRequest("Eski-Parola-1", "Yeni-Parola-2", remove), "1.1.1.1", default);

        Assert.Equal(left, await w.Db.PasskeyCredentials.CountAsync(p => p.UserId == w.Employee.Id));
        Assert.Equal(1, await w.Db.PasskeyCredentials.CountAsync(p => p.UserId == w.OtherEmployee.Id));
    }

    // ---------------------------------------------------------------- izin hakkı
    [Theory]
    [InlineData("2026-06-15", "2027-06-14", null, null)] // yıldönümünden bir gün önce
    [InlineData("2026-06-15", "2027-06-15", 0, 14)]
    [InlineData("2022-03-01", "2027-03-01", 14, 20)]
    [InlineData("2012-03-01", "2027-12-31", 20, 26)]
    [InlineData("2024-03-01", "2027-12-31", null, null)] // kademe değişmiyor
    [InlineData("2027-02-01", "2027-12-31", null, null)] // bu yıl girdi
    public void Kidem_kademesi_yildonumunde_degisir(string hired, string today, int? from, int? to)
    {
        var change = LeaveRules.EntitlementChange(DateOnly.Parse(hired), DateOnly.Parse(today));
        Assert.Equal((from, to), (change?.From, change?.To));
    }

    [Fact]
    public async Task Yil_icinde_kidemi_dolanin_hakki_bir_kez_yukselir_IK_degeri_korunur()
    {
        var w = new TestWorld { Clock = new FixedClock(new DateTime(2027, 7, 1, 9, 0, 0, DateTimeKind.Utc)) };
        foreach (var u in new[] { w.Employee, w.OtherEmployee, w.Agent, w.Manager }) u.HireDate = new DateOnly(2026, 6, 15);
        w.Manager.HireDate = new DateOnly(2026, 9, 1); // yıldönümü gelmedi
        w.Agent.IsActive = false;
        LeaveBalance Add(User u, decimal entitled) { var b = new LeaveBalance { UserId = u.Id, Year = 2027, Entitled = entitled }; w.Db.LeaveBalances.Add(b); return b; }
        var (due, manual, left, notYet) = (Add(w.Employee, 0), Add(w.OtherEmployee, 7), Add(w.Agent, 0), Add(w.Manager, 0));
        await w.Db.SaveChangesAsync();

        Assert.Equal(1, await w.Leave().RaiseEntitlementsAsync(default));
        Assert.Equal((14m, 7m, 0m, 0m), (due.Entitled, manual.Entitled, left.Entitled, notYet.Entitled));
        var log = await w.Db.AuditLogs.SingleAsync(l => l.Action == LeaveService.EntitlementRaised);
        Assert.Contains("14", log.Changes);

        // İK sonradan bilerek 0 yazarsa bir sonraki tur üzerine yazmaz
        due.Entitled = 0;
        await w.Db.SaveChangesAsync();
        Assert.Equal(0, await w.Leave().RaiseEntitlementsAsync(default));
        Assert.Equal(0, due.Entitled);
    }

    // ---------------------------------------------------------------- denetim kaydı
    [Fact]
    public async Task Silinen_icerik_ve_ayarlarin_denetim_kaydi_olusur()
    {
        var w = new TestWorld();
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditInterceptor(new Actor(w.Manager.Id), w.Clock)).Options);
        var now = TestWorld.Now;
        var ann = new Announcement { Title = "a", Summary = "a", Body = "a" };
        var banner = new Banner { Title = "b" };
        var ev = new CompanyEvent { Title = "c" };
        var job = new JobPosting { Title = "d", Description = "d" };
        var doc = new Document { Title = "e", Category = "e" };
        var shift = new OnCallShift { Team = "f", StartsAt = now, EndsAt = now.AddDays(1) };
        var group = new Group { Name = "g" };
        var article = new KnowledgeArticle { Title = "h", Summary = "h", Content = "h" };
        var category = new TicketCategory { Name = "i" };
        var rule = new RoutingRule { Name = "j" };
        db.AddRange(ann, banner, ev, job, doc, shift, group, article, category, rule);
        await db.SaveChangesAsync();

        var collab = new CollaborationService(db, w.Events, new NullCache(), w.Clock);
        var desk = new HelpdeskConfigService(db, new NullCache());
        await collab.DeleteAnnouncementAsync(ann.Id, default);
        await collab.DeleteBannerAsync(banner.Id, default);
        await collab.DeleteEventAsync(ev.Id, default);
        await collab.DeleteJobAsync(job.Id, default);
        await collab.DeleteDocumentAsync(doc.Id, default);
        await collab.DeleteOnCallAsync(shift.Id, default);
        await new OrganizationService(db, new NullCache(), new FakeSessions(), w.Clock).DeleteGroupAsync(group.Id, default);
        await new KnowledgeService(db).DeleteAsync(article.Id, default);
        await desk.DeleteCategoryAsync(category.Id, default);
        await desk.DeleteRuleAsync(rule.Id, default);

        var logs = await db.AuditLogs.Where(l => l.Action == "Delete").ToListAsync();
        Assert.Equal(new[] { "Announcement", "Banner", "CompanyEvent", "Document", "Group", "JobPosting", "KnowledgeArticle", "OnCallShift", "RoutingRule", "TicketCategory" },
            logs.Select(l => l.EntityType).Order(StringComparer.Ordinal));
        Assert.All(logs, l => Assert.Equal(w.Manager.Id, l.UserId));
        await Assert.ThrowsAsync<AppException>(() => new KnowledgeService(db).DeleteAsync(article.Id, default)); // olmayan makale
    }

    [Fact]
    public async Task Talep_aciklamasi_denetim_kaydina_yazilmaz()
    {
        var w = new TestWorld();
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditInterceptor(new Actor(w.Employee.Id), w.Clock)).Options);
        var t = new Ticket { Title = "Yazıcı", Description = "gizli-1", DueAt = TestWorld.Now };
        db.Tickets.Add(t);
        await db.SaveChangesAsync();
        t.Description = "gizli-2";
        await db.SaveChangesAsync();
        db.Remove(t);
        await db.SaveChangesAsync();

        var logs = await db.AuditLogs.ToListAsync();
        Assert.Equal(3, logs.Count);
        Assert.All(logs, l => { Assert.DoesNotContain("gizli-", l.Changes); Assert.Contains("(masked)", l.Changes); });
    }

    // ---------------------------------------------------------------- görünürlük
    [Fact]
    public async Task Departmansiz_calisan_diger_departmansizlarin_vardiyasini_gormez()
    {
        var w = new TestWorld();
        w.Employee.DepartmentId = null; w.Employee.Department = null;
        w.OtherEmployee.DepartmentId = null; w.OtherEmployee.Department = null;
        var form = new FormDefinition { Key = "shift", Name = "Vardiya", Module = "M", Kind = FormKinds.Shift };
        string Data() => JsonSerializer.Serialize(new { date = "2026-11-20", currentShift = "Sabah", requestedShift = "Akşam" });
        w.Db.FormSubmissions.AddRange(
            new FormSubmission { Number = "1", FormDefinition = form, SubmitterId = w.Employee.Id, Data = Data() },
            new FormSubmission { Number = "2", FormDefinition = form, SubmitterId = w.OtherEmployee.Id, Data = Data() });
        await w.Db.SaveChangesAsync();

        var list = await w.Shifts().ChangesAsync(w.EmployeeCtx, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), default);

        Assert.Equal(w.Employee.Id, Assert.Single(list).User.Id);
    }

    [Fact]
    public async Task Form_sahibi_departmanin_muduru_basvuru_ekini_acabilir_baskasi_acamaz()
    {
        var root = Path.Combine(Path.GetTempPath(), "stajdesk-ek-" + Guid.NewGuid().ToString("N"));
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        try
        {
            _ = new TestWorld(); // alan şifrelemeyi yapılandırır
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();
            User Person(string mail) => new() { FirstName = mail, LastName = "x", Email = mail };
            var (owner, submitter, stranger) = (Person("mudur"), Person("calisan"), Person("yabanci"));
            db.AddRange(owner, submitter, stranger);
            await db.SaveChangesAsync();
            var storage = new FileStorage(Options.Create(new FileStorageOptions { Root = root }), db, NullLogger<FileStorage>.Instance);
            var bytes = "fatura"u8.ToArray();
            var file = await storage.SaveAsync(new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "ek.txt"), submitter.Id, default);
            var form = new FormDefinition { Key = "f", Name = "F", Module = "M", Kind = FormKinds.Standard, OwnerDepartment = new Department { Name = "Muhasebe", Manager = owner } };
            db.FormSubmissions.Add(new FormSubmission { Number = "1", FormDefinition = form, SubmitterId = submitter.Id, Data = "{}", Files = [new SubmissionFile { FileId = file.Id, FieldKey = "ek" }] });
            await db.SaveChangesAsync();
            var tickets = new TicketService(db, new FakeEventBus(), new NullCache(), new AccessScope(db), TimeProvider.System, NullLogger<TicketService>.Instance);
            Task<IActionResult> Download(User u) => new FilesController(storage, db, tickets)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", u.Id.ToString()), new Claim("name", "x")], "test")) } },
            }.Download(file.Id, default);

            var result = Assert.IsType<FileStreamResult>(await Download(owner));
            await result.FileStream.DisposeAsync();
            await Assert.ThrowsAsync<AppException>(() => Download(stranger));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    // ---------------------------------------------------------------- canlı bağlantı
    [Fact]
    public void Iptalden_onceki_baglantilar_kapanir_sonraki_ve_baskasininki_kalir()
    {
        var (me, other) = (Guid.NewGuid(), Guid.NewGuid());
        var closed = new List<string>();
        var c = new RealtimeConnections();
        void Add(string id, Guid user, long? iat) => c.Add(id,
            new ClaimsPrincipal(new ClaimsIdentity(iat is { } i ? [new Claim("sub", user.ToString()), new Claim("iat", i.ToString())] : [new Claim("sub", user.ToString())])), () => closed.Add(id));
        Add("eski", me, 100);
        Add("ayni-an", me, 200);
        Add("yeni", me, 201);
        Add("ani-belirsiz", me, null);
        Add("baskasi", other, 100);
        Add("ayrildi", me, 100);
        c.Remove("ayrildi");

        Assert.Equal(3, c.Close(me, 200));
        Assert.Equal(["ani-belirsiz", "ayni-an", "eski"], closed.Order(StringComparer.Ordinal));
        Assert.Equal(0, c.Close(me, 200));
    }

    [Fact]
    public async Task Gercek_belirtecin_uretim_ani_baglanti_kaydinda_okunur()
    {
        var w = new TestWorld();
        var jwt = new JwtOptions { Key = new string('k', 48) };
        var (token, _) = new JwtTokenService(Options.Create(jwt), w.Clock).CreateAccessToken(w.Employee, [], []);
        var result = await new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler { MapInboundClaims = false }.ValidateTokenAsync(token, new()
        {
            ValidIssuer = jwt.Issuer, ValidAudience = jwt.Audience, ValidateLifetime = false,
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwt.Key)),
        });
        Assert.True(result.IsValid);
        var c = new RealtimeConnections();
        c.Add("x", new ClaimsPrincipal(result.ClaimsIdentity), () => { });
        var issued = new DateTimeOffset(TestWorld.Now).ToUnixTimeSeconds();

        Assert.Equal(0, c.Close(w.Employee.Id, issued - 1)); // iptalden sonra üretilmiş belirteç
        Assert.Equal(1, c.Close(w.Employee.Id, issued));
    }

    // ---------------------------------------------------------------- kapalı müdür
    [Fact]
    public async Task Kapali_hesap_departman_muduru_secilemez()
    {
        var w = new TestWorld();
        w.OtherEmployee.IsActive = false;
        await w.Db.SaveChangesAsync();
        var org = new OrganizationService(w.Db, new NullCache(), new FakeSessions(), w.Clock);
        SaveDepartmentRequest Req(Guid? manager, string name) => new(name, null, DepartmentType.HeadOffice, null, manager, true);

        await Assert.ThrowsAsync<ValidationAppException>(() => org.SaveDepartmentAsync(w.It.Id, Req(w.OtherEmployee.Id, "BT"), default));

        // Müdürü sonradan kapanmış departmanın adı yine düzeltilebilir
        w.Manager.IsActive = false;
        await w.Db.SaveChangesAsync();
        Assert.Equal("Mali İşler", (await org.SaveDepartmentAsync(w.Accounting.Id, Req(w.Manager.Id, "Mali İşler"), default)).Name);
    }

    [Theory]
    [InlineData(ApproverType.Manager)]
    [InlineData(ApproverType.DepartmentManager)]
    [InlineData(ApproverType.ResponsibleDepartment)]
    public async Task Kapali_mudure_dusen_onay_yoneticiye_gider(ApproverType type)
    {
        var w = new TestWorld();
        w.Manager.IsActive = false;
        w.Agent.Roles.Add(new UserRole { Role = new Role { Code = RoleCodes.Admin, Name = "Admin" } });
        w.Db.FormDefinitions.Add(new FormDefinition
        {
            Key = "f", Name = "F", Module = "M", Kind = FormKinds.Standard, OwnerDepartment = w.Accounting, Steps = [new WorkflowStep { Name = "Onay", ApproverType = type }],
        });
        await w.Db.SaveChangesAsync();

        var s = await w.Workflow().SubmitAsync("f", new SubmitRequest([]), w.EmployeeCtx);

        Assert.Equal([w.Agent.Id], (await w.Db.FormSubmissions.SingleAsync(x => x.Id == s.Id)).PendingApproverIds);
        await w.Workflow().DecideAsync(s.Id, true, new DecisionRequest("ok"), TestWorld.Ctx(w.Agent));
        Assert.Null((await w.Db.FormSubmissions.SingleAsync(x => x.Id == s.Id)).AssigneeId); // kapalı müdüre iş atanmaz
    }

    // ---------------------------------------------------------------- duyuru
    [Theory]
    [InlineData(true, 1, false)]
    [InlineData(true, null, true)]
    [InlineData(false, 1, true)]
    public void Departmana_ozel_duyuru_genel_sitede_gosterilemez(bool isPublic, int? department, bool valid) =>
        Assert.Equal(valid, new SaveAnnouncementValidator().Validate(
            new SaveAnnouncementRequest("Başlık", "Özet", "Metin", AnnouncementKind.Announcement, isPublic, false, null, null, department, false)).IsValid);
}
