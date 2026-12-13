using System.Net.Sockets;
using System.Text.Json;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Tests;

public class DeliveryPolicyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Altyapi_kesintisinde_mesaj_olu_kuyruga_gitmez_beklenip_yeniden_denenir(bool redelivered)
    {
        // Veritabanı kapalıyken gelen hata sarmalanmış olabilir: zincirin tamamına bakılır.
        var error = new InvalidOperationException("sarmalayıcı", new SocketException((int)SocketError.ConnectionRefused));

        var decision = DeliveryPolicy.OnFailure(error, redelivered);

        Assert.True(decision.Requeue);
        Assert.Equal(DeliveryPolicy.TransientDelay, decision.Delay);
    }

    [Fact]
    public void Zaman_asimi_gecicidir() => Assert.True(DeliveryPolicy.OnFailure(new TimeoutException(), redelivered: true).Requeue);

    [Fact]
    public void Bozuk_mesaj_bir_kez_denenir_sonra_olu_kuyruga_gider()
    {
        var first = DeliveryPolicy.OnFailure(new JsonException(), redelivered: false);
        var second = DeliveryPolicy.OnFailure(new JsonException(), redelivered: true);

        Assert.True(first.Requeue);
        Assert.Equal(TimeSpan.Zero, first.Delay);
        Assert.False(second.Requeue);
    }
}
