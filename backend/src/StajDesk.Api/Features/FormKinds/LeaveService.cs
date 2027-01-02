using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

/// <summary>İzin bakiyesi, takvim ve izin formu kuralları (iş günü, resmî tatil, çakışma, bakiye; onayda bakiyeden düşme).</summary>
public class LeaveService(AppDbContext db, TimeProvider clock, ILogger<LeaveService> logger) : FormKindHandler
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    /// <summary>Türkiye saatine göre içinde bulunulan yıl (yılbaşı gecesi 00:00-03:00 arasında UTC hâlâ eski yıldadır).</summary>
    private int CurrentYear => BusinessTime.DateOf(Now).Year;
    public override IReadOnlyCollection<string> Kinds { get; } = [FormKinds.Leave];

    public async Task<LeaveBalanceDto> MyLeaveAsync(Guid userId, CancellationToken ct) =>
        (await LeaveBalancesAsync([userId], null, ct)).FirstOrDefault()
        ?? new LeaveBalanceDto(userId, "", null, CurrentYear, 0, 0, 0, 0, 0);

    public Task<List<LeaveBalanceDto>> LeaveBalancesAsync(List<Guid>? userIds, string? search, CancellationToken ct) => BalancesAsync(userIds, search, CurrentYear, ct);

    /// <summary>
    /// Bu yılın bakiyesi olmayan aktif çalışanlara bakiye açar: hak ediş kıdemden hesaplanır, en son yıldan kalan günler devreder.
    /// Var olan bakiyeye dokunmaz (İK'nın girdiği değerler korunur); art arda çağrılabilir. Açılan bakiye sayısını döner.
    /// </summary>
    public async Task<int> OpenYearAsync(CancellationToken ct)
    {
        var (year, today) = (CurrentYear, BusinessTime.DateOf(Now));
        var missing = await db.Users.AsNoTracking().Where(u => u.IsActive && !db.LeaveBalances.Any(b => b.UserId == u.Id && b.Year == year))
            .Select(u => new { u.Id, u.HireDate }).ToListAsync(ct);
        if (missing.Count == 0) return 0;
        var ids = missing.Select(u => u.Id).ToList();
        var last = (await db.LeaveBalances.AsNoTracking().Where(b => ids.Contains(b.UserId) && b.Year < year).ToListAsync(ct))
            .GroupBy(b => b.UserId).ToDictionary(g => g.Key, g => g.MaxBy(b => b.Year)!);
        foreach (var u in missing)
            db.LeaveBalances.Add(new LeaveBalance
            {
                UserId = u.Id, Year = year, Entitled = LeaveRules.AnnualEntitlement(u.HireDate, today),
                CarriedOver = last.TryGetValue(u.Id, out var prev) ? Math.Max(0, prev.Remaining) : 0,
            });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("{Year} izin bakiyeleri açıldı: {Count} çalışan", year, missing.Count);
        return missing.Count;
    }

    public const string EntitlementRaised = "LeaveEntitlementRaised";

    /// <summary>
    /// Yıl içinde kıdem kademesi (1, 5, 15 yıl) dolan çalışanların bu yılki hakkını yeni kademeye çıkarır. Yalnızca eski kademenin hakkı olduğu gibi
    /// duruyorsa değişir: İK'nın girdiği farklı değer korunur. Bakiye başına bir kez yapılır (denetim kaydıyla işaretlenir); İK sonradan
    /// eski değere dönerse üzerine yazılmaz. Yükseltilen bakiye sayısını döner.
    /// </summary>
    public async Task<int> RaiseEntitlementsAsync(CancellationToken ct)
    {
        var (year, today) = (CurrentYear, BusinessTime.DateOf(Now));
        var rows = await db.LeaveBalances.Include(b => b.User).Where(b => b.Year == year && b.User.IsActive && b.User.HireDate != null).ToListAsync(ct);
        var due = rows.Select(b => (Balance: b, Change: LeaveRules.EntitlementChange(b.User.HireDate!.Value, today)))
            .Where(x => x.Change is { } c && x.Balance.Entitled == c.From).ToList();
        if (due.Count == 0) return 0;
        var ids = due.Select(x => x.Balance.Id.ToString()).ToList();
        var done = (await db.AuditLogs.Where(l => l.EntityType == nameof(LeaveBalance) && l.Action == EntitlementRaised && ids.Contains(l.EntityId!))
            .Select(l => l.EntityId).ToListAsync(ct)).ToHashSet();
        var raised = 0;
        foreach (var (b, change) in due.Where(x => !done.Contains(x.Balance.Id.ToString())))
        {
            b.Entitled = change!.Value.To;
            db.AuditLogs.Add(new AuditLog
            {
                Action = EntitlementRaised, EntityType = nameof(LeaveBalance), EntityId = b.Id.ToString(), CreatedAt = Now,
                Changes = JsonSerializer.Serialize(new { userId = b.UserId, year, from = change.Value.From, to = change.Value.To }), // sütun jsonb
            });
            raised++;
        }
        if (raised == 0) return 0;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Kıdemi dolan {Count} çalışanın izin hakkı yükseltildi", raised);
        return raised;
    }

    private async Task<LeaveBalanceDto> MyLeaveForYearAsync(Guid userId, int year, CancellationToken ct) =>
        (await BalancesAsync([userId], null, year, ct)).FirstOrDefault() ?? new LeaveBalanceDto(userId, "", null, year, 0, 0, 0, 0, 0);

    /// <summary>
    /// İznin hangi yılın bakiyesine yazılacağı: ileri bir yılın bakiyesi tanımlıysa o yıl, değilse bu yıl.
    /// Doğrulama, bekleyen toplamı ve onayda düşüm aynı kuralı kullanır; böylece kontrol edilen bakiye ile düşülen bakiye ayrışmaz.
    /// </summary>
    private async Task<int> ChargeYearAsync(Guid userId, DateOnly start, CancellationToken ct) =>
        start.Year == CurrentYear ? CurrentYear
            : LeaveRules.ChargeYear(start.Year, CurrentYear, await db.LeaveBalances.AnyAsync(b => b.UserId == userId && b.Year == start.Year, ct));

    private async Task<List<LeaveBalanceDto>> BalancesAsync(List<Guid>? userIds, string? search, int year, CancellationToken ct)
    {
        var q = db.LeaveBalances.AsNoTracking().Where(b => b.Year == year && b.User.IsActive);
        if (userIds is not null) q = q.Where(b => userIds.Contains(b.UserId));
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(b => EF.Functions.ILike(b.User.FirstName + " " + b.User.LastName, search.Like()));
        var rows = await q.OrderBy(b => b.User.FirstName).Take(500).Select(b => new { b.UserId, Name = b.User.FirstName + " " + b.User.LastName, Dept = b.User.Department == null ? null : b.User.Department.Name, b.Year, b.Entitled, b.CarriedOver, b.Used }).ToListAsync(ct);
        var ids = rows.Select(r => r.UserId).ToList();
        var pending = await PendingAnnualDaysAsync(ids, year, ct);
        return rows.Select(r => new LeaveBalanceDto(r.UserId, r.Name, r.Dept, r.Year, r.Entitled, r.CarriedOver, r.Used, pending.GetValueOrDefault(r.UserId),
            r.Entitled + r.CarriedOver - r.Used)).ToList();
    }

    public async Task<LeaveBalanceDto> UpdateLeaveAsync(Guid userId, UpdateLeaveBalanceRequest req, CancellationToken ct)
    {
        if (req.Entitled is < 0 or > 60 || req.CarriedOver is < 0 or > 60) throw AppException.BadRequest("Gün sayıları 0-60 arasında olmalıdır.");
        var b = await db.LeaveBalances.FirstOrDefaultAsync(x => x.UserId == userId && x.Year == CurrentYear, ct);
        if (b is null) db.LeaveBalances.Add(b = new LeaveBalance { UserId = userId, Year = CurrentYear });
        b.Entitled = req.Entitled;
        b.CarriedOver = req.CarriedOver;
        await db.SaveChangesAsync(ct);
        return await MyLeaveAsync(userId, ct);
    }

    /// <remarks>İzin türü (ör. hastalık) kişisel veridir: yalnızca izin sahibi, yöneticisi, İK ve yöneticiler (admin) görür; diğerleri "İzinli" görür.</remarks>
    public async Task<List<LeaveCalendarEntry>> LeaveCalendarAsync(UserContext me, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var subs = await db.FormSubmissions.AsNoTracking()
            .Where(s => s.FormDefinition.Kind == FormKinds.Leave && WorkflowData.LiveStatuses.Contains(s.Status)
                        // Departmanı olmayan kullanıcı "departmanı olmayan herkes"i görmesin: yalnızca kendi izinlerini görür
                        && ((me.DepartmentId != null && s.DepartmentId == me.DepartmentId) || s.SubmitterId == me.Id))
            .Select(s => new { s.Id, s.Data, s.Status, User = new UserRef(s.Submitter.Id, s.Submitter.FirstName + " " + s.Submitter.LastName, s.Submitter.Email) })
            .ToListAsync(ct);
        var seesAll = me.IsAdmin || me.HasRole(RoleCodes.Hr);
        var directReports = (await db.Users.AsNoTracking().Where(u => u.ManagerId == me.Id).Select(u => u.Id).ToListAsync(ct)).ToHashSet();
        var list = new List<LeaveCalendarEntry>();
        foreach (var s in subs)
        {
            var d = WorkflowData.Parse(s.Data);
            if (WorkflowData.DateOf(d, "startDate") is not { } start || WorkflowData.DateOf(d, "endDate") is not { } end) continue;
            if (end < from || start > to) continue;
            list.Add(new LeaveCalendarEntry(s.Id, s.User, seesAll || s.User.Id == me.Id || directReports.Contains(s.User.Id) ? d.GetValueOrDefault("leaveType").ToString() : "İzinli", start, end, LeaveRules.WorkingDays(start, end), s.Status));
        }
        return list.OrderBy(x => x.Start).ToList();
    }

    /// <summary>Kullanıcının verilen günde (bekleyen veya onaylı) izni var mı?</summary>
    public async Task<bool> HasLeaveOnAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        var leaves = await db.FormSubmissions.AsNoTracking()
            .Where(x => x.SubmitterId == userId && x.FormDefinition.Kind == FormKinds.Leave && WorkflowData.LiveStatuses.Contains(x.Status))
            .Select(x => x.Data).ToListAsync(ct);
        return leaves.Select(WorkflowData.Parse)
            .Any(d => WorkflowData.DateOf(d, "startDate") is { } s && WorkflowData.DateOf(d, "endDate") is { } e && date >= s && date <= e);
    }

    public override async Task<string?> ValidateAsync(FormSubmitContext ctx, CancellationToken ct)
    {
        var (data, me) = (ctx.Data, ctx.Me);
        // İzin formunda gerekli alanlar tanımlı değilse (hatalı form tasarımı) 500 yerine açık bir hata ver
        if (data.GetValueOrDefault("startDate") is not string startText || data.GetValueOrDefault("endDate") is not string endText)
            throw AppException.BadRequest("Bu izin formunda 'startDate' (Başlangıç) ve 'endDate' (Bitiş) tarih alanları zorunlu olarak tanımlı olmalıdır. Lütfen form yöneticisine bildiriniz.");
        var start = DateOnly.Parse(startText, CultureInfo.InvariantCulture);
        var end = DateOnly.Parse(endText, CultureInfo.InvariantCulture);
        var type = LeaveRules.Parse(data.GetValueOrDefault("leaveType") as string) ?? throw AppException.BadRequest("Geçersiz izin türü.");
        if (end < start) throw new ValidationAppException(new() { ["endDate"] = ["Bitiş tarihi başlangıçtan önce olamaz."] });
        if (start < BusinessTime.DateOf(Now).AddDays(-30)) throw new ValidationAppException(new() { ["startDate"] = ["30 günden eski tarihli izin girilemez."] });
        if (end.Year > LeaveRules.LastHolidayYear || end > start.AddYears(1))
            throw new ValidationAppException(new() { ["endDate"] = [$"İzin en fazla bir yıl sürebilir ve en geç {LeaveRules.LastHolidayYear} yılında bitmelidir."] });
        var days = LeaveRules.WorkingDays(start, end);
        if (days == 0) throw new ValidationAppException(new() { ["endDate"] = ["Seçilen aralıkta iş günü bulunmuyor (hafta sonu / resmî tatil)."] });

        // Çakışan izin kontrolü
        var existing = await db.FormSubmissions.AsNoTracking()
            .Where(s => s.SubmitterId == me.Id && s.FormDefinition.Kind == FormKinds.Leave && WorkflowData.LiveStatuses.Contains(s.Status))
            .Select(s => s.Data).ToListAsync(ct);
        foreach (var d in existing.Select(WorkflowData.Parse))
        {
            if (WorkflowData.DateOf(d, "startDate") is { } s2 && WorkflowData.DateOf(d, "endDate") is { } e2 && start <= e2 && end >= s2)
                throw AppException.BadRequest($"Bu tarihlerde ({s2:dd.MM.yyyy} - {e2:dd.MM.yyyy}) başka bir izin talebiniz bulunuyor.");
        }
        if (type == LeaveType.Annual)
        {
            var bal = await MyLeaveForYearAsync(me.Id, await ChargeYearAsync(me.Id, start, ct), ct);
            var available = bal.Remaining - bal.Pending;
            if (days > available) throw AppException.BadRequest($"Yıllık izin bakiyeniz yetersiz. Talep edilen: {days} gün, kullanılabilir: {available:0.#} gün.");
        }
        if (type == LeaveType.Excuse && days > 3) throw AppException.BadRequest("Mazeret izni en fazla 3 iş günü olabilir.");
        data["days"] = days;
        return $"{LeaveRules.Label(type)} · {start:dd.MM.yyyy} - {end:dd.MM.yyyy} · {days} iş günü";
    }

    private const string ChargedYear = "chargedYear";

    /// <remarks>Çalışan izni başlamadan geri alabilir. Başladıktan sonra (ör. izinden erken çağrıldı) yalnızca İK iptal eder; İK kendi başlamış iznini iptal edemez.</remarks>
    public override bool CanCancelApproved(FormSubmission s, UserContext me) =>
        s.SubmitterId == me.Id
            ? WorkflowData.DateOf(WorkflowData.Parse(s.Data), "startDate") is { } start && start > BusinessTime.DateOf(Now)
            : me.Has(Permissions.LeaveManage);

    /// <summary>Onaylı yıllık izin iptal edilince günler bakiyeye geri eklenir.</summary>
    public override async Task OnApprovedCancelledAsync(FormSubmission s, Dictionary<string, JsonElement> data, CancellationToken ct)
    {
        if (LeaveRules.Parse(data.GetValueOrDefault("leaveType").ToString()) != LeaveType.Annual || !data.TryGetValue("days", out var d)) return;
        var days = d.GetDecimal();
        var balances = await db.LeaveBalances.Where(b => b.UserId == s.SubmitterId).ToListAsync(ct);
        int year;
        if (data.TryGetValue(ChargedYear, out var y)) year = y.GetInt32();
        else
        {
            // Bu bilgi saklanmadan önce onaylanmış izin: ChargeYear kuralıyla, ileri bir yılın bakiyesi varsa ondan, yoksa onay yılından düşülmüştür
            var approvedAt = await db.SubmissionActions.Where(a => a.SubmissionId == s.Id && a.Action == SubmissionActionType.Approved).MaxAsync(a => (DateTime?)a.CreatedAt, ct) ?? s.CreatedAt;
            var approvedYear = BusinessTime.DateOf(approvedAt).Year;
            var startYear = WorkflowData.DateOf(data, "startDate")?.Year ?? approvedYear;
            year = startYear > CurrentYear && balances.Any(b => b.Year == startYear) ? startYear : approvedYear;
        }
        if (balances.FirstOrDefault(b => b.Year == year) is not { } balance) return;
        var before = Math.Max(0, balance.Remaining);
        balance.Used = Math.Max(0, balance.Used - days);
        // O yıl kapanıp kalanı devredildiyse (OpenYearAsync) iadeyle artan kalan da bu yıla eklenir
        if (year < CurrentYear && balances.FirstOrDefault(b => b.Year == CurrentYear) is { } current) current.CarriedOver += Math.Max(0, balance.Remaining) - before;
        logger.LogInformation("İptal edilen izin bakiyeye döndü {UserId} {Days} gün", s.SubmitterId, days);
    }

    /// <summary>Yıllık izin onaylanınca bakiyeden düşülür.</summary>
    public override async Task OnApprovedAsync(FormSubmission s, Dictionary<string, JsonElement> data, CancellationToken ct)
    {
        if (LeaveRules.Parse(data.GetValueOrDefault("leaveType").ToString()) != LeaveType.Annual || !data.TryGetValue("days", out var d)) return;
        var year = await ChargeYearAsync(s.SubmitterId, WorkflowData.DateOf(data, "startDate") ?? BusinessTime.DateOf(Now), ct);
        var balance = await db.LeaveBalances.FirstOrDefaultAsync(b => b.UserId == s.SubmitterId && b.Year == year, ct);
        if (balance is null) db.LeaveBalances.Add(balance = new LeaveBalance { UserId = s.SubmitterId, Year = year });
        balance.Used += d.GetDecimal();
        // Hangi yıldan düşüldüğü başvuruda saklanır: iptalde günler aynı bakiyeye döner.
        var json = JsonNode.Parse(s.Data)!.AsObject();
        json[ChargedYear] = year;
        s.Data = json.ToJsonString();
        logger.LogInformation("İzin bakiyesinden düşüldü {UserId} {Days} gün", s.SubmitterId, d.GetDecimal());
    }

    public override async Task<FormContext?> UserContextAsync(FormDefinition form, Guid userId, CancellationToken ct)
    {
        var b = await MyLeaveAsync(userId, ct);
        return new FormContext(b.Remaining - b.Pending, b.Entitled + b.CarriedOver, b.Used, b.Pending, null, null);
    }

    public override IEnumerable<SubmissionField> ExtraFields(Dictionary<string, JsonElement> data)
    {
        if (data.TryGetValue("days", out var days) && days.ValueKind == JsonValueKind.Number)
            yield return new SubmissionField("days", "Hesaplanan iş günü", FieldTypes.Number, days, $"{days.GetDecimal().ToString("0.#", WorkflowData.Tr)} gün");
    }

    /// <summary>Onay bekleyen yıllık izin günleri; yalnızca <paramref name="year"/> bakiyesine yazılacak olanlar sayılır.</summary>
    private async Task<Dictionary<Guid, decimal>> PendingAnnualDaysAsync(List<Guid> userIds, int year, CancellationToken ct)
    {
        var pending = await db.FormSubmissions.AsNoTracking()
            .Where(s => s.FormDefinition.Kind == FormKinds.Leave && s.Status == SubmissionStatus.Pending && userIds.Contains(s.SubmitterId))
            .Select(s => new { s.SubmitterId, s.Data }).ToListAsync(ct);
        var balanceYears = (await db.LeaveBalances.AsNoTracking().Where(b => userIds.Contains(b.UserId)).Select(b => new { b.UserId, b.Year }).ToListAsync(ct))
            .Select(b => (b.UserId, b.Year)).ToHashSet();
        var today = BusinessTime.DateOf(Now);
        return pending.Select(p => (p.SubmitterId, Data: WorkflowData.Parse(p.Data)))
            .Where(p => LeaveRules.Parse(p.Data.GetValueOrDefault("leaveType").ToString()) == LeaveType.Annual && p.Data.ContainsKey("days"))
            .Where(p =>
            {
                var startYear = (WorkflowData.DateOf(p.Data, "startDate") ?? today).Year;
                return LeaveRules.ChargeYear(startYear, CurrentYear, balanceYears.Contains((p.SubmitterId, startYear))) == year;
            })
            .GroupBy(p => p.SubmitterId).ToDictionary(g => g.Key, g => g.Sum(p => p.Data["days"].GetDecimal()));
    }
}
