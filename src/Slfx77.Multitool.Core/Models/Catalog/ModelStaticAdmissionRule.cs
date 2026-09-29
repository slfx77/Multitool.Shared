// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Describes a conditional implementation rule independently of any document's measured fidelity.</summary>
/// <remarks>No fidelity outcome or element identity is implied. Actual inputs still require recognition and admission.</remarks>
public sealed class ModelStaticAdmissionRule
{
    /// <summary>The inclusive maximum invariant rule-identity length in UTF-16 characters.</summary>
    public const int MaximumIdLength = 256;

    /// <summary>The inclusive maximum length of one descriptive field in UTF-16 characters.</summary>
    public const int MaximumTextLength = 8192;

    /// <summary>Retains a bounded stable identity and the exact condition and implementation description.</summary>
    /// <param name="id">The nonblank ordinal identity, without trimming or case folding.</param>
    /// <param name="condition">The condition under which the stated behavior applies.</param>
    /// <param name="handling">The implemented behavior, limitation or required further assessment.</param>
    /// <exception cref="ArgumentException">A field is null, blank or exceeds its declared bound.</exception>
    public ModelStaticAdmissionRule(string id, string condition, string handling)
    {
        ModelFormatMetadataGuard.Text(id, nameof(id), MaximumIdLength);
        ModelFormatMetadataGuard.Text(condition, nameof(condition));
        ModelFormatMetadataGuard.Text(handling, nameof(handling));
        Id = id;
        Condition = condition;
        Handling = handling;
    }

    /// <summary>The exact invariant identity within one reader's or writer's static table.</summary>
    public string Id { get; }

    /// <summary>The source or document condition to which the behavior applies.</summary>
    public string Condition { get; }

    /// <summary>The implemented handling without a per-document fidelity claim.</summary>
    public string Handling { get; }
}
