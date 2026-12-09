using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Tests;

/// <summary>Beğeni/oy sayaçları kişi başına bir kez sayılır; varlığa eşzamanlı yazma çakışma olarak yakalanır.</summary>
public class VotesAndAssetsTests
{
    private static CollaborationService Collab(TestWorld w) => new(w.Db, w.Events, new NullCache(), w.Clock);

    // ---------------------------------------------------------------- takdir beğenisi
    private static async Task<Achievement> KudosAsync(TestWorld w, int likes = 0)
    {
        var a = new Achievement { UserId = w.Employee.Id, GivenById = w.Manager.Id, Title = "Teşekkürler", Kind = AchievementKind.Kudos, Likes = likes };
        w.Db.Achievements.Add(a);
        await w.Db.SaveChangesAsync();
        return a;
    }

    [Fact]
    public async Task Ayni_kisi_ayni_takdiri_tekrar_begenirse_sayac_artmaz()
    {
        var w = new TestWorld();
        var a = await KudosAsync(w, likes: 7);
        var svc = Collab(w);

        var first = await svc.LikeAsync(a.Id, w.EmployeeCtx, default);
        var again = await svc.LikeAsync(a.Id, w.EmployeeCtx, default);
        var other = await svc.LikeAsync(a.Id, TestWorld.Ctx(w.OtherEmployee), default);

        Assert.Equal(8, first);
        Assert.Equal(8, again);   // tekrar: değişmez, hata da vermez (arayüz çökmez)
        Assert.Equal(9, other);   // başka kişi sayar
        Assert.Equal(2, await w.Db.AchievementLikes.CountAsync());
    }

    [Fact]
    public async Task Olmayan_takdir_404_verir()
    {
        var w = new TestWorld();

        var ex = await Assert.ThrowsAsync<AppException>(() => Collab(w).LikeAsync(999, w.EmployeeCtx, default));

        Assert.Equal(System.Net.HttpStatusCode.NotFound, ex.Status);
    }

    // ---------------------------------------------------------------- bilgi bankası oyu
    private static async Task<KnowledgeArticle> ArticleAsync(TestWorld w, bool published = true)
    {
        var a = new KnowledgeArticle { Title = "VPN", Summary = "s", Content = "c", AuthorId = w.Agent.Id, IsPublished = published, HelpfulCount = 3 };
        w.Db.KnowledgeArticles.Add(a);
        await w.Db.SaveChangesAsync();
        return a;
    }

    [Fact]
    public async Task Ayni_kisi_makaleye_bir_kez_yararli_oyu_verebilir()
    {
        var w = new TestWorld();
        var a = await ArticleAsync(w);
        var kb = new KnowledgeService(w.Db);

        await kb.HelpfulAsync(a.Id, w.EmployeeCtx, default);
        await kb.HelpfulAsync(a.Id, w.EmployeeCtx, default);
        await kb.HelpfulAsync(a.Id, TestWorld.Ctx(w.OtherEmployee), default);

        Assert.Equal(5, (await w.Db.KnowledgeArticles.AsNoTracking().SingleAsync()).HelpfulCount);
    }

    [Fact]
    public async Task Yayinlanmamis_makaleye_yonetici_olmayan_oy_veremez()
    {
        var w = new TestWorld();
        var a = await ArticleAsync(w, published: false);

        await Assert.ThrowsAsync<AppException>(() => new KnowledgeService(w.Db).HelpfulAsync(a.Id, w.EmployeeCtx, default));
    }

    // ---------------------------------------------------------------- zimmet eşzamanlılığı
    private static InventoryService Inventory(TestWorld w) => new(w.Db, w.Events, w.Clock, NullLogger<InventoryService>.Instance);

    private static async Task<Asset> AssetAsync(TestWorld w)
    {
        var a = new Asset { Name = "Laptop", AssetTag = "LT-1", Type = AssetType.Laptop };
        w.Db.Assets.Add(a);
        await w.Db.SaveChangesAsync();
        return a;
    }

    [Fact]
    public async Task Zimmet_ve_iade_normal_sirayla_calisir()
    {
        var w = new TestWorld();
        var a = await AssetAsync(w);
        var svc = Inventory(w);
        var admin = TestWorld.Ctx(w.Manager, Permissions.InventoryManage);

        var out1 = await svc.CheckoutAsync(a.Id, new CheckoutRequest(w.Employee.Id, null), admin, default);
        Assert.Equal(AssetStatus.InUse, out1.Status);
        var back = await svc.CheckinAsync(a.Id, new CheckinRequest("iyi", null), admin, default);

        Assert.Equal(AssetStatus.InStock, back.Status);
        Assert.Null(back.AssignedTo);
    }

    [Fact]
    public async Task Ayni_varliga_ayni_anda_iki_zimmet_yazilamaz()
    {
        var w = new TestWorld();
        var a = await AssetAsync(w);

        // ikinci işlem varlığı "boşta" olarak okudu
        await using var other = new AppDbContext(w.Options);
        var stale = await other.Assets.FirstAsync(x => x.Id == a.Id);

        // bu arada birincisi zimmetledi
        await Inventory(w).CheckoutAsync(a.Id, new CheckoutRequest(w.Employee.Id, null), TestWorld.Ctx(w.Manager, Permissions.InventoryManage), default);

        // ikincisi eski hâle göre başkasına zimmetlemeye çalışıyor
        stale.AssignedToId = w.OtherEmployee.Id;
        stale.Status = AssetStatus.InUse;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => other.SaveChangesAsync());

        Assert.Equal(w.Employee.Id, (await w.Db.Assets.AsNoTracking().SingleAsync()).AssignedToId);
    }
}
