using System.Collections.Concurrent;

namespace StajDesk.Api.Common;

/// <summary>
/// "Önce denetle, sonra yaz" işlemlerini aynı anahtar için sıraya sokar (çakışan izin, çift ciro, lisans adedi …).
/// Süreç içidir: tek API kopyası varsayılır (bkz. docs/known-issues.md O-06). Anahtarlar sınırlı sayıda olmalıdır; girdiler silinmez.
/// </summary>
public static class KeyedLock
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new();

    public static async Task<IDisposable> AcquireAsync(string key, CancellationToken ct)
    {
        var gate = Gates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        return new Releaser(gate);
    }

    private sealed class Releaser(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
}
