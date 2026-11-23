// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Keeps exact source clip/track identities and helper factors separately from optional qualified destination
///     evidence.
/// </summary>
internal sealed record ModelGltfGrannySrtTrack
{
    private readonly ModelGltfTrsDestinationResult? _destination;

    /// <summary>Retains independently owned helper factors and their completed source-qualified destination certificate.</summary>
    /// <param name="animationIndex">Original source clip ordinal.</param>
    /// <param name="trackIndex">Original matrix track ordinal within that clip.</param>
    /// <param name="source">Unchanged source matrix channel.</param>
    /// <param name="destination">Completed local source-to-destination evidence for these factors.</param>
    /// <exception cref="NotSupportedException">The supplied factors lack qualified source evidence.</exception>
    internal ModelGltfGrannySrtTrack(int animationIndex, int trackIndex, SceneMatrixTrack source,
        ModelGltfTrsDestinationResult destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.Factors.Input.HasSourceEvidence)
        {
            throw new NotSupportedException(
                "Candidate helper factors cannot carry a source-qualified destination certificate.");
        }

        AnimationIndex = animationIndex;
        TrackIndex = trackIndex;
        Source = source;
        Factors = destination.Factors;
        _destination = destination;
    }

    /// <summary>Retains raw Granny 2 candidate factors without inventing a local source or destination certificate.</summary>
    /// <param name="animationIndex">Original source clip ordinal.</param>
    /// <param name="trackIndex">Original matrix track ordinal within that clip.</param>
    /// <param name="source">The exact unchanged raw candidate source channel.</param>
    /// <param name="factors">Candidate helper keys with the same raw source owner.</param>
    /// <exception cref="ArgumentException">The factor origin or retained source differs from the raw candidate.</exception>
    internal ModelGltfGrannySrtTrack(int animationIndex, int trackIndex, SceneMatrixTrack source,
        ModelGltfAnimatedAffineResult factors)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(factors);
        if (factors.Input.Origin != ModelGltfAnimatedAffineOrigin.Granny2Candidate ||
            factors.Input.HasSourceEvidence || !ReferenceEquals(factors.Input.CandidateSource, source))
        {
            throw new ArgumentException("Raw candidate factors must retain their exact Granny 2 source channel.",
                nameof(factors));
        }

        AnimationIndex = animationIndex;
        TrackIndex = trackIndex;
        Source = source;
        Factors = factors;
    }

    /// <summary>Original source clip ordinal, independent of prepared and final output animation indices.</summary>
    internal int AnimationIndex { get; }

    /// <summary>Original matrix track ordinal within the unchanged source clip.</summary>
    internal int TrackIndex { get; }

    /// <summary>The exact original matrix channel retained beside its helper factors.</summary>
    internal SceneMatrixTrack Source { get; }

    /// <summary>The exact helper buffers, which may be unqualified raw candidates rather than source conversion evidence.</summary>
    internal ModelGltfAnimatedAffineResult Factors { get; }

    /// <summary>Whether a completed source-qualified destination certificate is available for these factors.</summary>
    internal bool HasSourceEvidence => _destination is not null && Factors.Input.HasSourceEvidence;

    /// <summary>The qualified local destination evidence; raw candidate factors cannot supply it.</summary>
    /// <exception cref="NotSupportedException">This track retains only unqualified raw candidate factors.</exception>
    internal ModelGltfTrsDestinationResult Destination => _destination ??
                                                          throw new NotSupportedException(
                                                              "Raw Granny 2 candidate factors have no source-qualified destination certificate.");
}
