// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns immutable map-only preparation for repeated complete stored-normal comparisons.</summary>
/// <remarks>Preparation fixes the destination map, supplied errors, ideal output conversion and runtime profile.
/// It contains no source or written normal and certifies no vector domain or angular result. Each comparison
/// still validates and executes its complete input-dependent proof. Owned storage and preparation work are O(1).
/// The caller must establish that these same map and output owners cover each compared source/destination phase.</remarks>
public sealed class SceneStoredNormalPreparation
{
    /// <summary>Conservative owned retained bytes for one preparation, excluding shared immutable map/output owners.</summary>
    /// <remarks>Covers at most three nine-lane scalar arrays, their typed owners and fixed metadata on the supported
    /// runtime. Two preparations per cached influence require at most twice this reservation. Temporary construction
    /// scratch and the independently owned per-vector result are not retained by this object.</remarks>
    public const long MaximumRetainedBytes = 4096;

    /// <summary>Publishes only fully completed runtime and ideal map preparations.</summary>
    /// <param name="destinationReference">The exact immutable destination reference owner.</param>
    /// <param name="output">The exact immutable ideal-source output context, when present.</param>
    /// <param name="minimumReciprocalCondition">The admitted exclusive runtime condition threshold.</param>
    /// <param name="runtime">Completed scaled binary32 map arithmetic.</param>
    /// <param name="destinationIdeal">Completed ideal destination transport.</param>
    /// <param name="sourceIdeal">Completed ideal source output conversion, or null.</param>
    internal SceneStoredNormalPreparation(SceneAffineMatrixEnvelope destinationReference,
        SceneHierarchyOutputTransform? output, double minimumReciprocalCondition,
        SceneStoredNormalMapPreparation runtime, SceneStoredNormalIdealPreparation destinationIdeal,
        SceneStoredNormalIdealPreparation? sourceIdeal)
    {
        DestinationReference = destinationReference;
        Output = output;
        MinimumReciprocalCondition = minimumReciprocalCondition;
        RuntimeProfile = SceneDirectionTransportCertificate.DestinationRuntimeProfile;
        Runtime = runtime;
        DestinationIdeal = destinationIdeal;
        SourceIdeal = sourceIdeal;
    }

    /// <summary>The exact immutable destination map owner whose supplied errors were absorbed during preparation.</summary>
    public SceneAffineMatrixEnvelope DestinationReference { get; }

    /// <summary>The exact output owner; only its ideal source transform participates in this normal comparison.</summary>
    public SceneHierarchyOutputTransform? Output { get; }

    /// <summary>The exclusive reciprocal-condition threshold checked by this completed preparation.</summary>
    public double MinimumReciprocalCondition { get; }

    /// <summary>The unchanged destination arithmetic profile used by every prepared comparison.</summary>
    public string RuntimeProfile { get; }

    /// <summary>Immutable rounded destination map arithmetic without any input normal result.</summary>
    internal SceneStoredNormalMapPreparation Runtime { get; }

    /// <summary>Immutable ideal destination transport, kept separate from rounded cofactors.</summary>
    internal SceneStoredNormalIdealPreparation DestinationIdeal { get; }

    /// <summary>Immutable ideal source output conversion applied after source storage.</summary>
    internal SceneStoredNormalIdealPreparation? SourceIdeal { get; }
}
