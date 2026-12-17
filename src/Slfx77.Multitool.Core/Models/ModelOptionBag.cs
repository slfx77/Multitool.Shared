using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Copies bounded adapter options without interpreting their invariant keys or values.</summary>
public static class ModelOptionBag
{
    /// <summary>Owns an ordinal snapshot so later caller mutations cannot alter an admitted operation.</summary>
    /// <param name="values">Optional options; null supplies an empty snapshot.</param>
    /// <returns>A read-only dictionary retaining exact strings.</returns>
    /// <exception cref="ArgumentException">An entry is null, blank, duplicated or exceeds the bounded option budget.</exception>
    public static IReadOnlyDictionary<string, string> Copy(IReadOnlyDictionary<string, string>? values)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        var characters = 0;
        if (values is not null)
        {
            foreach (var pair in values)
            {
                if (copy.Count == 256 || string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 256 ||
                    pair.Value is null || pair.Value.Length > 32768 ||
                    (characters += pair.Key.Length + pair.Value.Length) > 1024 * 1024 ||
                    !copy.TryAdd(pair.Key, pair.Value))
                {
                    throw new ArgumentException("Model options contain an invalid, duplicate or oversized entry.",
                        nameof(values));
                }
            }
        }

        return new ReadOnlyDictionary<string, string>(copy);
    }
}
