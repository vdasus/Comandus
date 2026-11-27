using Comandus;

namespace BlazorLiveForm;

public enum PolicyType { CivilLiability, Casco, Travel }

public enum Risk { Low, Medium, High }

/// <summary>The quick-entry schema. Built once: a schema set is immutable and thread-safe.</summary>
public static class Policy
{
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
        Plate = Lithuania.Plate(s.Key("NR")).Named("Plate");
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
    public void Clear(Field field) => CopyFrom(new PolicyForm(), field);

    /// <summary>Copies the properties filled by the field from <paramref name="other"/>.</summary>
    public void CopyFrom(PolicyForm other, Field field)
    {
        if (field == Policy.PersonalCode) PersonalCode = other.PersonalCode;
        else if (field == Policy.Plate) Plate = other.Plate;
        else if (field == Policy.Type) PolicyType = other.PolicyType;
        else if (field == Policy.Sum) (Amount, Currency) = (other.Amount, other.Currency);
        else if (field == Policy.RiskLevel) Risk = other.Risk;
    }
}
