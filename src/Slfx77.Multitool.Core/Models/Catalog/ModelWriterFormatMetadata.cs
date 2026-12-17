// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Owns a bounded conditional writer description without a plan, executable or document.</summary>
public sealed class ModelWriterFormatMetadata
{
    /// <summary>The inclusive maximum number of conditional admission rules.</summary>
    public const int MaximumRules = ModelSourceFormatMetadata.MaximumRules;

    /// <summary>Snapshots the writer's declared handling without evaluating any input or external dependency.</summary>
    /// <param name="displayName">The bounded format label.</param>
    /// <param name="admissionRules">Actual implemented conditions and handling, in display order.</param>
    /// <exception cref="ArgumentException">Metadata is absent, duplicated or exceeds its declared bounds.</exception>
    public ModelWriterFormatMetadata(string displayName, IEnumerable<ModelStaticAdmissionRule> admissionRules)
    {
        ModelFormatMetadataGuard.Text(displayName, nameof(displayName));
        DisplayName = displayName;
        AdmissionRules = ModelFormatMetadataGuard.Rules(admissionRules);
    }

    /// <summary>The exact declared writer-format label.</summary>
    public string DisplayName { get; }

    /// <summary>The immutable conditional writer admission table.</summary>
    public IReadOnlyList<ModelStaticAdmissionRule> AdmissionRules { get; }
}
