namespace StajDesk.Api.Features;

/// <summary>Yeni yılın izin bakiyelerini açar ve yıl içinde kıdemi dolanların hakkını yükseltir: uygulama açılırken ve 15 dakikada bir bakar.</summary>
public class LeaveYearService(IServiceScopeFactory scopes, ILogger<LeaveYearService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var leave = scope.ServiceProvider.GetRequiredService<LeaveService>();
                await leave.OpenYearAsync(stoppingToken);
                await leave.RaiseEntitlementsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Ör. ikinci bir API kopyası aynı anda açtı (benzersizlik ihlali): sonraki turda yeniden bakılır
                logger.LogWarning("İzin bakiyeleri güncellenemedi, yeniden denenecek: {Error}", ex.Message);
            }
            await Task.Delay(Interval, stoppingToken);
        }
    }
}
