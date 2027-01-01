namespace StajDesk.Domain;

public static class LeaveRules
{
    public static string Label(LeaveType t) => t switch
    {
        LeaveType.Annual => "Yıllık İzin",
        LeaveType.Excuse => "Mazeret İzni",
        LeaveType.Sick => "Hastalık İzni",
        LeaveType.Unpaid => "Ücretsiz İzin",
        LeaveType.Marriage => "Evlilik İzni",
        LeaveType.Bereavement => "Vefat İzni",
        LeaveType.Paternity => "Babalık İzni",
        _ => t.ToString(),
    };

    public static LeaveType? Parse(string? label) =>
        Enum.GetValues<LeaveType>().Cast<LeaveType?>().FirstOrDefault(t => Label(t!.Value) == label || t.ToString() == label);

    // Sabit tarihli resmî tatiller (dini bayramlar yıllara göre değiştiği için ayrıca tanımlanır; kaynak: Diyanet dini günler listesi)
    private static readonly (int Month, int Day)[] FixedHolidays = [(1, 1), (4, 23), (5, 1), (5, 19), (7, 15), (8, 30), (10, 29)];
    private static readonly HashSet<DateOnly> MovableHolidays =
    [
        // 2026 Ramazan Bayramı ve Kurban Bayramı
        new(2026, 3, 20), new(2026, 3, 21), new(2026, 3, 22),
        new(2026, 5, 27), new(2026, 5, 28), new(2026, 5, 29), new(2026, 5, 30),
        // 2027
        new(2027, 3, 9), new(2027, 3, 10), new(2027, 3, 11),
        new(2027, 5, 16), new(2027, 5, 17), new(2027, 5, 18), new(2027, 5, 19),
        // 2028
        new(2028, 2, 26), new(2028, 2, 27), new(2028, 2, 28),
        new(2028, 5, 5), new(2028, 5, 6), new(2028, 5, 7), new(2028, 5, 8),
        // 2029
        new(2029, 2, 14), new(2029, 2, 15), new(2029, 2, 16),
        new(2029, 4, 24), new(2029, 4, 25), new(2029, 4, 26), new(2029, 4, 27),
        // 2030
        new(2030, 2, 4), new(2030, 2, 5), new(2030, 2, 6),
        new(2030, 4, 13), new(2030, 4, 14), new(2030, 4, 15), new(2030, 4, 16),
        // 2031
        new(2031, 1, 24), new(2031, 1, 25), new(2031, 1, 26),
        new(2031, 4, 2), new(2031, 4, 3), new(2031, 4, 4), new(2031, 4, 5),
        // 2032
        new(2032, 1, 14), new(2032, 1, 15), new(2032, 1, 16),
        new(2032, 3, 22), new(2032, 3, 23), new(2032, 3, 24), new(2032, 3, 25),
        // 2033
        new(2033, 1, 2), new(2033, 1, 3), new(2033, 1, 4), new(2033, 12, 23), new(2033, 12, 24), new(2033, 12, 25),
        new(2033, 3, 11), new(2033, 3, 12), new(2033, 3, 13), new(2033, 3, 14),
    ];

    /// <summary>Dini bayram tarihleri bu yılın sonuna kadar tanımlıdır; sonrası için iş günü hesaplanamaz.</summary>
    public const int LastHolidayYear = 2033;

    public static bool IsHoliday(DateOnly d) => FixedHolidays.Contains((d.Month, d.Day)) || MovableHolidays.Contains(d);

    /// <summary>Hafta sonu ve resmî tatiller hariç iş günü sayısı.</summary>
    public static int WorkingDays(DateOnly start, DateOnly end)
    {
        if (end < start) return 0;
        var days = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !IsHoliday(d)) days++;
        return days;
    }

    /// <summary>
    /// Yıllık iznin hangi yılın bakiyesinden kullanılacağı: ileri bir yılın bakiyesi tanımlıysa o yıl, değilse bu yıl.
    /// (Henüz tanımlanmamış bir yılın izni, hakkı 0 olan yeni bir bakiye açıp negatife düşürmez; bu yılın hakkından kullanılır.)
    /// Geçmiş yılın izni de bu yıldan düşer: geçmiş yıldan kalan günler bu yıla devretmiştir, eski bakiyeden düşmek aynı günü iki kez kullandırırdı.
    /// </summary>
    public static int ChargeYear(int startYear, int currentYear, bool startYearHasBalance) =>
        startYear > currentYear && startYearHasBalance ? startYear : currentYear;

    /// <summary>4857 sayılı İş Kanunu md. 53'e göre kıdeme bağlı yıllık izin hakkı.</summary>
    public static int AnnualEntitlement(DateOnly? hireDate, DateOnly asOf)
    {
        if (hireDate is null) return 14;
        var years = asOf.Year - hireDate.Value.Year - (asOf < hireDate.Value.AddYears(asOf.Year - hireDate.Value.Year) ? 1 : 0);
        return years switch { < 1 => 0, < 5 => 14, < 15 => 20, _ => 26 };
    }

    /// <summary>Bu yılın işe giriş yıldönümü geçtiyse ve hak kademesini değiştirdiyse eski ve yeni hak; değilse null.</summary>
    public static (int From, int To)? EntitlementChange(DateOnly hireDate, DateOnly today)
    {
        if (hireDate.Year >= today.Year) return null;
        var (from, to) = (AnnualEntitlement(hireDate, new DateOnly(today.Year, 1, 1).AddDays(-1)), AnnualEntitlement(hireDate, today));
        return from == to ? null : (from, to);
    }
}
