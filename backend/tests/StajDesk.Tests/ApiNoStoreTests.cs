using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using StajDesk.Api.Common.Http;

namespace StajDesk.Tests;

/// <summary>API yanıtları önbelleğe alınmaz; eylemin kendi önbellek başlığı ve /api dışı yollar korunur.</summary>
public class ApiNoStoreTests
{
    /// <summary>Gerçek sunucu gibi: <c>OnStarting</c> geri çağrılarını yanıt başlarken çalıştırır (DefaultHttpContext çalıştırmaz).</summary>
    private sealed class StartingResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> cb, object state)> _callbacks = new();
        public override void OnStarting(Func<object, Task> callback, object state) => _callbacks.Add((callback, state));
        public async Task FireAsync() { foreach (var (cb, state) in Enumerable.Reverse(_callbacks)) await cb(state); }
    }

    private static async Task<string?> Run(string path, string? existing = null)
    {
        var feature = new StartingResponseFeature();
        var ctx = new DefaultHttpContext();
        ctx.Features.Set<IHttpResponseFeature>(feature);
        ctx.Request.Path = path;
        var mw = new ApiNoStoreMiddleware(c =>
        {
            if (existing is not null) c.Response.Headers.CacheControl = existing; // eylem kendi başlığını yazar
            return Task.CompletedTask;
        });
        await mw.InvokeAsync(ctx);
        await feature.FireAsync();
        return ctx.Response.Headers.CacheControl.ToString() is { Length: > 0 } v ? v : null;
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/tickets/12")]
    [InlineData("/API/Directory")]
    public async Task Api_yaniti_no_store_alir(string path) => Assert.Equal("no-store", await Run(path));

    [Fact]
    public async Task Eylemin_kendi_onbellek_basligi_ezilmez() =>
        Assert.Equal("private, max-age=3600", await Run("/api/users/abc/photo", "private, max-age=3600"));

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/hubs/notifications")]
    [InlineData("/apikey")]
    public async Task Api_disindaki_yollara_dokunulmaz(string path) => Assert.Null(await Run(path));
}
