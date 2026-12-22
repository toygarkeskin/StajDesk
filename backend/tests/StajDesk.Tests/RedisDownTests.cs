using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Redis kapalıyken kaydedilen iş kullanıcıya hata gibi görünmemeli: yeniden deneme çift kayıt açardı.</summary>
public class RedisDownTests
{
    [Fact]
    public async Task Redis_kapaliyken_talep_acilir_ve_hata_donmez()
    {
        // Dinleyen olmayan bir kapı: gerçek istemci, gerçek bağlantı hatası
        await using var redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:1,abortConnect=false,connectTimeout=300,syncTimeout=300,asyncTimeout=300,connectRetry=0");
        Assert.False(redis.IsConnected);
        var w = new TestWorld();
        var tickets = new TicketService(w.Db, w.Events, new RedisCacheService(redis, NullLogger<RedisCacheService>.Instance), new AccessScope(w.Db), w.Clock, NullLogger<TicketService>.Instance);

        await tickets.CreateAsync(new CreateTicketRequest("Yazıcı çalışmıyor", "Yazıcı kağıdı çekmiyor, ışığı yanıyor.", w.Category.Id, TicketPriority.Low, TicketType.Incident, null, null), w.EmployeeCtx);

        Assert.Equal(1, await w.Db.Tickets.CountAsync());
    }
}
