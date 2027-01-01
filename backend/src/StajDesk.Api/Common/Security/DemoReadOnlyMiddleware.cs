namespace StajDesk.Api.Common;

/// <summary>
/// Demo oturumu hiçbir şeyi değiştiremez. Yazma istekleri burada reddedilir; okuma isteklerinin yan etkileri
/// (görüntülenme sayısı, "okundu" bilgisi) <c>ReadOnlyInterceptor</c> tarafından veritabanına yazılmadan düşürülür.
/// </summary>
public class DemoReadOnlyMiddleware(RequestDelegate next)
{
    public const string Claim = "demo";
    public const string Code = "DEMO_READ_ONLY";
    public const string ItemKey = "stajdesk.readonly";

    /// <summary>Yalnızca ziyaretçinin kendi oturum belirtecini yeniler ya da kapatır.</summary>
    private static readonly PathString[] Session = ["/api/auth/refresh", "/api/auth/logout"];
    /// <summary>Anlık bildirim bağlantısı POST ile kurulur; hub'ın istemciye açık yöntemi yoktur.</summary>
    private static readonly PathString Hub = "/hubs/notifications";

    public async Task InvokeAsync(HttpContext ctx)
    {
        if (ctx.User.Identity?.IsAuthenticated != true || !ctx.User.HasClaim(Claim, "1")) { await next(ctx); return; }

        if (HttpMethods.IsPost(ctx.Request.Method) && Session.Any(p => ctx.Request.Path.Equals(p))) { await next(ctx); return; }

        ctx.Items[ItemKey] = true;
        var method = ctx.Request.Method;
        var reads = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
        if (!reads && !ctx.Request.Path.StartsWithSegments(Hub))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(ApiResponse.Fail("Demo hesabında değişiklik yapılamaz. Ekranları gezebilirsiniz.", code: Code));
            return;
        }
        await next(ctx);
    }
}