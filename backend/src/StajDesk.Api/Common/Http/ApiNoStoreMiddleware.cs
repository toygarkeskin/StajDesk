using Microsoft.Net.Http.Headers;

namespace StajDesk.Api.Common.Http;

/// <summary>
/// <c>/api</c> yanıtlarına <c>Cache-Control: no-store</c> ekler: kişisel veri (kimlik, talepler, dizin) tarayıcı ya da
/// aradaki bir önbellekte saklanmaz. Eylem kendi başlığını yazdıysa (ör. profil fotoğrafı) ona dokunmaz.
/// </summary>
public class ApiNoStoreMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext ctx)
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.OnStarting(static state =>
            {
                var headers = ((HttpContext)state).Response.Headers;
                if (!headers.ContainsKey(HeaderNames.CacheControl)) headers.CacheControl = "no-store";
                return Task.CompletedTask;
            }, ctx);
        }
        return next(ctx);
    }
}
