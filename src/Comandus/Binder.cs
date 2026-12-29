using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;

namespace Comandus;

internal static class Binder
{
    public static void Bind(ParseResult result, object target)
    {
        if (result.Schema == null) return;
        var properties = target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.GetIndexParameters().Length == 0).ToArray();
        foreach (var field in result.Schema.Fields)
        {
            var values = result.Values(field);
            if (values.Count == 0) continue;
            var property = Find(properties, field);
            if (property == null) continue;
            property.SetValue(target, field.IsMany ? ToCollection(values, property, field) : Convert(values[0], property.PropertyType, property, field));
        }
    }

    private static PropertyInfo? Find(PropertyInfo[] properties, Field field)
    {
        var marked = properties.FirstOrDefault(p => p.GetCustomAttribute<ComandusAttribute>() is { } a && ParseResult.Matches(field, a.Field));
        if (marked != null) return marked;
        return properties.FirstOrDefault(p => p.GetCustomAttribute<ComandusAttribute>() == null && ParseResult.Matches(field, p.Name));
    }

    private static object? ToCollection(IReadOnlyList<object?> values, PropertyInfo property, Field field)
    {
        var type = property.PropertyType;
        var element = ElementType(type);
        if (element == null) return Convert(values[0], type, property, field);
        var converted = values.Select(v => Convert(v, element, property, field)).ToArray();
        if (type.IsArray)
        {
            var array = Array.CreateInstance(element, converted.Length);
            for (var i = 0; i < converted.Length; i++) array.SetValue(converted[i], i);
            return array;
        }
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
        foreach (var v in converted) list.Add(v);
        return list;
    }

    private static Type? ElementType(Type type)
    {
        if (type.IsArray) return type.GetElementType();
        if (!type.IsGenericType) return null;
        var definition = type.GetGenericTypeDefinition();
        return definition == typeof(List<>) || definition == typeof(IList<>) || definition == typeof(ICollection<>)
            || definition == typeof(IEnumerable<>) || definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>)
            ? type.GetGenericArguments()[0]
            : null;
    }

    private static object? Convert(object? value, Type target, PropertyInfo property, Field field)
    {
        if (value == null || target.IsInstanceOfType(value)) return value;
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (type.IsInstanceOfType(value)) return value;
        try
        {
            if (type == typeof(string)) return System.Convert.ToString(value, CultureInfo.InvariantCulture);
            if (type.IsEnum && value is string name)
            {
                // Only a member name binds: Enum.Parse also accepts numbers ("99") and lists ("R1,Kasko").
                var member = Enum.GetNames(type).FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                return member != null ? Enum.Parse(type, member) : throw Error(value, target, property, field, null);
            }
            // ChangeType reads ',' as a thousands separator ("1,5" to 15); the parser reads it as a decimal separator.
            if (value is string text && text.IndexOf(',') >= 0 && (type == typeof(decimal) || type == typeof(double) || type == typeof(float)))
                throw Error(value, target, property, field, null);
            // ChangeType reads "03.04.2026" month first; only year-month-day has one reading.
            if (value is string date && type == typeof(DateTime) && !StartsWithIsoDate(date))
                throw Error(value, target, property, field, null);
            if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(type))
            {
                var converted = System.Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
                // ChangeType rounds silently (2.5m to int gives 2); a value that does not convert back was changed.
                // Strings are exempt: Digits "0123" to int is a wanted conversion.
                if (value is not string && !Equals(System.Convert.ChangeType(converted, value.GetType(), CultureInfo.InvariantCulture), value))
                    throw Error(value, target, property, field, null);
                // "1e400" becomes Infinity on .NET, while .NET Framework throws.
                if (value is string && (converted is double d && (double.IsNaN(d) || double.IsInfinity(d)) || converted is float f && (float.IsNaN(f) || float.IsInfinity(f))))
                    throw Error(value, target, property, field, null);
                if (value is string typed && IsChanged(typed, converted)) throw Error(value, target, property, field, null);
                return converted;
            }
        }
        catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            throw Error(value, target, property, field, e);
        }
        throw Error(value, target, property, field, null);
    }

    // Text that ChangeType accepts but does not keep: digits rounded away, or a date moved to the machine's time zone.
    private static bool IsChanged(string text, object converted) => converted switch
    {
        decimal => !Matchers.FitsDecimal(text.Trim().TrimStart('+', '-')),
        double d => IsOtherWholeNumber(text, d),
        float f => IsOtherWholeNumber(text, f),
        DateTime date => date.Kind != DateTimeKind.Unspecified,
        _ => false,
    };

    // Whole numbers only: a fraction such as 0.1 is never exact in binary.
    private static bool IsOtherWholeNumber(string text, double converted) =>
        BigInteger.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole) && whole != new BigInteger(converted);

    private static bool StartsWithIsoDate(string text) =>
        text.Length >= 10 && DateTime.TryParseExact(text.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static InvalidOperationException Error(object value, Type target, PropertyInfo property, Field field, Exception? inner) =>
        new($"Cannot bind field '{field.DisplayName}' value '{System.Convert.ToString(value, CultureInfo.InvariantCulture)}' ({value.GetType().Name}) to {property.DeclaringType?.Name}.{property.Name} ({target.Name}).", inner);
}
