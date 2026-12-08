using Serilog.Core;
using Serilog.Events;

namespace StajDesk.Api.Common.Http;

/// <summary>
/// Kullanıcıdan gelen metni günlüğe yazmadan önce satır sonlarından arındırır. Konsol şablonu metinleri ham yazdığı için
/// (<c>{Message:lj}</c>) istek yolu gibi bir değerdeki satır sonu, günlüğe sahte satır eklemeye yarardı (log forging).
/// </summary>
public static class LogText
{
    public static string Clean(string? value) => (value ?? "").Replace("\r", " ").Replace("\n", " ");
}

/// <summary>
/// Aynı korumayı her günlük olayına uygular: istek günlüğü (<c>UseSerilogRequestLogging</c>) gibi uygulama kodunun
/// yazmadığı satırlarda da kullanıcı metni tek satırda kalır.
/// </summary>
public sealed class SingleLineEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        List<LogEventProperty>? changed = null;
        foreach (var (name, value) in logEvent.Properties)
        {
            if (value is not ScalarValue { Value: string or PathString } scalar) continue;
            var text = scalar.Value!.ToString()!;
            if (text.AsSpan().IndexOfAny('\r', '\n') < 0) continue;
            (changed ??= []).Add(new LogEventProperty(name, new ScalarValue(LogText.Clean(text))));
        }
        if (changed is null) return;
        foreach (var property in changed) logEvent.AddOrUpdateProperty(property);
    }
}
