// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Owns a bounded static reader description without a source, parser or lookup callback.</summary>
public sealed class ModelSourceFormatMetadata
{
    /// <summary>The inclusive maximum number of supported-variant descriptions.</summary>
    public const int MaximumVariants = 64;

    /// <summary>The inclusive maximum number of conditional admission rules.</summary>
    public const int MaximumRules = 256;

    /// <summary>Snapshots implemented variants and conditions while retaining explicit unit provenance.</summary>
    /// <param name="displayName">The bounded human-readable format label.</param>
    /// <param name="supportedVariants">Actual implemented revisions or header/layout restrictions, in declared order.</param>
    /// <param name="defaultUnits">The reader's default unit declaration; Unknown is not a claim of meters.</param>
    /// <param name="unitPolicy">How source values or explicit options can determine per-document units.</param>
    /// <param name="admissionRules">Conditional handling and limitations, without a per-document fidelity claim.</param>
    /// <exception cref="ArgumentException">Required metadata is absent, duplicated or exceeds its declared bounds.</exception>
    public ModelSourceFormatMetadata(string displayName, IEnumerable<string> supportedVariants, SceneUnits defaultUnits,
        string unitPolicy, IEnumerable<ModelStaticAdmissionRule> admissionRules)
    {
        ModelFormatMetadataGuard.Text(displayName, nameof(displayName));
        ArgumentNullException.ThrowIfNull(defaultUnits);
        ModelFormatMetadataGuard.Text(unitPolicy, nameof(unitPolicy));
        if (defaultUnits.Evidence is { Length: > ModelStaticAdmissionRule.MaximumTextLength })
        {
            throw new ArgumentOutOfRangeException(nameof(defaultUnits),
                "Unit evidence exceeds the format metadata text limit.");
        }

        DisplayName = displayName;
        SupportedVariants = ModelFormatMetadataGuard.Variants(supportedVariants);
        DefaultUnits = defaultUnits;
        UnitPolicy = unitPolicy;
        AdmissionRules = ModelFormatMetadataGuard.Rules(admissionRules);
    }

    /// <summary>The exact declared format label.</summary>
    public string DisplayName { get; }

    /// <summary>The immutable implemented variant descriptions, without extension-based recognition claims.</summary>
    public IReadOnlyList<string> SupportedVariants { get; }

    /// <summary>The default unit value and provenance, independent of arithmetic fallback.</summary>
    public SceneUnits DefaultUnits { get; }

    /// <summary>The conditions for establishing per-document units.</summary>
    public string UnitPolicy { get; }

    /// <summary>The immutable conditional reader admission table.</summary>
    public IReadOnlyList<ModelStaticAdmissionRule> AdmissionRules { get; }
}
