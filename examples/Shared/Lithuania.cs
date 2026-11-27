using System.Text.RegularExpressions;
using Comandus;

/// <summary>Lithuanian domain rules shared by the policy examples. They live here, not in the library.</summary>
public static class Lithuania
{
    public const int PERSONAL_CODE_LENGTH = 11;

    /// <summary>Car plate: three letters and three digits, e.g. <c>GGG123</c>. Match it with <see cref="PLATE_OPTIONS"/>.</summary>
    public const string PLATE_PATTERN = "[A-Z]{3}[0-9]{3}";

    /// <summary>Plates are case-insensitive: operators type <c>ggg123</c> as often as <c>GGG123</c>.</summary>
    public const RegexOptions PLATE_OPTIONS = RegexOptions.IgnoreCase;

    private static readonly Regex PlatePrefix = new("^(?:[A-Z]{0,3}|[A-Z]{3}[0-9]{0,2})$", PLATE_OPTIONS | RegexOptions.CultureInvariant);

    /// <summary>True while the typed rest of the input can still grow into a plate; lets a UI show "still typing".</summary>
    public static bool IsPlatePrefix(string rest) => PlatePrefix.IsMatch(rest);

    /// <summary>Declares a plate field on <paramref name="start"/>: case-insensitive, value upper-cased, a half-typed plate is incomplete.</summary>
    public static Field<string> Plate(FieldStart start) => start.Regex(PLATE_PATTERN, m => m.Value.ToUpperInvariant(), PLATE_OPTIONS, IsPlatePrefix);

    /// <summary>Reads 11 digits and checks the personal code checksum.</summary>
    public static ValueMatch<string> PersonalCode(ValueContext context)
    {
        var n = 0;
        while (n < PERSONAL_CODE_LENGTH && n < context.Remaining && char.IsAsciiDigit(context.Input[context.Start + n])) n++;

        if (n < PERSONAL_CODE_LENGTH)
            return n == context.Remaining
                ? ValueMatch<string>.Incomplete(n)
                : ValueMatch<string>.Invalid(n, $"expected {PERSONAL_CODE_LENGTH} digits, got {n}");

        var code = context.Input.Substring(context.Start, PERSONAL_CODE_LENGTH);
        return IsValidPersonalCode(code)
            ? ValueMatch<string>.Complete(PERSONAL_CODE_LENGTH, code)
            : ValueMatch<string>.Invalid(PERSONAL_CODE_LENGTH, "personal code checksum does not match");
    }

    public static bool IsValidPersonalCode(string code)
    {
        if (code.Length != PERSONAL_CODE_LENGTH || !code.All(char.IsAsciiDigit)) return false;
        var check = Checksum(code, [1, 2, 3, 4, 5, 6, 7, 8, 9, 1]);
        if (check == 10) check = Checksum(code, [3, 4, 5, 6, 7, 8, 9, 1, 2, 3]);
        if (check == 10) check = 0;
        return check == code[10] - '0';
    }

    private static int Checksum(string code, int[] weights) => weights.Select((w, i) => w * (code[i] - '0')).Sum() % 11;
}
