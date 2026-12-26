namespace Consolette;

/// <summary>
/// Which form of a word stands at a number: 0 is the first one. English has two (1 row, 2 rows), other languages have one, three or
/// four. A language that is not here counts like English.
/// </summary>
internal static class PluralForms
{
    public static Func<long, int> Of(string language) => language.Split('-')[0] switch
    {
        "hr" or "sr" or "bs" or "ru" or "uk" or "be" => Slavic,
        "pl" => number => number == 1 ? 0 : IsFew(number) ? 1 : 2,
        "cs" or "sk" => number => number switch { 1 => 0, 2 or 3 or 4 => 1, _ => 2 },
        "sl" => number => (number % 100) switch { 1 => 0, 2 => 1, 3 or 4 => 2, _ => 3 },
        "fr" => number => number is 0 or 1 ? 0 : 1,
        "tr" or "hu" or "ja" or "zh" or "ko" or "id" or "vi" or "th" => _ => 0,
        _ => number => number == 1 ? 0 : 1,
    };

    private static int Slavic(long number) => number % 10 == 1 && number % 100 != 11 ? 0 : IsFew(number) ? 1 : 2;

    private static bool IsFew(long number) => number % 10 is >= 2 and <= 4 && number % 100 is not (>= 12 and <= 14);
}
