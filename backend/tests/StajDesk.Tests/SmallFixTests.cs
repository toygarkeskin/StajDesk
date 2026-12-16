using StajDesk.Api.Common;
using StajDesk.Domain;

namespace StajDesk.Tests;

public class SmallFixTests
{
    [Theory]
    [InlineData(2028, 2, 26)]
    [InlineData(2029, 4, 24)]
    [InlineData(2030, 2, 4)]
    [InlineData(2031, 1, 24)]
    [InlineData(2032, 3, 22)]
    [InlineData(2033, 12, 23)]
    public void Dini_bayramlar_2033_sonuna_kadar_tatildir(int y, int m, int d) => Assert.True(LeaveRules.IsHoliday(new DateOnly(y, m, d)));

    [Fact]
    public async Task Ayni_anahtar_siraya_girer_farkli_anahtar_beklemez()
    {
        var first = await KeyedLock.AcquireAsync("test:a", default);
        var second = KeyedLock.AcquireAsync("test:a", default);
        var other = await KeyedLock.AcquireAsync("test:b", default).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(second.IsCompleted);

        first.Dispose();

        (await second.WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
        other.Dispose();
    }
}
