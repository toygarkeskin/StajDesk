using Microsoft.Extensions.Options;
using StajDesk.Domain;

namespace StajDesk.Api.Features;

/// <summary>
/// Saklama temizliğini günde bir kez, Türkiye saatiyle 03.00'ten sonra çalıştırır. Sistem gece kapalıysa açılınca çalışır.
/// Yeniden başlatmada aynı gün bir kez daha çalışabilir; süresi dolan kayıt kalmadığı için etkisizdir.
/// </summary>
public class RetentionJob(IServiceScopeFactory scopes, IOptions<RetentionOptions> options, TimeProvider clock, ILogger<RetentionJob> logger) : BackgroundService
{
    private const int StartHour = 3;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    public static bool IsDue(DateTime nowUtc, DateOnly? lastRun) =>
        BusinessTime.DateOf(nowUtc) != lastRun && BusinessTime.ToLocal(nowUtc).Hour >= StartHour;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.Mode == RetentionMode.Off) return;
        DateOnly? lastRun = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            if (IsDue(now, lastRun))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<RetentionService>().RunAsync(stoppingToken);
                    if (result.Complete) lastRun = BusinessTime.DateOf(now);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning("Saklama temizliği başarısız, yeniden denenecek: {Error}", ex.Message);
                }
            }
            await Task.Delay(Interval, stoppingToken);
        }
    }
}
