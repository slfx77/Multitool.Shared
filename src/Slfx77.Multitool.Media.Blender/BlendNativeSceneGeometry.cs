// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reuses exact primitive owners while the existing hierarchy coordinator refines complete original phases.</summary>
/// <remarks>
///     This is a supported-profile geometry obligation on the existing source, layout and work owner. It
///     borrows immutable geometry, creates package lane lowering once, and uses one palette per skin and window.
///     All retained and query buffers are reserved by BlendNativeSceneGeometryAdmission before construction.
///     Point and normal bounds use the existing declared conditional arithmetic profiles; no final Blender renderer
///     or production source-admission claim follows from completing this measurement.
/// </remarks>
internal sealed class BlendNativeSceneGeometry
{
    /// <summary>Scalar context for the first finite point refusal preceding a persistent work failure.</summary>
    internal const string RejectionDataPrefix = BlendNativeRefinementWorkContext.Prefix + "FirstRejectedPoint.";

    /// <summary>The actual last declined geometry interval in the current native candidate attempt.</summary>
    internal const string WindowRejectionDataPrefix = BlendNativeRefinementWorkContext.Prefix + "LastRejectedWindow.";

    private readonly IReadOnlyList<BlendArmatureSceneBinding>? _armatures;
    private readonly BlendNativeHierarchyPreparation _owner;
    private readonly Placement[] _placements;
    private readonly int _vertices;

    /// <summary>Retains completed original placement and package lane identities without copying source geometry.</summary>
    private BlendNativeSceneGeometry(BlendNativeHierarchyPreparation owner,
        IReadOnlyList<BlendArmatureSceneBinding>? armatures, BlendSkinLaneLowering lanes, Placement[] placements,
        int vertices)
    {
        _owner = owner;
        _armatures = armatures;
        SkinLanes = lanes;
        _placements = placements;
        _vertices = vertices;
    }

    /// <summary>The one exact package lane lowering retained for every phase and eventual mapping.</summary>
    private BlendSkinLaneLowering SkinLanes { get; }

    /// <summary>Prepares every original placement only after the complete allocation and traversal reservation succeeds.</summary>
    /// <param name="owner">The existing persistent complete-scene owner.</param>
    /// <param name="armatures">Its measured original-order bindings, or null for an entirely unskinned source.</param>
    /// <param name="admission">The already admitted complete retained and query reservation.</param>
    /// <param name="token">Cancels lowering, raw weight preparation and atomic publication.</param>
    /// <returns>One immutable plan reused by all geometry analyses on this hierarchy owner.</returns>
    internal static BlendNativeSceneGeometry Prepare(BlendNativeHierarchyPreparation owner,
        IReadOnlyList<BlendArmatureSceneBinding>? armatures, BlendNativeSceneGeometryAdmission admission,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (armatures?.Any(binding => binding.InverseSchedule != owner.InverseProfile.Schedule) == true)
        {
            throw new ArgumentException("Every armature binding must use its owner's inverse schedule.",
                nameof(armatures));
        }

        var source = owner.Source;
        var lanes = BlendSkinLaneLowering.Create(source, token);
        var placements = new Placement[admission.PlacementCount];
        var next = 0;
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            for (var primitive = 0; primitive < source.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                var skin = source.Nodes[node].SkinIndex;
                var raw = skin is { } index
                    ? BlendNativeSkinGeometry.Prepare(armatures![index], node, primitive,
                        lanes.Primitive(mesh, primitive)!, token, owner.ChargeWork)
                    : null;
                placements[next++] = new Placement(node, primitive, skin, raw);
            }
        }

        token.ThrowIfCancellationRequested();
        return new BlendNativeSceneGeometry(owner, armatures, lanes, placements, admission.VertexCount);
    }

    /// <summary>
    ///     Runs complete geometry obligations inside the existing hierarchy traversal and publishes only final phase
    ///     bounds.
    /// </summary>
    /// <param name="analyze">The existing guarded AnalyzeRefined traversal with its unchanged persistent budgets.</param>
    /// <param name="token">Cancels phase reset, palette and vertex comparisons and result publication.</param>
    /// <returns>Complete finite geometry maxima and exact final hierarchy and package lane identities.</returns>
    internal BlendNativeSceneGeometryResult Analyze(
        Func<Func<int?, float, float, BlendNativeHierarchyWindow, bool>, Action<int?>, BlendNativeHierarchyResult>
            analyze,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _owner.ChargeWork(_owner.Source.Animations.Count + 1);
        _owner.ChargeWork(_owner.Source.Skins.Count);
        var phases = new Accumulator[_owner.Source.Animations.Count + 1];
        var palettes = new BlendArmatureDestinationPalette?[_owner.Source.Skins.Count];
        var positionLimit = BlendFidelityBounds.PositionMaximumMeters * _owner.OptionScale;
        if (!double.IsFinite(positionLimit) || positionLimit < 0)
        {
            throw new NotSupportedException("Complete native geometry requires a finite scaled position limit.");
        }

        RejectedSingleton? firstRejected = null;
        RejectedSingleton? firstResourceRejected = null;
        RejectedWindow? lastRejectedWindow = null;
        BlendNativeHierarchyResult hierarchy;
        try
        {
            hierarchy = analyze((index, first, last, window) =>
            {
                token.ThrowIfCancellationRequested();
                Accumulator measured;
                PositionContext? positionContext;
                try
                {
                    var candidate = Measure(window, palettes, positionLimit,
                        first < last || window.HasAbsentNativeSample,
                        out positionContext, out var rejection, token);
                    if (candidate is null)
                    {
                        if (first < last && rejection is { } intervalRejection)
                        {
                            lastRejectedWindow = WindowIdentity(index, first, last) with
                            {
                                IsNormal = intervalRejection.IsNormal,
                                Bound = intervalRejection.Bound,
                                Limit = intervalRejection.Limit,
                                Position = positionContext
                            };
                        }

                        if (firstResourceRejected is null && index is { } rejectedClip && rejection is not null &&
                            BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last))
                        {
                            firstResourceRejected = new RejectedSingleton(rejectedClip,
                                BitConverter.SingleToInt32Bits(first),
                                default, positionContext, rejection, _owner.NativeRevision);
                        }

                        return false;
                    }

                    measured = candidate.Value;
                }
                catch (NotSupportedException error) when (first < last &&
                                                          !SceneBoundResourceFailure.IsResourceFailure(error))
                {
                    lastRejectedWindow = WindowException(index, first, last, error);
                    return false;
                }
                catch (ArithmeticException error) when (first < last && error is not OverflowException)
                {
                    lastRejectedWindow = WindowException(index, first, last, error);
                    return false;
                }

                if (measured.Position > positionLimit || measured.Angle > BlendFidelityBounds.AngleMaximumDegrees)
                {
                    if (first < last)
                    {
                        var normal = measured.Position <= positionLimit;
                        lastRejectedWindow = WindowIdentity(index, first, last) with
                        {
                            IsNormal = normal,
                            Bound = normal ? measured.Angle : measured.Position,
                            Limit = normal ? BlendFidelityBounds.AngleMaximumDegrees : positionLimit,
                            Position = normal ? null : positionContext
                        };
                    }

                    if (index is null)
                    {
                        throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                                                            $"Native Blender rest geometry exceeds its fixed bounds: position {measured.Position:R} m (limit {positionLimit:R} m), normal direction {measured.Angle:R} degrees (limit {BlendFidelityBounds.AngleMaximumDegrees:R} degrees). Rest has no animation keys to refine.") +
                                                        Describe(positionContext));
                    }

                    if (firstRejected is null &&
                        BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last))
                    {
                        firstRejected = new RejectedSingleton(index.Value, BitConverter.SingleToInt32Bits(first),
                            measured,
                            positionContext, null, _owner.NativeRevision);
                        firstResourceRejected ??= firstRejected;
                    }

                    return false;
                }

                ref var phase = ref phases[index is { } clip ? clip + 1 : 0];
                phase.Include(measured);
                return true;
            }, index =>
            {
                token.ThrowIfCancellationRequested();
                _owner.ChargeWork(1);
                phases[index is { } clip ? clip + 1 : 0] = default;
                firstRejected = null;
                lastRejectedWindow = null;
            });
        }
        catch (NotSupportedException failure) when (firstRejected is { } rejected && Matches(failure, rejected))
        {
            token.ThrowIfCancellationRequested();
            throw new NotSupportedException(failure.Message + string.Create(CultureInfo.InvariantCulture,
                                                $" Native Blender geometry at original phase {rejected.Phase}, singleton {BitConverter.Int32BitsToSingle(rejected.TimeBits):R} seconds exceeds its fixed bounds: position {rejected.Measured.Position:R} m (limit {positionLimit:R} m), normal direction {rejected.Measured.Angle:R} degrees (limit {BlendFidelityBounds.AngleMaximumDegrees:R} degrees).") +
                                            Describe(rejected.Position), failure);
        }
        catch (NotSupportedException failure) when (SceneBoundResourceFailure.IsResourceFailure(failure) &&
                                                    firstResourceRejected is { } rejected &&
                                                    RecordPointFailure(failure, rejected, positionLimit))
        {
            // The diagnostic filter declines; the original resource failure and stack propagate unchanged.
            throw;
        }
        catch (NotSupportedException failure) when (SceneBoundResourceFailure.IsResourceFailure(failure) &&
                                                    lastRejectedWindow is { } rejected &&
                                                    RecordWindowFailure(failure, rejected))
        {
            // The filter declines, preserving the original failure even if diagnostic Data rejects a write.
            throw;
        }

        token.ThrowIfCancellationRequested();
        _owner.ChargeWork(phases.Length);
        var completed = new BlendNativeSceneGeometryPhase[phases.Length];
        for (var phase = 0; phase < completed.Length; phase++)
        {
            token.ThrowIfCancellationRequested();
            var bounds = phases[phase];
            if (!bounds.Seen)
            {
                throw new InvalidOperationException("Complete native geometry is missing an original phase.");
            }

            completed[phase] = new BlendNativeSceneGeometryPhase(phase == 0 ? null : phase - 1, _vertices,
                bounds.Position, bounds.Angle, bounds.Length, bounds.Zero);
        }

        token.ThrowIfCancellationRequested();
        _owner.RequireNativeRevision(hierarchy.NativeRevision);
        return new BlendNativeSceneGeometryResult(hierarchy, SkinLanes, completed, _owner.InverseProfile);
    }

    /// <summary>
    ///     Compares every original placement and vertex of accepted windows. Subdividable windows may
    ///     decline at their first excessive bound without publishing partial evidence, as may singleton probes
    ///     with absent native samples. Rest and fully sampled points retain complete terminal diagnostic maxima.
    /// </summary>
    /// <param name="window">The current source and destination interval with matching hierarchy identities.</param>
    /// <param name="palettes">Reusable per-skin slots cleared even on early rejection or failure.</param>
    /// <param name="positionLimit">The finite scaled position allowance used to avoid unnecessary contractions.</param>
    /// <param name="canRejectEarly">Whether a failed window can decline before measuring the complete diagnostic maximum.</param>
    /// <param name="positionContext">The maximum's context, or the already measured rejecting vertex for a declined window.</param>
    /// <param name="rejection">The first finite excessive bound on an early refusal; never complete geometry evidence.</param>
    /// <param name="token">Cancels placement and vertex traversal without publishing partial evidence.</param>
    /// <returns>Complete geometry maxima, or null when a refinable window already exceeds a bound.</returns>
    private Accumulator? Measure(BlendNativeHierarchyWindow window, BlendArmatureDestinationPalette?[] palettes,
        double positionLimit, bool canRejectEarly, out PositionContext? positionContext,
        out BlendNativeGeometryRejection? rejection, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        positionContext = null;
        rejection = null;
        // Prepay cleanup so cancellation or a query failure cannot retain the previous window's palette.
        _owner.ChargeWork(palettes.Length);
        try
        {
            var result = new Accumulator();
            PositionContext? maximumPosition = null;
            var vertices = 0;
            foreach (var placement in _placements)
            {
                token.ThrowIfCancellationRequested();
                _owner.ChargeWork(1);
                BlendNativeSkinGeometryWindow? geometry;
                if (placement.Skin is { } skin)
                {
                    var palette = palettes[skin] ??= _armatures![skin].Enclose(window, token);
                    geometry = canRejectEarly
                        ? placement.Raw!.EncloseWithinBounds(window, palette, positionLimit,
                            BlendFidelityBounds.AngleMaximumDegrees, out rejection, token)
                        : placement.Raw!.EncloseForAdmission(window, palette, positionLimit, token);
                }
                else
                {
                    geometry = canRejectEarly
                        ? BlendNativePlacementGeometry.EncloseWithinBounds(window, placement.Node, placement.Primitive,
                            _owner.ChargeWork, positionLimit, BlendFidelityBounds.AngleMaximumDegrees, out rejection,
                            token)
                        : BlendNativePlacementGeometry.Enclose(window, placement.Node, placement.Primitive,
                            _owner.ChargeWork, token);
                }

                if (geometry is null)
                {
                    if (rejection is { } refused)
                    {
                        positionContext = new PositionContext(placement.Node,
                            _owner.Source.Nodes[placement.Node].MeshIndex!.Value,
                            placement.Primitive, placement.Skin, refused.Position);
                    }

                    return null;
                }

                RequireFinite(geometry);
                vertices = checked(vertices + geometry.VertexCount);
                if (geometry.PositionDiagnostic is { } diagnostic &&
                    (maximumPosition is null || geometry.MaximumPositionError > result.Position))
                {
                    maximumPosition = new PositionContext(placement.Node,
                        _owner.Source.Nodes[placement.Node].MeshIndex!.Value,
                        placement.Primitive, placement.Skin, diagnostic);
                }

                result.Position = Math.Max(result.Position, geometry.MaximumPositionError);
                result.Angle = Math.Max(result.Angle, geometry.MaximumNormalErrorDegrees);
                result.Length = Math.Max(result.Length, geometry.MaximumRawNormalLengthChange);
                result.Zero = checked(result.Zero + geometry.UndefinedZeroNormalCount);
            }

            if (vertices != _vertices)
            {
                throw new InvalidOperationException("Complete native geometry lost an original vertex placement.");
            }

            result.Seen = true;
            token.ThrowIfCancellationRequested();
            positionContext = maximumPosition;
            return result;
        }
        finally
        {
            Array.Clear(palettes);
        }
    }

    /// <summary>Formats only the final refused window's maximum; operands are interval evidence, not measured displacement.</summary>
    private static string Describe(PositionContext? context)
    {
        if (context is not { } maximum)
        {
            return string.Empty;
        }

        var point = maximum.Diagnostic;
        var sourceLabel = point.ReferenceRelative ? "reference-relative source error" : "source position";
        var destinationLabel =
            point.ReferenceRelative ? "reference-relative destination error" : "destination position";
        var skin = maximum.Skin?.ToString(CultureInfo.InvariantCulture) ?? "none";
        return string.Create(CultureInfo.InvariantCulture,
                   $" Maximum position context: node {maximum.Node}, mesh {maximum.Mesh}, primitive {maximum.Primitive}, vertex {point.Vertex}, skin {skin}; output comparison space (meters), dominant axis {(char)('X' + point.Axis)}, axis bound {point.AxisBound:R} m; {sourceLabel} interval [{point.Source.Low:R}, {point.Source.High:R}] m; {destinationLabel} interval [{point.Destination.Low:R}, {point.Destination.High:R}] m. These are conservative interval bounds, not measured Blender displacement.") +
               point.Armature?.Describe();
    }

    /// <summary>Prevents nonfinite, negative or incomplete primitive evidence from entering any phase aggregate.</summary>
    private static void RequireFinite(BlendNativeSkinGeometryWindow geometry)
    {
        if (geometry.VertexCount < 0 || geometry.UndefinedZeroNormalCount < 0 ||
            geometry.UndefinedZeroNormalCount > geometry.VertexCount ||
            !double.IsFinite(geometry.MaximumPositionError) || geometry.MaximumPositionError < 0 ||
            !double.IsFinite(geometry.MaximumNormalErrorDegrees) ||
            geometry.MaximumNormalErrorDegrees is < 0 or > 180 ||
            !double.IsFinite(geometry.MaximumRawNormalLengthChange) || geometry.MaximumRawNormalLengthChange < 0)
        {
            throw new NotSupportedException("Complete native geometry requires finite complete primitive bounds.");
        }
    }

    /// <summary>Copies the exact rejected interval and current candidate identity without evaluating geometry.</summary>
    private RejectedWindow WindowIdentity(int? phase, float first, float last)
    {
        return new RejectedWindow(phase ?? -1, BitConverter.SingleToInt32Bits(first),
            BitConverter.SingleToInt32Bits(last),
            _owner.NativeRevision, _owner.WorkItems);
    }

    /// <summary>Copies only bounded text from an already caught subdividable geometry exception.</summary>
    private RejectedWindow WindowException(int? phase, float first, float last, Exception failure)
    {
        return WindowIdentity(phase, first, last) with
        {
            ExceptionType = failure.GetType().FullName ?? failure.GetType().Name,
            ExceptionMessage = BlendNativeRefinementWorkContext.BoundedMessage(failure)
        };
    }

    /// <summary>Records the actual covering-window refusal, distinct from the terminal operation that exhausts work.</summary>
    /// <returns>False, preserving the exact original resource failure and its stack.</returns>
    private static bool RecordWindowFailure(Exception failure, RejectedWindow rejected)
    {
        var data = failure.Data;
        if (data.Contains(WindowRejectionDataPrefix + "PhaseIndex"))
        {
            return false;
        }

        data[WindowRejectionDataPrefix + "PhaseIndex"] = rejected.Phase;
        data[WindowRejectionDataPrefix + "IntervalFirstBits"] = rejected.FirstBits;
        data[WindowRejectionDataPrefix + "IntervalLastBits"] = rejected.LastBits;
        data[WindowRejectionDataPrefix + "NativeRevision"] = rejected.NativeRevision;
        data[WindowRejectionDataPrefix + "WorkItems"] = rejected.WorkItems;
        data[WindowRejectionDataPrefix + "Kind"] = rejected.IsNormal is { } normal
            ? normal ? "normal" : "position"
            : "exception";
        if (rejected.IsNormal is not null)
        {
            data[WindowRejectionDataPrefix + "Bound"] = rejected.Bound;
            data[WindowRejectionDataPrefix + "Limit"] = rejected.Limit;
        }
        else
        {
            data[WindowRejectionDataPrefix + "ExceptionType"] = rejected.ExceptionType;
            data[WindowRejectionDataPrefix + "ExceptionMessage"] = rejected.ExceptionMessage;
        }

        if (rejected.Position is { } context)
        {
            data[WindowRejectionDataPrefix + "Node"] = context.Node;
            data[WindowRejectionDataPrefix + "Mesh"] = context.Mesh;
            data[WindowRejectionDataPrefix + "Primitive"] = context.Primitive;
            data[WindowRejectionDataPrefix + "Skin"] = context.Skin ?? -1;
            data[WindowRejectionDataPrefix + "Vertex"] = context.Diagnostic.Vertex;
        }

        return false;
    }

    /// <summary>
    ///     Attaches only already measured scalar context, without wrapping the resource failure or evaluating another
    ///     vertex.
    /// </summary>
    /// <returns>False so the exception filter preserves the original failure; a rejected Data write also leaves it untouched.</returns>
    private static bool RecordPointFailure(Exception failure, RejectedSingleton rejected, double positionLimit)
    {
        var data = failure.Data;
        if (data.Contains(RejectionDataPrefix + "PhaseIndex"))
        {
            return false;
        }

        var normal = rejected.Rejection?.IsNormal ?? rejected.Measured.Position <= positionLimit;
        data[RejectionDataPrefix + "PhaseIndex"] = rejected.Phase;
        data[RejectionDataPrefix + "TimeBits"] = rejected.TimeBits;
        data[RejectionDataPrefix + "Seconds"] = BitConverter.Int32BitsToSingle(rejected.TimeBits);
        data[RejectionDataPrefix + "NativeRevision"] = rejected.NativeRevision;
        data[RejectionDataPrefix + "Kind"] = normal ? "normal" : "position";
        data[RejectionDataPrefix + "Bound"] = rejected.Rejection?.Bound ??
                                              (normal ? rejected.Measured.Angle : rejected.Measured.Position);
        data[RejectionDataPrefix + "Limit"] = rejected.Rejection?.Limit ??
                                              (normal ? BlendFidelityBounds.AngleMaximumDegrees : positionLimit);
        // A complete normal maximum does not identify its vertex. Never label its unrelated position maximum as that vertex.
        if (rejected.Position is { } context && (rejected.Rejection is not null || !normal))
        {
            data[RejectionDataPrefix + "Node"] = context.Node;
            data[RejectionDataPrefix + "Mesh"] = context.Mesh;
            data[RejectionDataPrefix + "Primitive"] = context.Primitive;
            data[RejectionDataPrefix + "Skin"] = context.Skin ?? -1;
            data[RejectionDataPrefix + "Vertex"] = context.Diagnostic.Vertex;
        }

        return false;
    }

    /// <summary>Attaches evidence only to an irreducible terminal refusal naming the exact original phase and stored instant.</summary>
    private static bool Matches(NotSupportedException failure, RejectedSingleton rejected)
    {
        return failure.Data[BlendNativeHierarchyPreparation.RefinementPhaseDataKey] is int phase &&
               phase == rejected.Phase &&
               failure.Data[BlendNativeHierarchyPreparation.RefinementTimeBitsDataKey] is int timeBits &&
               timeBits == rejected.TimeBits;
    }

    /// <summary>Retains exact original node/primitive and optional raw skin preparation identities.</summary>
    private readonly record struct Placement(int Node, int Primitive, int? Skin, BlendNativeSkinGeometry? Raw);

    /// <summary>
    ///     Constant-size maximum context; the existing 16 KiB fixed query reservation covers these stack values.
    ///     Phase accumulators and published fidelity records do not retain diagnostic contexts.
    /// </summary>
    private readonly record struct PositionContext(
        int Node,
        int Mesh,
        int Primitive,
        int? Skin,
        BlendNativePositionDiagnostic Diagnostic);

    /// <summary>
    ///     Retains one already measured failed singleton without retaining a pose, palette or source array.
    ///     The fixed value fits the existing 16 KiB geometry query reservation. The terminal slot resets per attempt;
    ///     the first resource-failure context survives those resets and names its original candidate revision.
    /// </summary>
    private readonly record struct RejectedSingleton(
        int Phase,
        int TimeBits,
        Accumulator Measured,
        PositionContext? Position,
        BlendNativeGeometryRejection? Rejection,
        long NativeRevision);

    /// <summary>One rejected current-attempt covering window; no source, palette or exception object is retained.</summary>
    /// <remarks>
    ///     The fixed values and at most 1024 message characters fit the existing 16 KiB query reservation.
    ///     Position operands can precede optional relational tightening; Bound alone is the final admission result.
    /// </remarks>
    private readonly record struct RejectedWindow(
        int Phase,
        int FirstBits,
        int LastBits,
        long NativeRevision,
        long WorkItems)
    {
        internal bool? IsNormal { get; init; }
        internal double Bound { get; init; }
        internal double Limit { get; init; }
        internal PositionContext? Position { get; init; }
        internal string? ExceptionType { get; init; }
        internal string? ExceptionMessage { get; init; }
    }

    /// <summary>Stores provisional scalar maxima without allocating one record for every diagnostic query.</summary>
    private struct Accumulator
    {
        internal double Position;
        internal double Angle;
        internal double Length;
        internal int Zero;
        internal bool Seen;

        /// <summary>Merges only accepted current-candidate evidence into this phase attempt.</summary>
        internal void Include(Accumulator window)
        {
            Position = Math.Max(Position, window.Position);
            Angle = Math.Max(Angle, window.Angle);
            Length = Math.Max(Length, window.Length);
            Zero = Math.Max(Zero, window.Zero);
            Seen = true;
        }
    }
}
