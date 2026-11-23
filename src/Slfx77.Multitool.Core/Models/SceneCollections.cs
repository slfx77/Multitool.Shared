using System.Collections.ObjectModel;
using System.Text.Json;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Creates owned snapshots for the immutable scene contracts.</summary>
internal static class SceneCollections
{
    /// <summary>Copies a sequence and rejects null object entries.</summary>
    internal static ReadOnlyCollection<T> Copy<T>(IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        if (copy.Any(static value => value is null))
        {
            throw new ArgumentException("Scene collections cannot contain null entries.", nameof(values));
        }

        return Array.AsReadOnly(copy);
    }

    /// <summary>Validates object-shaped extras and retains an independent immutable JSON representation.</summary>
    internal static string? Extras(string? json)
    {
        if (json is null)
        {
            return null;
        }

        using var parsed = JsonDocument.Parse(json);
        if (parsed.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Scene extras must be a JSON object.", nameof(json));
        }

        return parsed.RootElement.GetRawText();
    }
}
