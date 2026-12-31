using System.Reflection;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Yılbaşı görünümü: yönetimden açılır, kapatılana ya da bitiş tarihine kadar sürer.</summary>
public class SeasonalThemeTests
{
    private sealed class SpyCache : ICacheService
    {
        public List<string> Removed { get; } = [];
        public Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, Func<T, TimeSpan> ttl) => factory();
        public Task RemoveAsync(params string[] keys) { Removed.AddRange(keys); return Task.CompletedTask; }
        public Task<long> RemoveByPrefixAsync(string prefix) => Task.FromResult(0L);
        public Task<IReadOnlyList<(string Key, TimeSpan? Ttl)>> ListAsync(string prefix) => Task.FromResult<IReadOnlyList<(string, TimeSpan?)>>([]);
    }

    private readonly TestWorld _w = new();
    private readonly SpyCache _cache = new();
    private SeasonalThemeService Svc(DateTime? now = null) => new(_w.Db, _cache, new FixedClock(now ?? TestWorld.Now));

    [Fact]
    public async Task Ayar_hic_yapilmadiysa_kapalidir()
    {
        Assert.Equal(new SeasonalThemeDto(false, null, false), await Svc().GetAsync(default));
        Assert.Null((await Svc().PublicAsync(default)).Active);
    }

    [Fact]
    public async Task Bitis_tarihi_yoksa_kapatilana_kadar_surer()
    {
        await Svc().SaveAsync(new(true, null), default);
        Assert.Equal("new-year", (await Svc(TestWorld.Now.AddYears(1)).PublicAsync(default)).Active);

        await Svc().SaveAsync(new(false, null), default);
        Assert.Null((await Svc().PublicAsync(default)).Active);
        Assert.Single(_w.Db.SeasonalThemes);
    }

    [Fact]
    public async Task Bitis_tarihi_gelince_kendiliginden_kapanir()
    {
        var end = TestWorld.Now.AddDays(5);
        await Svc().SaveAsync(new(true, end), default);
        Assert.Equal("new-year", (await Svc(end.AddSeconds(-1)).PublicAsync(default)).Active);
        Assert.Null((await Svc(end).PublicAsync(default)).Active);
        Assert.False((await Svc(end).GetAsync(default)).IsLive);
    }

    [Fact]
    public async Task Gecmis_bitis_tarihiyle_acilamaz_ama_kapatilabilir()
    {
        await Assert.ThrowsAsync<AppException>(() => Svc().SaveAsync(new(true, TestWorld.Now), default));
        Assert.Empty(_w.Db.SeasonalThemes);
        Assert.False((await Svc().SaveAsync(new(false, TestWorld.Now.AddDays(-1)), default)).IsActive);
    }

    [Fact]
    public async Task Kaydedince_onbellek_temizlenir()
    {
        await Svc().SaveAsync(new(true, null), default);
        Assert.Contains(CacheKeys.PublicTheme, _cache.Removed);
    }

    [Fact]
    public void Ayari_yalnizca_icerik_yoneticisi_degistirir()
    {
        var attr = typeof(SeasonalThemeController).GetCustomAttribute<HasPermissionAttribute>();
        Assert.Contains(Permissions.ContentManage, attr!.Policy);
    }
}
