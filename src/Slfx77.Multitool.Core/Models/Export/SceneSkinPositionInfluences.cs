// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns reusable position-independent skin evidence for one exact palette and ordered influence vector.</summary>
/// <remarks>
///     Input identities and weights are copied without normalization, pruning or reordering. The retained
///     palette fixes the hierarchy phase and output context; this owner must be prepared again for a different palette.
///     Preparation and owned storage are O(influences), capped at 65,536 slots. The immutable palette is borrowed,
///     while weighted matrices and linear-map evidence use constant additional storage.
/// </remarks>
public sealed class SceneSkinPositionInfluences
{
    private readonly float[] _destinationWeights;
    private readonly int[] _jointIndices;
    private readonly Scalar[] _matrix;
    private readonly Scalar[]? _refinementMatrix;
    private readonly float[] _sourceWeights;

    /// <summary>Takes ownership of copied influence arrays and completed matrix evidence after validation.</summary>
    /// <param name="palette">Immutable palette for this exact hierarchy phase and coordinate context.</param>
    /// <param name="jointIndices">Privately copied, validated ordered joint identities.</param>
    /// <param name="sourceWeights">Privately copied finite source weights in unchanged slot order.</param>
    /// <param name="destinationWeights">Privately copied finite written weights in the same order.</param>
    /// <param name="matrix">Twelve completed destination weighted-matrix reference/error lanes.</param>
    /// <param name="refinementMatrix">Optional arithmetic-only weighted-matrix evidence over actual palette domains.</param>
    /// <param name="linearMap">Completed original all-influence source/destination linear-map evidence.</param>
    /// <param name="destinationRuntimeLinearMap">Optional completed destination linear-map hull over actual stored inputs.</param>
    [SuppressMessage("Sonar", "S107", Justification =
        "One immutable owner retains copied inputs, original point evidence and separate completed destination inputs without replacing either proof.")]
    internal SceneSkinPositionInfluences(SceneSkinPositionPalette palette, int[] jointIndices,
        float[] sourceWeights, float[] destinationWeights, Scalar[] matrix, Scalar[]? refinementMatrix,
        SceneSkinLinearMapEvidence linearMap, SceneAffineMatrixEnvelope? destinationRuntimeLinearMap)
    {
        Palette = palette;
        _jointIndices = jointIndices;
        _sourceWeights = sourceWeights;
        _destinationWeights = destinationWeights;
        _matrix = matrix;
        _refinementMatrix = refinementMatrix;
        LinearMap = linearMap;
        DestinationRuntimeLinearMap = destinationRuntimeLinearMap;
    }

    /// <summary>Number of retained ordered slots, including duplicates and unchanged zero weights.</summary>
    public int InfluenceCount => _jointIndices.Length;

    /// <summary>Position-independent linear-map evidence preserving the original source and destination arithmetic.</summary>
    public SceneSkinLinearMapEvidence LinearMap { get; }

    /// <summary>Optional completed destination linear-map hull for this exact palette phase and written influence vector.</summary>
    /// <remarks>
    ///     The three-by-three hull contains actual destination hierarchy, output, inverse-bind and weighted-map
    ///     arithmetic, including existing fused-subset and denormal-flushing allowances. It is a completed stored-input
    ///     domain for subsequent normal transport, not the original ideal source reference. Translation is structurally
    ///     zero and the affine border is identity. Do not add source-relative matrix errors or reapply the output transform
    ///     to this hull. Null retains the original <see cref="LinearMap" /> path when optional preparation is unavailable.
    /// </remarks>
    public SceneAffineMatrixEnvelope? DestinationRuntimeLinearMap { get; }

    /// <summary>The immutable palette whose exact phase and coordinate context qualify this prepared evidence.</summary>
    internal SceneSkinPositionPalette Palette { get; }

    /// <summary>Privately retained ordered palette identities, exposed only as a borrowed read-only span.</summary>
    internal ReadOnlySpan<int> JointIndices => _jointIndices;

    /// <summary>Exact source weights without normalization, pruning or reordering.</summary>
    internal ReadOnlySpan<float> SourceWeights => _sourceWeights;

    /// <summary>Exact written weights in the same retained slot order.</summary>
    internal ReadOnlySpan<float> DestinationWeights => _destinationWeights;

    /// <summary>Twelve completed weighted-matrix lanes using the unchanged original common reference.</summary>
    internal ReadOnlySpan<Scalar> Matrix => _matrix;

    /// <summary>Whether arithmetic-only matrix preparation succeeded for every active influence.</summary>
    internal bool HasRefinementMatrix => _refinementMatrix is not null;

    /// <summary>Optional actual-domain weighted-matrix evidence, or an empty span when unavailable.</summary>
    internal ReadOnlySpan<Scalar> RefinementMatrix => _refinementMatrix;
}
