using Serilog;
using Serilog.Core;
using Serilog.Events;
using StajDesk.Api.Common.Http;

namespace StajDesk.Tests;

public class LogTextTests
{
    [Theory]
    [InlineData("/api/x\r\n[12:00:00 INF] sahte satır", "/api/x  [12:00:00 INF] sahte satır")]
    [InlineData("a\nb\rc", "a b c")]
    [InlineData("temiz", "temiz")]
    [InlineData(null, "")]
    public void Satir_sonlari_gunluge_gecmez(string? input, string expected) => Assert.Equal(expected, LogText.Clean(input));

    private sealed class Capture : ILogEventSink
    {
        public LogEvent? Last;
        public void Emit(LogEvent logEvent) => Last = logEvent;
    }

    [Fact]
    public void Zenginlestirici_her_olaydaki_metni_tek_satirda_tutar()
    {
        var sink = new Capture();
        using var log = new LoggerConfiguration().Enrich.With<SingleLineEnricher>().WriteTo.Sink(sink).CreateLogger();

        log.Information("HTTP {RequestPath} {Status}", "/api/yok\r\nSAHTE", 404);

        var message = sink.Last!.RenderMessage();
        Assert.DoesNotContain('\n', message);
        Assert.DoesNotContain('\r', message);
        Assert.Contains("404", message);
    }
}
