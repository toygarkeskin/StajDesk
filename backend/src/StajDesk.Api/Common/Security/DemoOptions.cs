using StajDesk.Domain;

namespace StajDesk.Api.Common;

/// <summary>
/// Herkese açık tanıtım kurulumu için salt okunur demo girişi. Varsayılan olarak kapalıdır.
/// Açıkken <see cref="Email"/> hesabının her oturumu (hangi yolla açılırsa açılsın) salt okunurdur.
/// </summary>
public class DemoOptions
{
    public bool Enabled { get; set; }
    public string Email { get; set; } = "calisan@devoplus.local";

    public bool IsDemo(User user) => Enabled && string.Equals(user.Email, Email.Trim(), StringComparison.OrdinalIgnoreCase);
}