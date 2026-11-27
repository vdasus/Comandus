using System.Text.RegularExpressions;
using Comandus;

namespace BlazorLiveForm;

public enum PolicyType { CivilLiability, Casco, Travel }

public enum Risk { Low, Medium, High }

/// <summary>The quick-entry schema. Built once: a schema set is immutable and thread-safe.</summary>
public static class Policy
{
    private const string PLATE = "[A-Z]{3}[0-9]{3}";

    // Lets a half-typed plate show as "still typing" instead of "invalid".
    private static readonly Regex PlatePrefix = new("^(?:[A-Z]{0,2}|[A-Z]{3}[0-9]{0,2})$", RegexOptions.IgnoreCase);

    public static readonly Field<string> PersonalCode;
    public static readonly Field<string> Plate;
    public static readonly Field<PolicyType> Type;
    public static readonly Field<Money> Sum;
    public static readonly Field<Risk> RiskLevel;
    public static readonly SchemaSet Set;

    static Policy()
    {
        var set = SchemaSet.Create();
        var s = set.Schema("policy");
        PersonalCode = s.Key("AK").Digits(11).Named("PersonalCode").Required();
        Plate = s.Key("NR").Regex(PLATE, m => m.Value.ToUpperInvariant(), RegexOptions.IgnoreCase, rest => PlatePrefix.IsMatch(rest.TrimEnd())).Named("Plate");
        Type = s.Key("TP").Lookup(("VCA", PolicyType.CivilLiability), ("KASKO", PolicyType.Casco), ("KEL", PolicyType.Travel)).Named("PolicyType").Required();
        Sum = s.Key("SUM").Money("EUR", new Dictionary<string, string> { ["E"] = "EUR", ["U"] = "USD" }).Named("Sum");
        RiskLevel = s.Key("R").Lookup(("1", Risk.Low), ("2", Risk.Medium), ("3", Risk.High)).Named("Risk");
        Set = set.Build();
    }
}

/// <summary>The form the operator fills. Property names match field names, so <c>BindTo</c> fills them.</summary>
public sealed class PolicyForm
{
    public string? PersonalCode { get; set; }
    public string? Plate { get; set; }
    public PolicyType? PolicyType { get; set; }
    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    public Risk? Risk { get; set; }

    /// <summary>Empties the properties filled by the field.</summary>
    public void Clear(Field field)
    {
        if (field == Policy.PersonalCode) PersonalCode = null;
        else if (field == Policy.Plate) Plate = null;
        else if (field == Policy.Type) PolicyType = null;
        else if (field == Policy.Sum) (Amount, Currency) = (null, null);
        else if (field == Policy.RiskLevel) Risk = null;
    }
}
