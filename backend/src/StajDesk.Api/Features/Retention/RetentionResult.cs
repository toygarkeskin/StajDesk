namespace StajDesk.Api.Features;

/// <param name="Counts">Kayıt türü → silinen (önizlemede silinecek) kayıt sayısı; yalnızca sıfırdan büyük olanlar.</param>
/// <param name="Complete">false: en az bir tür temizlenemedi, yeniden denenmeli.</param>
public record RetentionResult(IReadOnlyDictionary<string, int> Counts, bool Complete);
