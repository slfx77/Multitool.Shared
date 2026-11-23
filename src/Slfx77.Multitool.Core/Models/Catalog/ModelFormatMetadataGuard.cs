// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Bounds catalog descriptor snapshots before retaining lazy producer results.</summary>
internal static class ModelFormatMetadataGuard
{
    /// <summary>Checks nonblank text while preserving its exact spelling and whitespace.</summary>
    /// <param name="value">The text to retain.</param>
    /// <param name="parameterName">The originating argument.</param>
    /// <param name="maximumLength">The inclusive UTF-16 character limit.</param>
    /// <exception cref="ArgumentException">The text is null, blank or too long.</exception>
    internal static void Text(string value, string parameterName,
        int maximumLength = ModelStaticAdmissionRule.MaximumTextLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Length > maximumLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Format metadata text exceeds its declared limit.");
        }
    }

    /// <summary>Copies at most the declared number of nonblank variant descriptions.</summary>
    /// <param name="variants">A borrowed, possibly lazy source; enumeration stops at the first excessive entry.</param>
    /// <returns>An immutable ordered snapshot.</returns>
    /// <exception cref="ArgumentException">The sequence is null or contains blank, excessive or oversized entries.</exception>
    internal static ReadOnlyCollection<string> Variants(IEnumerable<string> variants)
    {
        ArgumentNullException.ThrowIfNull(variants);
        var result = new List<string>();
        foreach (var variant in variants)
        {
            if (result.Count == ModelSourceFormatMetadata.MaximumVariants)
            {
                throw new ArgumentOutOfRangeException(nameof(variants), "Format metadata contains too many variants.");
            }

            Text(variant, nameof(variants));
            result.Add(variant);
        }

        return result.AsReadOnly();
    }

    /// <summary>Copies a bounded rule table while rejecting duplicate exact identities.</summary>
    /// <param name="rules">A borrowed, possibly lazy producer.</param>
    /// <returns>An immutable ordered rule snapshot.</returns>
    /// <exception cref="ArgumentException">The sequence contains null or duplicate rules, or exceeds its count bound.</exception>
    internal static ReadOnlyCollection<ModelStaticAdmissionRule> Rules(IEnumerable<ModelStaticAdmissionRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var result = new List<ModelStaticAdmissionRule>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            if (result.Count == ModelSourceFormatMetadata.MaximumRules)
            {
                throw new ArgumentOutOfRangeException(nameof(rules),
                    "Format metadata contains too many admission rules.");
            }

            if (rule is null || !ids.Add(rule.Id))
            {
                throw new ArgumentException("Static admission rules must be non-null and unique by ordinal identity.",
                    nameof(rules));
            }

            result.Add(rule);
        }

        return result.AsReadOnly();
    }
}
