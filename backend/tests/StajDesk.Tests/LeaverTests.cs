using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>İşten ayrılış (leaver): hesap kapatılınca oturumlar, passkey'ler ve E2EE cihazları da kapanır.</summary>
public class LeaverTests
{
    private readonly TestWorld w = new();
    private readonly FakeSessions sessions = new();

    private sealed class FakeSessions : ISessionRevocation
    {
        public Dictionary<Guid, DateTime> Revoked { get; } = [];
        public Task RevokeAsync(Guid userId, DateTime at) { Revoked[userId] = at; return Task.CompletedTask; }
        public Task ClearAsync(Guid userId) { Revoked.Remove(userId); return Task.CompletedTask; }
        public Task<bool> IsRevokedAsync(Guid userId, DateTime issuedAt) => Task.FromResult(Revoked.TryGetValue(userId, out var at) && at >= issuedAt);
    }

    private UserService Svc => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), sessions, new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);

    private async Task Seed()
    {
        w.Db.RefreshTokens.Add(new RefreshToken { UserId = w.Employee.Id, TokenHash = "h1", ExpiresAt = TestWorld.Now.AddDays(7), CreatedAt = TestWorld.Now });
        w.Db.PasskeyCredentials.Add(new PasskeyCredential { UserId = w.Employee.Id, CredentialId = [1, 2, 3], PublicKey = [4], Name = "Telefon", CreatedAt = TestWorld.Now });
        var dev = new E2eeDevice { UserId = w.Employee.Id, Name = "Chrome", IdentityKey = new string('A', 43), SigningKey = new string('B', 43), CreatedAt = TestWorld.Now };
        w.Db.E2eeDevices.Add(dev);
        w.Db.E2eeOneTimeKeys.Add(new E2eeOneTimeKey { DeviceId = dev.Id, KeyId = "k1", PublicKey = new string('C', 43) });
        // Başka bir kullanıcının kayıtlarına dokunulmamalı.
        w.Db.PasskeyCredentials.Add(new PasskeyCredential { UserId = w.Agent.Id, CredentialId = [9], PublicKey = [9], Name = "Diğer", CreatedAt = TestWorld.Now });
        await w.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task Devre_disi_birakma_refresh_passkey_e2ee_ve_erisim_belirtecini_kapatir()
    {
        await Seed();
        await Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("İşten ayrılış"), w.ManagerCtx, default);

        Assert.False((await w.Db.Users.FindAsync(w.Employee.Id))!.IsActive);
        Assert.All(await w.Db.RefreshTokens.Where(t => t.UserId == w.Employee.Id).ToListAsync(), t => Assert.NotNull(t.RevokedAt));
        Assert.Empty(await w.Db.PasskeyCredentials.Where(p => p.UserId == w.Employee.Id).ToListAsync());
        Assert.All(await w.Db.E2eeDevices.Where(d => d.UserId == w.Employee.Id).ToListAsync(), d => Assert.NotNull(d.RevokedAt));
        Assert.Empty(await w.Db.E2eeOneTimeKeys.ToListAsync());
        Assert.True(await sessions.IsRevokedAsync(w.Employee.Id, TestWorld.Now.AddMinutes(-5)));
        var audit = Assert.Single(await w.Db.AuditLogs.Where(a => a.Action == "AccessRevoked").ToListAsync());
        Assert.Equal(w.Employee.Id.ToString(), audit.EntityId);
        using var json = System.Text.Json.JsonDocument.Parse(audit.Changes!); // jsonb sütunu: geçerli JSON olmalı (gerçek PostgreSQL'de düz metin 500 verir)
        Assert.Equal(1, json.RootElement.GetProperty("passkeys").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("e2eeDevices").GetInt32());
    }

    [Fact]
    public async Task Baska_kullanicinin_kayitlarina_dokunulmaz()
    {
        await Seed();
        await Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x"), w.ManagerCtx, default);
        Assert.Single(await w.Db.PasskeyCredentials.ToListAsync());
        Assert.False(await sessions.IsRevokedAsync(w.Agent.Id, TestWorld.Now.AddMinutes(-5)));
    }

    [Fact]
    public async Task Yeniden_etkinlestirme_iptal_isaretini_kaldirir()
    {
        await Seed();
        await Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x"), w.ManagerCtx, default);
        await Svc.ActivateAsync(w.Employee.Id, default);
        Assert.False(await sessions.IsRevokedAsync(w.Employee.Id, TestWorld.Now.AddMinutes(1)));
        Assert.True((await w.Db.Users.FindAsync(w.Employee.Id))!.IsActive);
    }

    private async Task SeedWork()
    {
        var ticket = new Ticket { Title = "Açık", Description = "x", CategoryId = w.Category.Id, RequesterId = w.OtherEmployee.Id, AssigneeId = w.Employee.Id, Status = TicketStatus.InProgress };
        var closed = new Ticket { Title = "Kapalı", Description = "x", CategoryId = w.Category.Id, RequesterId = w.OtherEmployee.Id, AssigneeId = w.Employee.Id, Status = TicketStatus.Closed };
        w.Db.Tickets.AddRange(ticket, closed);
        w.Db.Tasks.Add(new WorkTask { Title = "Görev", AssigneeId = w.Employee.Id, CreatedById = w.Manager.Id, Status = WorkTaskStatus.Todo });
        w.Db.Tasks.Add(new WorkTask { Title = "Biten", AssigneeId = w.Employee.Id, CreatedById = w.Manager.Id, Status = WorkTaskStatus.Done });
        w.Db.Projects.Add(new Project { Code = "P1", Name = "Proje", OwnerId = w.Employee.Id });
        var form = new FormDefinition { Key = "k", Name = "F", Module = "m" };
        w.Db.FormSubmissions.Add(new FormSubmission { Number = "N1", FormDefinition = form, SubmitterId = w.OtherEmployee.Id, Status = SubmissionStatus.Pending, PendingApproverIds = [w.Employee.Id, w.Agent.Id] });
        w.Db.Assets.Add(new Asset { AssetTag = "A1", Name = "Laptop", AssignedToId = w.Employee.Id });
        w.OtherEmployee.Manager = w.Employee; // doğrudan rapor
        await w.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task Devredilecek_kayit_varken_devralan_secilmeden_devre_disi_birakilamaz()
    {
        await SeedWork();
        var ex = await Assert.ThrowsAsync<AppException>(() => Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x"), w.ManagerCtx, default));
        Assert.Equal("HANDOVER_REQUIRED", ex.Code);
        Assert.True((await w.Db.Users.FindAsync(w.Employee.Id))!.IsActive); // hiçbir şey değişmedi
        var p = await Svc.HandoverPreviewAsync(w.Employee.Id, default);
        Assert.Equal((1, 1, 1, 1, 1), (p.OpenTickets, p.OpenTasks, p.OwnedProjects, p.PendingApprovals, p.DirectReports));
        Assert.Equal(1, p.AssignedAssets);
    }

    [Fact]
    public async Task Devir_acik_isleri_ve_sorumluluklari_aktarir_kapali_olanlara_dokunmaz()
    {
        await SeedWork();
        await Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x", w.Agent.Id), w.ManagerCtx, default);
        var me = w.Employee.Id; var to = w.Agent.Id;

        Assert.Equal(to, (await w.Db.Tickets.SingleAsync(t => t.Title == "Açık")).AssigneeId);
        Assert.Equal(me, (await w.Db.Tickets.SingleAsync(t => t.Title == "Kapalı")).AssigneeId);
        Assert.Equal(to, (await w.Db.Tasks.SingleAsync(t => t.Title == "Görev")).AssigneeId);
        Assert.Equal(me, (await w.Db.Tasks.SingleAsync(t => t.Title == "Biten")).AssigneeId);
        Assert.Equal(to, (await w.Db.Projects.SingleAsync()).OwnerId);
        var approvers = (await w.Db.FormSubmissions.SingleAsync()).PendingApproverIds;
        Assert.Equal([to], approvers); // devralan zaten onaycıydı: tekrar eklenmez
        Assert.Equal(to, (await w.Db.Users.FindAsync(w.OtherEmployee.Id))!.ManagerId);
        Assert.Equal(me, (await w.Db.Assets.SingleAsync()).AssignedToId); // zimmet devredilmez, iade edilir
        Assert.Contains(await w.Db.AuditLogs.ToListAsync(), a => a.Action == "AccountHandover");
    }

    [Fact]
    public async Task Devralan_gecersizse_hicbir_sey_degismez()
    {
        await SeedWork();
        await Assert.ThrowsAsync<AppException>(() => Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x", w.Employee.Id), w.ManagerCtx, default)); // kendisi
        await Assert.ThrowsAsync<AppException>(() => Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x", Guid.NewGuid()), w.ManagerCtx, default)); // yok
        w.OtherEmployee.IsActive = false; await w.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<AppException>(() => Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x", w.OtherEmployee.Id), w.ManagerCtx, default)); // pasif
        Assert.True((await w.Db.Users.FindAsync(w.Employee.Id))!.IsActive);
        Assert.Equal(w.Employee.Id, (await w.Db.Tickets.SingleAsync(t => t.Title == "Açık")).AssigneeId);
    }

    [Fact]
    public async Task Devralan_ayrilanin_raporuysa_ayrilanin_yoneticisine_baglanir()
    {
        await SeedWork();
        await Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x", w.OtherEmployee.Id), w.ManagerCtx, default);
        Assert.Equal(w.Manager.Id, (await w.Db.Users.FindAsync(w.OtherEmployee.Id))!.ManagerId); // kendi yöneticisi olamaz
    }
}
