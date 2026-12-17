// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an explicit palette interpretation and its evidence without making the rule executable.</summary>
public sealed class ScenePaletteRule
{
    /// <summary>The maximum UTF-16 length of an invariant rule identity.</summary>
    public const int MaximumIdCharacters = 256;

    /// <summary>The maximum UTF-16 length of optional interpretation evidence.</summary>
    public const int MaximumEvidenceCharacters = 64 * 1024;

    /// <summary>Validates bounded source interpretation metadata while preserving its exact text.</summary>
    /// <param name="id">A nonblank reader-defined rule identity, never a decoder or writer dispatch key.</param>
    /// <param name="provenance">The evidence category supporting this interpretation, including explicit uncertainty.</param>
    /// <param name="evidence">Optional nonblank source evidence, retained without trimming or normalization.</param>
    /// <exception cref="ArgumentException">A required identity or supplied evidence is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An enum is undefined or a text bound is exceeded.</exception>
    public ScenePaletteRule(string id, SceneValueProvenance provenance, string? evidence = null)
    {
        var characters = ScenePaletteValidation.Text(id, nameof(id), MaximumIdCharacters);
        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        if (evidence is not null)
        {
            characters += ScenePaletteValidation.Text(evidence, nameof(evidence), MaximumEvidenceCharacters);
        }

        Id = id;
        Provenance = provenance;
        Evidence = evidence;
        RetainedTextCharacters = characters;
    }

    /// <summary>The exact reader-defined interpretation identity.</summary>
    public string Id { get; }

    /// <summary>The supporting evidence category; an assumption never becomes an authored declaration.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The reader's exact evidence, or null when none is supplied.</summary>
    public string? Evidence { get; }

    /// <summary>The retained UTF-16 text charged to each containing palette declaration.</summary>
    internal long RetainedTextCharacters { get; }
}
