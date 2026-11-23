// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One exact source parameter kept for a per-game evaluator; Shared never interprets it.</summary>
/// <remarks>
///     A Boolean is stored as zero or one and an enumeration as its stored integer. The provenance distinguishes a
///     value read from the source from a default the reader supplied because the source states none: most Starfield
///     CE2 blenders rely on unstated defaults, so a value without its provenance would misstate what the file holds.
/// </remarks>
public sealed record SceneMaterialSourceParameter
{
    /// <summary>The inclusive UTF-16 character limit for the parameter name.</summary>
    public const int MaximumNameCharacters = 128;

    /// <summary>Retains one exact named value and its evidence category.</summary>
    /// <param name="name">A nonblank reader-defined name, such as "floatParam4" or "blendNormalsAdditively".</param>
    /// <param name="value">The finite value as the reader decoded it.</param>
    /// <param name="provenance">
    ///     Authored when the source stores the value; Assumed or ReverseEngineered when the reader supplied an
    ///     unstated default; Unknown when no evidence is recorded.
    /// </param>
    /// <exception cref="ArgumentNullException">The name is null.</exception>
    /// <exception cref="ArgumentException">The name is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The name exceeds its limit, the value is nonfinite or the provenance is
    ///     undefined.
    /// </exception>
    public SceneMaterialSourceParameter(string name, double value,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > MaximumNameCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(name), "A source parameter name exceeds its character limit.");
        }

        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Source parameters must be finite.");
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        Name = name;
        Value = value;
        Provenance = provenance;
    }

    /// <summary>The exact reader-defined parameter name.</summary>
    public string Name { get; }

    /// <summary>The exact finite value.</summary>
    public double Value { get; }

    /// <summary>Whether the source stores this value or the reader supplied it.</summary>
    public SceneValueProvenance Provenance { get; }
}
