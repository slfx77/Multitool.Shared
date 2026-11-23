// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an occurrence's source uniform scalar separately from its pre-facing rest world matrix.</summary>
/// <remarks>
///     The reader supplies the product of the source scalar fields along this occurrence's ancestry.
///     A negative scalar with a proper rotation and a positive scalar with an improper rotation can yield the
///     same matrix. Neither its determinant nor a TRS decomposition establishes this value. This declaration
///     retains a rest fact; it does not establish sampled animation scales or nonpositive-scale facing behavior.
/// </remarks>
public sealed class SceneBillboardSourceScale
{
    /// <summary>Retains an exact finite rest scalar, including negative values and signed zero, with independent evidence.</summary>
    /// <param name="restWorldScale">The pre-facing rest world uniform scalar, not a local value or an axis magnitude.</param>
    /// <param name="provenance">The evidence category supporting this separate source value.</param>
    /// <param name="evidence">Optional exact evidence; it does not certify facing behavior at this scale.</param>
    /// <exception cref="ArgumentOutOfRangeException">The scalar is nonfinite or the provenance is undefined.</exception>
    public SceneBillboardSourceScale(double restWorldScale,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (!double.IsFinite(restWorldScale))
        {
            throw new ArgumentOutOfRangeException(nameof(restWorldScale));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        RestWorldScale = restWorldScale;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The occurrence's signed pre-facing rest world scalar, preserved without matrix inference.</summary>
    public double RestWorldScale { get; }

    /// <summary>The provenance of the scalar separation, independent of the source facing rule's qualification.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>Exact optional source evidence without trimming, interpretation or normalization.</summary>
    public string? Evidence { get; }
}
