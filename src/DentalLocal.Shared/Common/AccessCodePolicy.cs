namespace DentalLocal.Shared.Common;

/// <summary>
/// Проверка кода доступа (PIN) на «слабость» — сверх минимальной длины (<see cref="DentalConstants.MinAccessCodeLength"/>).
/// Используется и на сервере (FluentValidation), и на клиенте (мгновенная подсказка до отправки запроса) —
/// поэтому живёт в Shared, а не в Application (см. п. A1.2 аудита безопасности).
/// </summary>
public static class AccessCodePolicy
{
    // Самые частые PIN по открытым исследованиям утечек + тривиальные для локальной клиники комбинации.
    private static readonly HashSet<string> Blacklist =
    [
        "000000", "111111", "222222", "333333", "444444", "555555",
        "666666", "777777", "888888", "999999",
        "123456", "654321", "123123", "112233",
        "121212", "101010", "010101",
        "123321", "696969", "159753", "789456",
    ];

    /// <summary>true, если код слишком слаб для использования (в блэклисте, все цифры одинаковые,
    /// либо строго возрастающая/убывающая последовательность цифр).</summary>
    public static bool IsWeak(string code)
    {
        if (string.IsNullOrEmpty(code))
            return true;

        if (Blacklist.Contains(code))
            return true;

        if (!code.All(char.IsDigit))
            return false;

        if (IsAllSameDigit(code) || IsSequential(code))
            return true;

        return false;
    }

    private static bool IsAllSameDigit(string code) => code.Distinct().Count() == 1;

    private static bool IsSequential(string code)
    {
        var ascending = true;
        var descending = true;

        for (var i = 1; i < code.Length; i++)
        {
            var diff = code[i] - code[i - 1];
            if (diff != 1) ascending = false;
            if (diff != -1) descending = false;
        }

        return ascending || descending;
    }
}
