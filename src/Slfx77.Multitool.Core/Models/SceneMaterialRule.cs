// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>A reader-declared rule identity and its evidence; never a dispatch key for Shared's own math.</summary>
/// <remarks>
///     The identifier names the source engine's operation, such as a shading model, a blend mode or a coordinate
///     generator, so that a per-game evaluator can reproduce it and every writer can report it. Shared evaluates only
///     the operators it defines; the provenance states whether those operators are known to reproduce the engine's
///     arithmetic (ReverseEngineered) or are a working assumption (Assumed). Record equality compares Id, Provenance
///     and Evidence ordinally, so declarations that hold a rule (a generator, and through it a texture layer) compare
///     by value.
/// </remarks>
public sealed record SceneMaterialRule
{
    /// <summary>The inclusive UTF-16 character limit for the identifier.</summary>
    public const int MaximumIdCharacters = 256;

    /// <summary>The inclusive UTF-16 character limit for the evidence.</summary>
    public const int MaximumEvidenceCharacters = 64 * 1024;

    /// <summary>Retains an exact rule identity, its provenance and optional evidence without interpreting them.</summary>
    /// <param name="id">A nonblank reader-defined identifier, such as "bmt.starfield.ce2/4LayerStandard".</param>
    /// <param name="provenance">How the reader established that Shared's declared operators reproduce the rule.</param>
    /// <param name="evidence">Optional nonblank evidence, retained verbatim; null when none is stated.</param>
    /// <exception cref="ArgumentNullException">The identifier is null.</exception>
    /// <exception cref="ArgumentException">The identifier is blank, or the evidence is present but blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The provenance is undefined or a text value exceeds its limit.</exception>
    public SceneMaterialRule(string id, SceneValueProvenance provenance, string? evidence = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.Length > MaximumIdCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "A rule identifier exceeds its character limit.");
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        if (evidence is not null)
        {
            if (string.IsNullOrWhiteSpace(evidence))
            {
                throw new ArgumentException("Rule evidence must be null or contain text.", nameof(evidence));
            }

            if (evidence.Length > MaximumEvidenceCharacters)
            {
                throw new ArgumentOutOfRangeException(nameof(evidence), "Rule evidence exceeds its character limit.");
            }
        }

        Id = id;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The exact reader-defined rule identifier.</summary>
    public string Id { get; }

    /// <summary>Whether Shared's declared operators are known to reproduce the rule or are assumed to.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The exact optional evidence supporting the provenance.</summary>
    public string? Evidence { get; }
}
