using System.Net;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Api.Common.Http;

namespace StajDesk.Api.Common;

public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (AppException ex)
        {
            logger.LogInformation("İstek reddedildi {Status} {Path}: {Message}", (int)ex.Status, LogText.Clean(ctx.Request.Path.Value), LogText.Clean(ex.Message));
            if (ex.RetryAfterSeconds is { } s) ctx.Response.Headers.RetryAfter = s.ToString();
            await Write(ctx, ex.Status, ex.Message, ex.Code, (ex as Features.ValidationAppException)?.Errors);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            // Aynı kayıt aynı anda başka bir işlemle değişti (ör. iki kişi aynı başvuruyu onayladı, onay ile iptal çakıştı)
            logger.LogInformation("Eşzamanlılık çakışması {Method} {Path}", LogText.Clean(ctx.Request.Method), LogText.Clean(ctx.Request.Path.Value));
            await Write(ctx, HttpStatusCode.Conflict, "Kayıt siz işlem yaparken başka bir işlemle değişti. Sayfayı yenileyip tekrar deneyiniz.", "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            logger.LogInformation("Benzersizlik ihlali {Method} {Path}", LogText.Clean(ctx.Request.Method), LogText.Clean(ctx.Request.Path.Value));
            await Write(ctx, HttpStatusCode.Conflict, "Bu kayıt zaten var. Sayfayı yenileyip tekrar deneyiniz.", "DUPLICATE");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            logger.LogInformation("İlişki ihlali {Method} {Path}", LogText.Clean(ctx.Request.Method), LogText.Clean(ctx.Request.Path.Value));
            await Write(ctx, HttpStatusCode.BadRequest, "Seçilen ya da bağlı bir kayıt bulunamadı veya hâlâ kullanımda.", "INVALID_REFERENCE");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.StringDataRightTruncation or PostgresErrorCodes.NumericValueOutOfRange })
        {
            logger.LogInformation("Alan sınırı aşıldı {Method} {Path}", LogText.Clean(ctx.Request.Method), LogText.Clean(ctx.Request.Path.Value));
            await Write(ctx, HttpStatusCode.BadRequest, "Girdiğiniz bir metin çok uzun ya da bir sayı çok büyük. Kısaltıp tekrar deneyiniz.", "VALUE_TOO_LONG");
        }
        catch (DomainException ex)
        {
            await Write(ctx, HttpStatusCode.BadRequest, ex.Message, null);
        }
        catch (Exception ex) when (ex.InnerException is System.Text.DecoderFallbackException || ex is System.Text.Json.JsonException)
        {
            await Write(ctx, HttpStatusCode.BadRequest, "İstek gövdesi geçerli bir UTF-8 JSON değil.", "INVALID_JSON");
        }
        catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested)
        {
            // istemci bağlantıyı kapattı
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Beklenmeyen hata {Method} {Path}", LogText.Clean(ctx.Request.Method), LogText.Clean(ctx.Request.Path.Value));
            await Write(ctx, HttpStatusCode.InternalServerError, "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyiniz.", null);
        }
    }

    private static Task Write(HttpContext ctx, HttpStatusCode status, string message, string? code, IDictionary<string, string[]>? errors = null)
    {
        if (ctx.Response.HasStarted) return Task.CompletedTask;
        ctx.Response.StatusCode = (int)status;
        return ctx.Response.WriteAsJsonAsync(ApiResponse.Fail(message, errors, code));
    }
}
