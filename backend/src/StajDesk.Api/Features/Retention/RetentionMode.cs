namespace StajDesk.Api.Features;

public enum RetentionMode
{
    /// <summary>Temizlik çalışmaz (varsayılan).</summary>
    Off,
    /// <summary>Hiçbir şey silinmez; süresi dolan kayıtların sayısı günlüğe yazılır.</summary>
    Preview,
    /// <summary>Süresi dolan kayıtlar kalıcı olarak silinir.</summary>
    Delete,
}
