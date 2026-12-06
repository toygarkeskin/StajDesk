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

    private UserService Svc => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), sessions, w.Clock, NullLogger<UserService>.Instance);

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
}
