using StajDesk.Infrastructure.Security;

namespace StajDesk.Tests;

public class EncryptionKeyCheckTests
{
    private static FieldCrypto Crypto(byte fill, int version = 1) =>
        new(new Dictionary<int, byte[]> { [version] = Enumerable.Repeat(fill, 32).ToArray() }, version);

    [Fact]
    public void Dogru_anahtar_ve_duz_eski_kayit_kabul_edilir()
    {
        var crypto = Crypto(1);
        FieldEncryptionMigrator.EnsureReadable(crypto,
            [(crypto.Encrypt("0555", "User.Phone"), "User.Phone"), ("düz eski kayıt", "User.Bio")]);
    }

    [Theory]
    [InlineData(2, 1)] // aynı sürüm, farklı anahtar
    [InlineData(1, 2)] // verinin anahtar sürümü yapılandırmada yok
    public void Uyusmayan_anahtar_anlasilir_hatayla_durdurur(byte fill, int version)
    {
        var stored = Crypto(1).Encrypt("0555", "User.Phone");

        var ex = Assert.Throws<InvalidOperationException>(
            () => FieldEncryptionMigrator.EnsureReadable(Crypto(fill, version), [(stored, "User.Phone")]));

        Assert.Contains("ENCRYPTION_KEY", ex.Message);
    }
}
