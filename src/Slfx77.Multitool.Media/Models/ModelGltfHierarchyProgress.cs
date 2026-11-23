// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains constant-space progress for an interrupted hierarchy proof without publishing partial evidence.</summary>
/// <remarks>
///     Only scalar counters, one current interval and the most recent refusal are retained. Timings are
///     diagnostic wall time, not a change to work admission, numerical limits, output or cancellation ownership.
/// </remarks>
/// <param name="work">The existing per-plan work budget, whose completed charges remain authoritative.</param>
internal sealed class ModelGltfHierarchyProgress(ModelGltfHierarchyWorkBudget work)
{
    internal const string DataKey = "Slfx77.Multitool.Media.Models.HierarchyProgress";

    private readonly (Bound Source, Bound Witness, double Difference, double Residual)[] _nativePositionAxes =
        new (Bound, Bound, double, double)[3];

    private int _accepted;
    private int? _acceptedClip;
    private (float First, float Last)? _acceptedWindow;
    private int _clip = -1;
    private double? _declinedLength;
    private double? _declinedNormal;
    private double? _declinedPosition;
    private int _destinationSourceWork;
    private long _destinationTicks;
    private int _geometrySourceWork;
    private long _geometryTicks;
    private string? _lastRefusal;
    private int _localSourceWork;
    private long _localTicks;
    private (double Ideal, double Destination, double Maximum, int? Node, int? Primitive, int? Vertex)? _nativeNormal;
    private SceneSkinDestinationAttribution? _nativePositionAttribution;
    private double? _nativePositionOptional;
    private double? _nativePositionOriginal;
    private (double X, double Y, double Z)? _nativePositionReferenceErrors;
    private bool _nativePositionReferenceWeightsAdjusted;
    private double? _nativePositionSelected;
    private int? _node;
    private int _otherSourceWork;
    private long _otherTicks;
    private int _paletteSourceWork;
    private long _paletteTicks;
    private int _partitionSourceWork;
    private int _pending;
    private int? _primitive;
    private int _refined;
    private int _refinementPasses;
    private int _refinementSourceWork;
    private double? _refusedBound;
    private int? _refusedClip;
    private double? _refusedLength;

    private (double Ideal, double Destination, double Maximum, int? Node, int? Primitive, int? Vertex)?
        _refusedNativeNormal;

    private int? _refusedNode;
    private double? _refusedNormal;
    private double? _refusedPosition;
    private int? _refusedVertex;
    private (float First, float Last)? _refusedWindow;
    private int _remainingSourceWork = SceneSourcePoseBounds.MaximumWorkItems;
    private int _requestedKeys;
    private int _sourceSourceWork;
    private long _sourceTicks;
    private string _stage = "preparation";
    private long _stamp = Stopwatch.GetTimestamp();
    private int? _vertex;
    private long _visitedVertices;
    private (float First, float Last)? _window;

    /// <summary>Records the next proof domain before its unchanged work admission and execution.</summary>
    /// <param name="clip">Original clip index, or minus one for rest.</param>
    /// <param name="window">Current closed interval, or null for a complete phase.</param>
    /// <param name="pending">Sibling windows already retained by the existing depth-first traversal.</param>
    internal void Begin(int clip, (float First, float Last)? window, int pending)
    {
        SetStage("admission");
        _clip = clip;
        _window = window;
        _pending = pending;
        BeginGeometryPass();
    }

    /// <summary>Starts fresh current-pass diagnostics without discarding the window, history or cumulative work.</summary>
    /// <remarks>
    ///     A completed motion retry must not expose its first pass's declined prefix as current evidence.
    ///     Historical refusals remain separate. This clears fixed scalar fields in constant time and space and
    ///     does not alter source work, attempt counts, elapsed-stage accounting or numerical admission.
    /// </remarks>
    internal void BeginGeometryPass()
    {
        _declinedPosition = null;
        _declinedNormal = null;
        _declinedLength = null;
        _nativeNormal = null;
        LocateNode(null);
    }

    /// <summary>Accumulates elapsed time and completed source-work charges under the preceding stage.</summary>
    /// <param name="stage">Local construction, geometry proof, or another planner stage.</param>
    /// <remarks>
    ///     Charges predating this progress owner belong to preparation/other. Only observed budget
    ///     consumption is attributed; refused charges never enter these diagnostic counters.
    /// </remarks>
    internal void SetStage(string stage)
    {
        var remaining = work.RemainingSourceWork;
        var charged = _remainingSourceWork - remaining;
        switch (_stage)
        {
            case "partition": _partitionSourceWork += charged; break;
            case "refinement": _refinementSourceWork += charged; break;
            case "locals": _localSourceWork += charged; break;
            case "geometry": _geometrySourceWork += charged; break;
            case "source": _sourceSourceWork += charged; break;
            case "destination": _destinationSourceWork += charged; break;
            case "palette": _paletteSourceWork += charged; break;
            default: _otherSourceWork += charged; break;
        }

        _remainingSourceWork = remaining;
        var now = Stopwatch.GetTimestamp();
        var elapsed = now - _stamp;
        if (_stage == "locals")
        {
            _localTicks += elapsed;
        }
        else if (_stage == "geometry")
        {
            _geometryTicks += elapsed;
        }
        else if (_stage == "source")
        {
            _sourceTicks += elapsed;
        }
        else if (_stage == "destination")
        {
            _destinationTicks += elapsed;
        }
        else if (_stage == "palette")
        {
            _paletteTicks += elapsed;
        }
        else
        {
            _otherTicks += elapsed;
        }

        _stamp = now;
        _stage = stage;
        if (stage != "geometry")
        {
            ClearNativePosition();
        }
    }

    /// <summary>Copies the fixed source-work buckets after the current stage has been flushed.</summary>
    /// <returns>Eight owned counters whose sum equals the authoritative completed source-work total.</returns>
    private Dictionary<string, int> SourceWorkSnapshot()
    {
        return new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["partition"] = _partitionSourceWork,
            ["refinement"] = _refinementSourceWork,
            ["locals"] = _localSourceWork,
            ["geometry"] = _geometrySourceWork,
            ["source"] = _sourceSourceWork,
            ["destination"] = _destinationSourceWork,
            ["palette"] = _paletteSourceWork,
            ["other"] = _otherSourceWork
        };
    }

    /// <summary>Records an original node before its work and clears identities from the preceding placement.</summary>
    /// <param name="node">Original node index, or null outside a particular placement.</param>
    internal void LocateNode(int? node)
    {
        _node = node;
        _primitive = null;
        _vertex = null;
        ClearNativePosition();
    }

    /// <summary>Records an original mesh primitive before its work and clears the preceding vertex.</summary>
    /// <param name="primitive">Primitive index in the original node's mesh, not its retained output ordinal.</param>
    internal void LocatePrimitive(int primitive)
    {
        _primitive = primitive;
        _vertex = null;
        ClearNativePosition();
    }

    /// <summary>Records a vertex immediately before its existing cancellation check and numerical work.</summary>
    /// <param name="vertex">Original vertex index within the current primitive.</param>
    /// <remarks>The counter describes visits started, including interrupted and abandoned attempts.</remarks>
    internal void VisitVertex(int vertex)
    {
        _vertex = vertex;
        _visitedVertices++;
        ClearNativePosition();
    }

    /// <summary>Retains scalar attribution for the largest completed native normal bound in the current window.</summary>
    /// <param name="idealDegrees">The completed proof's ideal source-to-destination direction error.</param>
    /// <param name="destinationDegrees">The same proof's destination arithmetic error radius.</param>
    /// <param name="maximumDegrees">The same proof's already computed combined angular bound.</param>
    /// <remarks>
    ///     Equal maxima retain the first visited source identity. This diagnostic does not retain the proof,
    ///     change its numerical bounds or claim that the current visited prefix covers the complete window.
    /// </remarks>
    internal void NativeNormalCompleted(double idealDegrees, double destinationDegrees, double maximumDegrees)
    {
        if (_nativeNormal is { } previous && maximumDegrees <= previous.Maximum)
        {
            return;
        }

        _nativeNormal = (idealDegrees, destinationDegrees, maximumDegrees, _node, _primitive, _vertex);
    }

    /// <summary>Copies one completed native normal attribution into a fixed set of owned scalar values.</summary>
    /// <param name="normal">Current-window or last-refused attribution, or null when none remains applicable.</param>
    /// <returns>A scalar-only diagnostic dictionary, or null; no proof or source buffer is retained.</returns>
    private static Dictionary<string, object?>? NativeNormalSnapshot(
        (double Ideal, double Destination, double Maximum, int? Node, int? Primitive, int? Vertex)? normal)
    {
        return normal is { } value
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["idealDirectionErrorDegrees"] = value.Ideal,
                ["destinationArithmeticErrorDegrees"] = value.Destination,
                ["maximumErrorDegrees"] = value.Maximum,
                ["node"] = value.Node,
                ["primitive"] = value.Primitive,
                ["vertex"] = value.Vertex
            }
            : null;
    }

    /// <summary>Copies the completed authoritative point reference without retaining its proof or source buffers.</summary>
    /// <param name="source">Three reference intervals from the mandatory native position proof.</param>
    /// <param name="originalBound">Its already computed complete displacement bound.</param>
    internal void NativePositionOriginal(IReadOnlyList<Bound> source, double originalBound)
    {
        _nativePositionReferenceErrors = null;
        _nativePositionReferenceWeightsAdjusted = false;
        _nativePositionOriginal = originalBound;
        _nativePositionOptional = null;
        _nativePositionSelected = originalBound;
        _nativePositionAttribution = null;
        for (var axis = 0; axis < _nativePositionAxes.Length; axis++)
        {
            _nativePositionAxes[axis].Source = source[axis];
        }
    }

    /// <summary>Copies one axis while the existing optional subtraction and residual are already available.</summary>
    /// <param name="axis">The existing comparison axis, zero through two.</param>
    /// <param name="witness">The independent destination witness reference interval.</param>
    /// <param name="difference">The already computed source-minus-witness interval magnitude.</param>
    /// <param name="residual">The witness's already computed destination arithmetic allowance.</param>
    internal void NativePositionAxis(int axis, Bound witness, double difference, double residual)
    {
        _nativePositionReferenceErrors = null;
        _nativePositionReferenceWeightsAdjusted = false;
        _nativePositionAxes[axis].Witness = witness;
        _nativePositionAxes[axis].Difference = difference;
        _nativePositionAxes[axis].Residual = residual;
    }

    /// <summary>Identifies a winning common-reference comparison without relabeling the independently computed box difference.</summary>
    /// <param name="sourceErrors">
    ///     Three completed native errors against the written-weight source-world reference, including
    ///     any signed weight correction.
    /// </param>
    /// <param name="weightsAdjusted">Whether the query explicitly bounded a difference between native and written weights.</param>
    /// <remarks>Copies three scalars only; the preceding interval diagnostics retain their existing meaning.</remarks>
    internal void NativePositionCommonReference(ReadOnlySpan<double> sourceErrors, bool weightsAdjusted = false)
    {
        _nativePositionReferenceErrors = (sourceErrors[0], sourceErrors[1], sourceErrors[2]);
        _nativePositionReferenceWeightsAdjusted = weightsAdjusted;
    }

    /// <summary>Records the completed optional bound and the unchanged minimum selected for this same point.</summary>
    /// <param name="optionalBound">The existing optional displacement bound; nonfinite attempts are not completed proof.</param>
    /// <param name="selectedBound">The original comparison's selected finite result.</param>
    internal void NativePositionCompleted(double optionalBound, double selectedBound)
    {
        NativePositionCompleted(optionalBound, selectedBound, null);
    }

    /// <summary>Records the completed optional bound, the selected minimum and the witness's destination attribution.</summary>
    /// <param name="optionalBound">The existing optional displacement bound; nonfinite attempts are not completed proof.</param>
    /// <param name="selectedBound">The original comparison's selected finite result.</param>
    /// <param name="attribution">The witness's already evaluated destination terms, or null when none were supplied.</param>
    internal void NativePositionCompleted(double optionalBound, double selectedBound,
        SceneSkinDestinationAttribution? attribution)
    {
        _nativePositionOptional = double.IsFinite(optionalBound) ? optionalBound : null;
        _nativePositionSelected = selectedBound;
        _nativePositionAttribution = attribution;
    }

    /// <summary>Invalidates all point details when their vertex or execution context changes.</summary>
    private void ClearNativePosition()
    {
        _nativePositionReferenceErrors = null;
        _nativePositionReferenceWeightsAdjusted = false;
        _nativePositionOriginal = null;
        _nativePositionOptional = null;
        _nativePositionSelected = null;
        _nativePositionAttribution = null;
    }

    /// <summary>Allocates a fixed-size diagnostic copy only when attaching a terminal exception.</summary>
    /// <returns>Owned scalar arrays for this current point, or null when no mandatory position proof completed.</returns>
    private Dictionary<string, object?>? NativePositionSnapshot()
    {
        if (_nativePositionOriginal is not { } original)
        {
            return null;
        }

        var completed = _nativePositionOptional.HasValue;
        string? comparisonKind = null;
        if (completed)
        {
            comparisonKind = "independent-reference-intervals";
            if (_nativePositionReferenceErrors.HasValue)
            {
                comparisonKind = _nativePositionReferenceWeightsAdjusted
                    ? "common-source-world-weight-adjusted"
                    : "common-source-world";
            }
        }

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["originalBound"] = original,
            ["optionalBound"] = _nativePositionOptional,
            ["refinedBound"] = _nativePositionSelected,
            ["optionalProofCompleted"] = completed,
            ["optionalProofUsed"] = _nativePositionOptional is { } optional && optional < original,
            ["sourceReference"] = _nativePositionAxes.Select(static axis => new[] { axis.Source.Low, axis.Source.High })
                .ToArray(),
            ["witnessReference"] = completed
                ? _nativePositionAxes.Select(static axis => new[] { axis.Witness.Low, axis.Witness.High }).ToArray()
                : null,
            ["referenceDifference"] =
                completed ? _nativePositionAxes.Select(static axis => axis.Difference).ToArray() : null,
            ["comparisonKind"] = comparisonKind,
            ["nativeReferenceErrors"] = completed && _nativePositionReferenceErrors is { } referenceErrors
                ? new[] { referenceErrors.X, referenceErrors.Y, referenceErrors.Z }
                : null,
            ["nativeReferenceWeightAdjusted"] = completed && _nativePositionReferenceErrors.HasValue &&
                                                _nativePositionReferenceWeightsAdjusted,
            ["destinationResidual"] =
                completed ? _nativePositionAxes.Select(static axis => axis.Residual).ToArray() : null,
            ["destinationAttribution"] = completed && _nativePositionAttribution is { } attribution
                ? AttributionSnapshot(attribution)
                : null
        };
    }

    /// <summary>Copies one completed destination attribution into serializable scalars and short arrays.</summary>
    /// <param name="attribution">The witness's destination attribution for the current point.</param>
    /// <returns>Owned arrays and scalars; no proof, palette or source buffer is referenced.</returns>
    private static Dictionary<string, object?> AttributionSnapshot(SceneSkinDestinationAttribution attribution)
    {
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["refinementRan"] = attribution.RefinementRan,
            ["influenceCount"] = attribution.InfluenceCount,
            ["activeCount"] = attribution.ActiveCount,
            ["hasSingleUnitInfluence"] = attribution.HasSingleUnitInfluence,
            ["slotJoints"] = new[]
                { attribution.Slot0.Joint, attribution.Slot1.Joint, attribution.Slot2.Joint, attribution.Slot3.Joint },
            ["writtenWeights"] = new[]
            {
                attribution.Slot0.WrittenWeight, attribution.Slot1.WrittenWeight, attribution.Slot2.WrittenWeight,
                attribution.Slot3.WrittenWeight
            },
            ["witnessOriginal"] = attribution.OriginalBound.ToArray(),
            ["witnessRefined"] = attribution.RefinedBound.ToArray(),
            ["witnessRefinedWins"] = attribution.RefinedWins.ToArray(),
            ["inherited"] = attribution.Inherited.ToArray(),
            ["hierarchyContraction"] = attribution.HierarchyContraction.ToArray(),
            ["paletteRoundoff"] = attribution.PaletteRoundoff.ToArray(),
            ["contractedSlots"] = attribution.ContractedSlots,
            ["singleUnitCutDepth"] = attribution.SingleUnitCutDepth.ToArray(),
            ["singleUnitHierarchyAttribution"] =
                HierarchyAttributionSnapshot(attribution.SingleUnitHierarchyAttribution),
            ["weightConversion"] = attribution.WeightConversion.ToArray(),
            ["weightedPointRounding"] = attribution.WeightedPointRounding.ToArray(),
            ["groupedMatrixRounding"] = attribution.GroupedMatrixRounding.ToArray(),
            ["singleUnitRounding"] = attribution.SingleUnitRounding.ToArray(),
            ["pointRounding"] = attribution.PointRounding.ToArray(),
            ["pointRoundingSource"] = attribution.PointRoundingSource.ToArray()
        };
    }

    /// <summary>Copies completed hierarchy selections in X, Y, Z order only while creating a terminal snapshot.</summary>
    /// <param name="attribution">Fixed value-only hierarchy attribution; default lanes explicitly have no selection.</param>
    /// <returns>Owned scalar dictionaries with null terms when no known candidate completed.</returns>
    private static Dictionary<string, object?>[] HierarchyAttributionSnapshot(
        SceneHierarchyPointAttribution attribution)
    {
        return
        [
            HierarchyAxisSnapshot(attribution.X), HierarchyAxisSnapshot(attribution.Y),
            HierarchyAxisSnapshot(attribution.Z)
        ];
    }

    /// <summary>Serializes one completed candidate without inferring a signed interval from absent evidence.</summary>
    /// <param name="axis">The copied per-axis candidate and executed-rounding diagnostics.</param>
    /// <returns>Invariant enum names and scalar values; signed differences are null unless explicitly supplied.</returns>
    private static Dictionary<string, object?> HierarchyAxisSnapshot(SceneHierarchyPointAxisAttribution axis)
    {
        var kind = Enum.GetName(axis.Kind);
        var available = kind is not null && axis.Kind != SceneHierarchyPointBoundKind.None;
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["kind"] = kind ?? "Unknown",
            ["cutDepth"] = available ? axis.CutDepth : null,
            ["prefix"] = available ? axis.Prefix : null,
            ["tail"] = available ? axis.Tail : null,
            ["descendantRoundoff"] = available ? axis.DescendantRoundoff : null,
            ["hasSignedDifference"] = available && axis.HasSignedDifference,
            ["signedDifference"] = available && axis.HasSignedDifference
                ? new[] { axis.SignedDifferenceLow, axis.SignedDifferenceHigh }
                : null,
            ["cutOperands"] = available && axis.CutOperands.Available ? CutOperandsSnapshot(axis.CutOperands) : null,
            ["largestLocalRoundoff"] = available ? axis.LargestLocalRoundoff : null,
            ["largestLocalRoundoffDepth"] = available ? axis.LargestLocalRoundoffDepth : null
        };
    }

    /// <summary>Copies four winning-cut operand rows only while constructing the optional terminal snapshot.</summary>
    /// <param name="operands">Value-only copies from the already selected signed cut.</param>
    /// <returns>Four two-endpoint rows per point/runtime/reference matrix, component bounds and the two signed dots.</returns>
    private static Dictionary<string, object?> CutOperandsSnapshot(SceneHierarchyPointCutOperands operands)
    {
        ReadOnlySpan<SceneHierarchyPointCutRow> rows =
            [operands.Row0, operands.Row1, operands.Row2, operands.Row3];
        var point = new double[4][];
        var runtime = new double[4][];
        var reference = new double[4][];
        var componentError = new double[4];
        for (var row = 0; row < rows.Length; row++)
        {
            point[row] = [rows[row].Point.Low, rows[row].Point.High];
            runtime[row] = [rows[row].Runtime.Low, rows[row].Runtime.High];
            reference[row] = [rows[row].Reference.Low, rows[row].Reference.High];
            componentError[row] = rows[row].ComponentError;
        }

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["nativePredecessor"] = NativePredecessorSnapshot(operands.NativePredecessor),
            ["signedPrefix"] = new[] { operands.SignedPrefix.Low, operands.SignedPrefix.High },
            ["signedCut"] = new[] { operands.SignedCut.Low, operands.SignedCut.High },
            ["point"] = point,
            ["runtime"] = runtime,
            ["reference"] = reference,
            ["componentError"] = componentError
        };
    }

    /// <summary>Copies only the selected edge's values and original source-owner labels; no owner escapes.</summary>
    private static object? NativePredecessorSnapshot(SceneHierarchyPointNativePredecessor value)
    {
        if (!value.Available)
        {
            return null;
        }

        ReadOnlySpan<SceneHierarchyPointNativePredecessorRow> rows = [value.Row0, value.Row1, value.Row2, value.Row3];
        var point = new double[4][];
        var written = new double[4][][];
        var native = new double[4][][];
        var runtime = new double[4][];
        var reference = new double[4][];
        for (var row = 0; row < rows.Length; row++)
        {
            var item = rows[row];
            point[row] = [item.Point.Low, item.Point.High];
            written[row] = [Pair(item.Written0), Pair(item.Written1), Pair(item.Written2), Pair(item.Written3)];
            native[row] = [Pair(item.Native0), Pair(item.Native1), Pair(item.Native2), Pair(item.Native3)];
            runtime[row] = Pair(item.Runtime);
            reference[row] = Pair(item.Reference);
        }

        return new
        {
            value.Node, value.ParentNode, value.Depth, value.AnimationIndex, value.StartSeconds, value.StopSeconds,
            value.HasOutputTransform, value.FramePrecision, value.FrameComponents, value.FrameRotationSigns,
            value.HasNormalizedRotationEvidence, value.HasWrittenPointEvidence, value.HasWrittenFactorEvidence,
            signedPrefixBefore = Pair(value.SignedPrefixBefore), point, written, native, runtime, reference,
            scope =
                "Same admitted pose/frame/parent/output owners; repeated operands only, no inferred source/written clock correlation."
        };
    }

    /// <summary>Copies an existing interval's lower and upper endpoints into a new two-element diagnostic array.</summary>
    /// <param name="value">The interval already enclosed by the proof; no bounds are recomputed.</param>
    /// <returns>Owned storage in lower-then-upper order, with both double values unchanged.</returns>
    private static double[] Pair(Bound value)
    {
        return [value.Low, value.High];
    }

    /// <summary>Counts only a complete admitted window after its maxima have been retained.</summary>
    internal void Accepted()
    {
        _accepted++;
        _acceptedClip = _clip;
        _acceptedWindow = _window;
    }

    /// <summary>Counts a distinct native sample request in its candidate pass, including abandoned passes.</summary>
    internal void RequestedKey()
    {
        _requestedKeys++;
    }

    /// <summary>Counts a completed native factor refinement and matching destination replacement before full-clip retry.</summary>
    internal void RefinementCompleted()
    {
        _refinementPasses++;
    }

    /// <summary>Retains the incomplete finite maxima that caused the current geometry attempt to stop early.</summary>
    /// <param name="position">Largest visited output-position bound, in output coordinate units.</param>
    /// <param name="normal">Largest visited normal-direction bound, in degrees.</param>
    /// <param name="length">Largest visited raw normal length-to-unit change.</param>
    /// <remarks>
    ///     These scalars describe the current window and visited prefix only. They are cleared at
    ///     the next attempt and never participate in acceptance or published fidelity evidence.
    /// </remarks>
    internal void Declined(double position, double normal, double length)
    {
        _declinedPosition = position;
        _declinedNormal = normal;
        _declinedLength = length;
    }

    /// <summary>Records one discarded broad proof without retaining its exception, source arrays or scratch buffers.</summary>
    /// <param name="failure">The original refusal being handled by the unchanged subdivision policy.</param>
    internal void Refined(NotSupportedException failure)
    {
        Refined(failure.Message);
        // A structural refusal does not attribute its failure to a completed normal comparison.
        _nativeNormal = null;
        _refusedNativeNormal = null;
        _refusedNode = null;
        _refusedVertex = null;
        if (failure.Data[ModelGltfSkinPositionFailure.DataKey] is not IReadOnlyDictionary<string, object> point)
        {
            return;
        }

        if (point.TryGetValue("node", out var node) && node is int nodeIndex)
        {
            _refusedNode = nodeIndex;
        }

        if (point.TryGetValue("vertex", out var vertex) && vertex is int vertexIndex)
        {
            _refusedVertex = vertexIndex;
        }

        if (point.TryGetValue("vertexBound", out var bound) && bound is double displacement)
        {
            _refusedBound = displacement;
        }
    }

    /// <summary>Records a measured-window rejection and its incomplete maxima before the next attempt clears them.</summary>
    /// <param name="reason">Bounded diagnostic reason; it does not change the coordinator's admission decision.</param>
    /// <remarks>
    ///     The last rejected prefix remains diagnostic only and cannot contribute to accepted evidence.
    ///     Its stopping vertex is separate from the vertex with the largest completed normal bound.
    /// </remarks>
    internal void Refined(string reason)
    {
        _refined++;
        _lastRefusal = reason.Length <= 512 ? reason : reason[..512];
        _refusedClip = _clip;
        _refusedWindow = _window;
        _refusedNode = _declinedPosition.HasValue ? _node : null;
        _refusedVertex = _declinedPosition.HasValue ? _vertex : null;
        _refusedBound = null;
        _refusedPosition = _declinedPosition;
        _refusedNormal = _declinedNormal;
        _refusedLength = _declinedLength;
        _refusedNativeNormal = _declinedNormal.HasValue ? _nativeNormal : null;
    }

    /// <summary>Adds an owned snapshot to the original terminal failure without replacing it or its cancellation token.</summary>
    /// <param name="failure">The original cancellation or terminal refusal, subsequently rethrown unchanged.</param>
    /// <remarks>
    ///     The dictionary and interval arrays are allocated only on terminal failure. No animation keys,
    ///     source paths, source objects or partial successful proof are added to serialized output.
    /// </remarks>
    internal void Attach(Exception failure)
    {
        SetStage(_stage);
        failure.Data[DataKey] = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["attempts"] = work.Attempts,
            ["sourceWork"] = SceneSourcePoseBounds.MaximumWorkItems - work.RemainingSourceWork,
            ["sourceWorkByStage"] = SourceWorkSnapshot(),
            ["acceptedWindows"] = _accepted,
            ["refinedAttempts"] = _refined,
            ["requestedKeys"] = _requestedKeys,
            ["refinementPasses"] = _refinementPasses,
            ["clip"] = _clip,
            ["window"] = _window is { } window ? new[] { window.First, window.Last } : null,
            ["pendingSiblings"] = _pending,
            ["stage"] = _stage,
            ["node"] = _node,
            ["primitive"] = _primitive,
            ["vertex"] = _vertex,
            ["visitedVertices"] = _visitedVertices,
            ["declinedPositionBound"] = _declinedPosition,
            ["declinedNormalDegrees"] = _declinedNormal,
            ["declinedRawNormalLengthChange"] = _declinedLength,
            ["nativePosition"] = NativePositionSnapshot(),
            ["nativeNormal"] = NativeNormalSnapshot(_nativeNormal),
            ["localMilliseconds"] = _localTicks * 1000d / Stopwatch.Frequency,
            ["geometryMilliseconds"] = _geometryTicks * 1000d / Stopwatch.Frequency,
            ["sourceMilliseconds"] = _sourceTicks * 1000d / Stopwatch.Frequency,
            ["destinationMilliseconds"] = _destinationTicks * 1000d / Stopwatch.Frequency,
            ["paletteMilliseconds"] = _paletteTicks * 1000d / Stopwatch.Frequency,
            ["otherMilliseconds"] = _otherTicks * 1000d / Stopwatch.Frequency,
            ["lastRefusal"] = _lastRefusal,
            ["lastAcceptedClip"] = _acceptedClip,
            ["lastAcceptedWindow"] = _acceptedWindow is { } accepted ? new[] { accepted.First, accepted.Last } : null,
            ["lastRefusedClip"] = _refusedClip,
            ["lastRefusedWindow"] = _refusedWindow is { } refused ? new[] { refused.First, refused.Last } : null,
            ["lastRefusedNode"] = _refusedNode,
            ["lastRefusedVertex"] = _refusedVertex,
            ["lastRefusedBound"] = _refusedBound,
            ["lastRefusedPositionBound"] = _refusedPosition,
            ["lastRefusedNormalDegrees"] = _refusedNormal,
            ["lastRefusedRawNormalLengthChange"] = _refusedLength,
            ["lastRefusedNativeNormal"] = NativeNormalSnapshot(_refusedNativeNormal)
        };
    }
}
