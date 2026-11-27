using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
            if (type.IsEnum && value is string name) return Enum.Parse(type, name, ignoreCase: true);
            if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(type))
            {
                var converted = System.Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
                // ChangeType rounds silently (2.5m to int gives 2); a value that does not convert back was changed.
                // Strings are exempt: Digits "0123" to int is a wanted conversion.
                if (value is not string && !Equals(System.Convert.ChangeType(converted, value.GetType(), CultureInfo.InvariantCulture), value))
                    throw Error(value, target, property, field, null);
                return converted;
            }
        }
        catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            throw Error(value, target, property, field, e);
        }
        throw Error(value, target, property, field, null);
    }

    private static InvalidOperationException Error(object value, Type target, PropertyInfo property, Field field, Exception? inner) =>
        new($"Cannot bind field '{field.DisplayName}' value '{System.Convert.ToString(value, CultureInfo.InvariantCulture)}' ({value.GetType().Name}) to {property.DeclaringType?.Name}.{property.Name} ({target.Name}).", inner);
}
