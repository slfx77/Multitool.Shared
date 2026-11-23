// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Compares unchanged four-slot native and written skin points at the same output time.</summary>
/// <remarks>
///     The complete range proof must execute first. This optional refinement bounds the smooth reference
///     difference by its endpoint residual and second derivative, then adds each execution's separate arithmetic error.
///     Runtime stores remain discontinuous; derivatives are never taken through a rounded value.
/// </remarks>
public sealed class SceneGranny2SkinMotion
{
    private readonly int _blenderSkin = -1;
    private readonly Scalar[][]? _blenderTransforms;
    private readonly SceneAffineMatrixEnvelope[]? _destinationRuntime;
    private readonly Scalar[][] _original;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly SceneSkinPositionPalette? _palette;
    private readonly SceneSourcePoseEnclosure _source;
    private readonly SceneAffineMatrixEnvelope[]? _sourceRuntime;
    private readonly Scalar[][] _written;

    /// <summary>Takes exclusive ownership of three completed palette phases and borrows the exact source owner.</summary>
    internal SceneGranny2SkinMotion(SceneSourcePoseEnclosure source, Scalar[][] original, Scalar[][] written,
        SceneHierarchyOutputTransform? output)
        : this(source, original, written, output, null, CancellationToken.None)
    {
    }

    /// <summary>Completes optional runtime contractions before the exact existing palette publishes this owner.</summary>
    /// <param name="source">Exact completed source window.</param>
    /// <param name="original">Three owned native palette phases.</param>
    /// <param name="written">Three owned destination palette phases.</param>
    /// <param name="output">Their unchanged output context.</param>
    /// <param name="palette">The original fully admitted matching palette, or null for position-only evidence.</param>
    /// <param name="token">Cancels per-joint contraction before any attachment.</param>
    /// <remarks>
    ///     Completed same-window images also tighten each owned phase's execution error. The common
    ///     smooth references and derivatives remain unchanged; source stays in document space, while destination
    ///     already includes its output root. No owner is published until every joint completes.
    /// </remarks>
    internal SceneGranny2SkinMotion(SceneSourcePoseEnclosure source, Scalar[][] original, Scalar[][] written,
        SceneHierarchyOutputTransform? output, SceneSkinPositionPalette? palette, CancellationToken token)
    {
        _source = source;
        _original = original;
        _written = written;
        _output = output;
        _palette = palette;
        if (palette is null)
        {
            return;
        }

        _sourceRuntime = new SceneAffineMatrixEnvelope[palette.JointCount];
        _destinationRuntime = new SceneAffineMatrixEnvelope[palette.JointCount];
        var remainderScale = (Bound.Exact(source.StopSeconds) - Bound.Exact(source.StartSeconds)).Square() /
                             Bound.Exact(8);
        for (var joint = 0; joint < palette.JointCount; joint++)
        {
            token.ThrowIfCancellationRequested();
            var entry = palette.Joint(joint);
            _sourceRuntime[joint] = SceneMotionRuntimeImages.Contract(entry.SourceRuntime,
                original[0].AsSpan(joint * 16, 16), original[1].AsSpan(joint * 16, 16),
                original[2].AsSpan(joint * 16, 16), remainderScale, token);
            _destinationRuntime[joint] = SceneMotionRuntimeImages.Contract(entry.DestinationRuntime,
                written[0].AsSpan(joint * 16, 16), written[1].AsSpan(joint * 16, 16),
                written[2].AsSpan(joint * 16, 16), remainderScale, token);
            for (var phase = 0; phase < 3; phase++)
            {
                SceneMotionRuntimeImages.ContractErrors(original[phase].AsSpan(joint * 16, 16), _sourceRuntime[joint],
                    token);
                SceneMotionRuntimeImages.ContractErrors(written[phase].AsSpan(joint * 16, 16),
                    _destinationRuntime[joint], token);
            }
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>
    ///     Retains the separately qualified Blender channel and static modifier owners without GLB arithmetic
    ///     substitution.
    /// </summary>
    internal SceneGranny2SkinMotion(SceneSourcePoseEnclosure source, int skin, Scalar[][] original, Scalar[][] written,
        SceneHierarchyOutputTransform? output, IReadOnlyList<Bound> targetToArmature,
        IReadOnlyList<Bound> armatureToTarget, IReadOnlyList<Bound> meshWorld, CancellationToken token)
        : this(source, original, written, output)
    {
        token.ThrowIfCancellationRequested();
        _blenderSkin = skin;
        _blenderTransforms =
            [BlenderConstant(targetToArmature), BlenderConstant(armatureToTarget), BlenderConstant(meshWorld)];
    }

    /// <summary>Checks the exact original phase owner rather than inferring correspondence from overlapping values.</summary>
    internal bool Matches(SceneSkinPositionPalette palette)
    {
        return ReferenceEquals(_palette, palette);
    }

    /// <summary>Returns one optional completed native stored palette image in document space.</summary>
    internal SceneAffineMatrixEnvelope? SourceRuntime(int joint)
    {
        return _sourceRuntime?[joint];
    }

    /// <summary>Returns one optional completed target palette image with its actual output transform already applied.</summary>
    internal SceneAffineMatrixEnvelope? DestinationRuntime(int joint)
    {
        return _destinationRuntime?[joint];
    }

    /// <summary>Refines a completed original source direction range using the same four-byte native kernel.</summary>
    /// <param name="indices">All four original ordered slots, including duplicate and zero-weight entries.</param>
    /// <param name="sourceWeights">Their unchanged original bytes, without renormalization.</param>
    /// <param name="direction">The exact stored source normal before output conversion.</param>
    /// <param name="completedOriginal">
    ///     At least three already admitted original stored direction intervals; trailing lanes
    ///     remain unchanged.
    /// </param>
    /// <param name="cancellationToken">Cancels optional arithmetic and atomic publication.</param>
    /// <exception cref="ArgumentException">The original result, vector or influence domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">No partial direction refinement is published.</exception>
    /// <remarks>
    ///     The caller first runs TransformDirectionDefined on its exact original palette. This optional
    ///     second image does not replace that admission, move normalization/output across source stores, or alter
    ///     byte-to-Float32 conversion and paired reduction. Unsupported optional arithmetic keeps all three lanes.
    /// </remarks>
    public void RefineSourceDirection(ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights,
        Vector3 direction, Span<Bound> completedOriginal, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (completedOriginal.Length < 3)
        {
            throw new ArgumentException("A source direction requires three completed lanes.",
                nameof(completedOriginal));
        }

        if (indices.Length != 4 || sourceWeights.Length != 4 || !SceneValidation.IsFinite(direction))
        {
            throw new ArgumentException(
                "Source direction refinement requires four original slots and a finite stored vector.");
        }

        for (var slot = 0; slot < indices.Length; slot++)
        {
            if ((uint)indices[slot] >= (uint)(_original[0].Length / 16))
            {
                throw new ArgumentException("Every source direction slot must address the retained palette.",
                    nameof(indices));
            }
        }

        for (var axis = 0; axis < 3; axis++)
        {
            if (!double.IsFinite(completedOriginal[axis].Low) || !double.IsFinite(completedOriginal[axis].High) ||
                completedOriginal[axis].Low > completedOriginal[axis].High)
            {
                throw new ArgumentException("The original direction proof must be finite and complete.",
                    nameof(completedOriginal));
            }
        }

        if (_sourceRuntime is null)
        {
            return;
        }

        try
        {
            Span<Bound> candidate = stackalloc Bound[3];
            SceneGranny2SkinBounds.TransformDirectionDefined(direction, indices, sourceWeights,
                _sourceRuntime, candidate, cancellationToken);
            for (var axis = 0; axis < 3; axis++)
            {
                var original = completedOriginal[axis];
                var low = candidate[axis].Low > original.Low ? candidate[axis].Low : original.Low;
                var high = candidate[axis].High < original.High ? candidate[axis].High : original.High;
                if (low > high)
                {
                    return;
                }

                candidate[axis] = Bound.FromBounds(low, high);
            }

            cancellationToken.ThrowIfCancellationRequested();
            candidate.CopyTo(completedOriginal);
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Returns a no-larger complete displacement after the same vertex's original native proof succeeds.</summary>
    /// <param name="indices">Four ordered palette identities, preserving duplicate and zero-weight slots.</param>
    /// <param name="sourceWeights">Original four weight bytes.</param>
    /// <param name="writtenWeights">Actual emitted weights.</param>
    /// <param name="position">Unchanged stored vertex position.</param>
    /// <param name="originalBound">Completed original Euclidean bound.</param>
    /// <param name="cancellationToken">Cancels each phase and publication.</param>
    /// <returns>The smaller of independent complete bounds; unsupported optional arithmetic retains the original.</returns>
    /// <remarks>O(1) arithmetic and stack storage per vertex; no key traversal, source resampling or heap arrays.</remarks>
    public double Refine(ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double originalBound,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_blenderTransforms is not null)
        {
            throw new InvalidOperationException("Blender motion requires its actual modifier execution profile.");
        }

        if (!double.IsFinite(originalBound) || originalBound < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(originalBound));
        }

        if (indices.Length != 4 || sourceWeights.Length != 4 || writtenWeights.Length != 4)
        {
            throw new ArgumentException("Motion comparison requires all four original influence slots.");
        }

        if (!SceneValidation.IsFinite(position))
        {
            throw new ArgumentException("Motion positions must be finite.", nameof(position));
        }

        for (var slot = 0; slot < 4; slot++)
        {
            if ((uint)indices[slot] >= (uint)(_original[0].Length / 16) || !float.IsFinite(writtenWeights[slot]))
            {
                throw new ArgumentException("Motion slots must address this palette with finite written weights.");
            }
        }

        try
        {
            Span<Scalar> sources = stackalloc Scalar[9];
            Span<Scalar> targets = stackalloc Scalar[18];
            Span<Scalar> sourcePoint = stackalloc Scalar[3];
            Span<Scalar> targetMatrices = stackalloc Scalar[64];
            for (var phase = 0; phase < 3; phase++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SceneGranny2SkinTaylor.TransformPosition(position, indices, sourceWeights, _original[phase],
                    sourcePoint, cancellationToken);
                for (var axis = 0; axis < 3; axis++)
                {
                    var value = sourcePoint[axis];
                    if (_output is not null)
                    {
                        value = Scalar.Constant(0);
                        for (var lane = 0; lane < 3; lane++)
                        {
                            value = value.Add(sourcePoint[lane].Multiply(new Scalar(
                                _output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
                        }
                    }

                    value.RequireFinite();
                    sources[phase * 3 + axis] = value;
                }

                for (var slot = 0; slot < 4; slot++)
                {
                    _written[phase].AsSpan(indices[slot] * 16, 16).CopyTo(targetMatrices.Slice(slot * 16, 16));
                }

                SceneGranny2SkinPosition.EncloseDestination(targetMatrices, writtenWeights, position,
                    targets.Slice(phase * 6, 6), cancellationToken);
            }

            var duration = Bound.Exact(_source.StopSeconds) - Bound.Exact(_source.StartSeconds);
            var remainderScale = duration.Square() / Bound.Exact(8);
            var normSquared = Bound.Exact(0);
            for (var axis = 0; axis < 3; axis++)
            {
                var maximum = 0d;
                for (var grouping = 0; grouping < 2; grouping++)
                {
                    var lane = grouping * 3 + axis;
                    var first = (targets[6 + lane].Value - sources[3 + axis].Value).Magnitude();
                    var last = (targets[12 + lane].Value - sources[6 + axis].Value).Magnitude();
                    var curvature = (targets[lane].Second - sources[axis].Second).Magnitude();
                    var bound = Bound.Exact(Math.Max(first, last)) + remainderScale * Bound.Exact(curvature) +
                                Bound.Exact(targets[lane].Error) + Bound.Exact(sources[axis].Error);
                    maximum = Math.Max(maximum, bound.High);
                }

                normSquared += Bound.Exact(maximum).Square();
            }

            var candidate = normSquared.Sqrt().High;
            cancellationToken.ThrowIfCancellationRequested();
            return double.IsFinite(candidate) ? Math.Min(originalBound, candidate) : originalBound;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            return originalBound;
        }
        catch (ArithmeticException)
        {
            return originalBound;
        }
    }

    /// <summary>Bounds the same original skin point against Blender's actual weighted-displacement modifier.</summary>
    /// <param name="source">The exact completed source window used during preparation.</param>
    /// <param name="skin">The unchanged original skin ordinal.</param>
    /// <param name="indices">All four original joint slots.</param>
    /// <param name="sourceWeights">All four original weight bytes.</param>
    /// <param name="groupJoints">Actual unique increasing Blender groups.</param>
    /// <param name="groupWeights">Their stored Float32 weights.</param>
    /// <param name="sourcePosition">Original stored point.</param>
    /// <param name="writtenPosition">Corresponding emitted stored point.</param>
    /// <param name="originalBound">Complete existing displacement bound.</param>
    /// <param name="token">Cancels every phase and final publication.</param>
    /// <returns>The smaller complete bound; unsupported optional arithmetic leaves the old bound unchanged.</returns>
    /// <remarks>
    ///     Endpoint residual plus h-squared/8 times residual curvature retains the common output parameter.
    ///     Native source and Blender execution errors remain separate. Lookup, stores, flushing, weight threshold,
    ///     reciprocal and both modifier-space transforms remain actual execution obligations, not differentiated operations.
    /// </remarks>
    public double RefineBlender(SceneSourcePoseEnclosure source, int skin, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<int> groupJoints, ReadOnlySpan<float> groupWeights,
        Vector3 sourcePosition, Vector3 writtenPosition, double originalBound, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (_blenderTransforms is null || !ReferenceEquals(source, _source) || skin != _blenderSkin)
        {
            throw new ArgumentException("Blender motion requires its exact source, skin and output window.");
        }

        if (indices.Length != 4 || sourceWeights.Length != 4 || groupJoints.Length != groupWeights.Length ||
            groupJoints.Length > 4)
        {
            throw new ArgumentException("Blender motion retains four source slots and at most four actual groups.");
        }

        if (!SceneValidation.IsFinite(sourcePosition) || !SceneValidation.IsFinite(writtenPosition) ||
            !double.IsFinite(originalBound) || originalBound < 0)
        {
            throw new ArgumentException("Blender motion requires finite points and a completed nonnegative bound.");
        }

        for (var slot = 0; slot < 4; slot++)
        {
            if ((uint)indices[slot] >= (uint)(_original[0].Length / 16))
            {
                throw new ArgumentOutOfRangeException(nameof(indices));
            }
        }

        for (var group = 0; group < groupJoints.Length; group++)
        {
            if ((uint)groupJoints[group] >= (uint)(_written[0].Length / 16) ||
                (group > 0 && groupJoints[group] <= groupJoints[group - 1]) ||
                !float.IsFinite(groupWeights[group]) || groupWeights[group] < 0 || groupWeights[group] > 1)
            {
                throw new ArgumentException(
                    "Blender groups must preserve their actual unique stored order and weights.");
            }
        }

        try
        {
            Span<Scalar> sources = stackalloc Scalar[9];
            Span<Scalar> targets = stackalloc Scalar[9];
            Span<Scalar> point = stackalloc Scalar[3];
            Span<Scalar> converted = stackalloc Scalar[3];
            for (var phase = 0; phase < 3; phase++)
            {
                token.ThrowIfCancellationRequested();
                SceneGranny2SkinTaylor.TransformPosition(sourcePosition, indices, sourceWeights, _original[phase],
                    point, token);
                for (var axis = 0; axis < 3; axis++)
                {
                    var value = point[axis];
                    if (_output is not null)
                    {
                        value = new Scalar(_output.IdealSourceTransform.Components[12 + axis], default, default, 0);
                        for (var lane = 0; lane < 3; lane++)
                        {
                            value = value.Add(point[lane].Multiply(new Scalar(
                                _output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
                        }
                    }

                    value.RequireFinite();
                    sources[phase * 3 + axis] = value;
                }

                BlenderPosition(writtenPosition, groupJoints, groupWeights, _written[phase], _blenderTransforms, point,
                    token);
                BlenderTransform(_blenderTransforms[2], point, converted);
                converted.CopyTo(targets.Slice(phase * 3, 3));
            }

            var duration = Bound.Exact(_source.StopSeconds) - Bound.Exact(_source.StartSeconds);
            var scale = duration.Square() / Bound.Exact(8);
            var squared = Bound.Exact(0);
            for (var axis = 0; axis < 3; axis++)
            {
                var first = (targets[3 + axis].Value - sources[3 + axis].Value).Magnitude();
                var last = (targets[6 + axis].Value - sources[6 + axis].Value).Magnitude();
                var curvature = (targets[axis].Second - sources[axis].Second).Magnitude();
                var bound = Bound.Exact(Math.Max(first, last)) + scale * Bound.Exact(curvature) +
                            Bound.Exact(targets[axis].Error) + Bound.Exact(sources[axis].Error);
                squared += bound.Square();
            }

            var candidate = squared.Sqrt().High;
            token.ThrowIfCancellationRequested();
            return double.IsFinite(candidate) ? Math.Min(originalBound, candidate) : originalBound;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            return originalBound;
        }
        catch (ArithmeticException)
        {
            return originalBound;
        }
    }

    /// <summary>Retains every lane of an independently admitted static matrix as one time-independent premise.</summary>
    internal static Scalar[] BlenderConstant(IReadOnlyList<Bound> matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (matrix.Count != 16)
        {
            throw new ArgumentException("Blender matrices require sixteen lanes.", nameof(matrix));
        }

        var result = new Scalar[16];
        for (var lane = 0; lane < 16; lane++)
        {
            result[lane] = new Scalar(matrix[lane], default, default, 0);
            result[lane].RequireFinite();
        }

        return result;
    }

    /// <summary>Retains Blender's four-product SSE pair reduction, including computed homogeneous lanes.</summary>
    internal static Scalar[] BlenderProduct(ReadOnlySpan<Scalar> left, ReadOnlySpan<Scalar> right,
        CancellationToken token)
    {
        if (left.Length != 16 || right.Length != 16)
        {
            throw new ArgumentException("Blender products require complete matrices.");
        }

        var result = new Scalar[16];
        for (var row = 0; row < 4; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var axis = 0; axis < 4; axis++)
            {
                var a = BlenderMultiply(left[row * 4], right[axis]);
                var b = BlenderMultiply(left[row * 4 + 1], right[4 + axis]);
                var c = BlenderMultiply(left[row * 4 + 2], right[8 + axis]);
                var d = BlenderMultiply(left[row * 4 + 3], right[12 + axis]);
                result[row * 4 + axis] = BlenderAdd(BlenderAdd(a, b), BlenderAdd(c, d));
            }
        }

        return result;
    }

    /// <summary>Follows armature_deform.cc's stored weighted displacement, total and reciprocal branches.</summary>
    private static void BlenderPosition(Vector3 position, ReadOnlySpan<int> groups, ReadOnlySpan<float> weights,
        ReadOnlySpan<Scalar> channels, Scalar[][] transforms, Span<Scalar> destination, CancellationToken token)
    {
        Span<Scalar> input = stackalloc Scalar[3];
        input[0] = Scalar.Constant(position.X);
        input[1] = Scalar.Constant(position.Y);
        input[2] = Scalar.Constant(position.Z);
        Span<Scalar> point = stackalloc Scalar[3];
        BlenderTransform(transforms[0], input, point);
        Span<Scalar> originalPoint = stackalloc Scalar[3];
        point.CopyTo(originalPoint);
        Span<Scalar> delta = stackalloc Scalar[3];
        delta.Clear();
        Span<Scalar> moved = stackalloc Scalar[3];
        var total = Scalar.Constant(0);
        for (var group = 0; group < groups.Length; group++)
        {
            token.ThrowIfCancellationRequested();
            if (weights[group] <= 0)
            {
                continue;
            }

            var weight = BlenderInput(Scalar.Constant(weights[group]));
            BlenderTransform(channels.Slice(groups[group] * 16, 16), point, moved);
            for (var axis = 0; axis < 3; axis++)
            {
                var difference = BlenderStore(BlenderInput(moved[axis]).Subtract(BlenderInput(point[axis])));
                delta[axis] = BlenderAdd(delta[axis], BlenderMultiply(weight, difference));
            }

            total = BlenderAdd(total, weight);
        }

        const float threshold = .0001f;
        if (total.HighInclusive > threshold)
        {
            if (total.LowInclusive <= threshold)
            {
                throw new NotSupportedException(
                    "Blender motion cannot differentiate an uncertain weight-threshold branch.");
            }

            var reciprocal = Bound.Exact(1) / Bound.FromBounds(total.LowInclusive, total.HighInclusive);
            var scale = BlenderStore(new Scalar(reciprocal, default, default, 0));
            for (var axis = 0; axis < 3; axis++)
            {
                point[axis] = BlenderAdd(point[axis], BlenderMultiply(delta[axis], scale));
            }

            ContractBlenderPointReference(originalPoint, groups, weights, channels, scale, point, token);
        }

        BlenderTransform(transforms[1], point, destination);
    }

    /// <summary>Contracts repeated occurrences of the same input point without changing the modifier's execution error.</summary>
    /// <param name="originalPoint">The same three armature-space coordinates used in every displacement.</param>
    /// <param name="groups">Actual ordered group identities.</param>
    /// <param name="weights">Their stored weights.</param>
    /// <param name="channels">Complete channel Taylor matrices.</param>
    /// <param name="scale">The admitted stored reciprocal reference.</param>
    /// <param name="completed">The completed movement and its unchanged runtime errors.</param>
    /// <param name="token">Cancels each coordinate before the optional owner publishes a result.</param>
    /// <remarks>
    ///     The exact-real reference p + r*sum(w*(C*p-p)) equals
    ///     (I + r*sum(w*(C-I)))*p. Only that reference and its derivatives are intersected;
    ///     every stored subtraction, multiply, addition, reciprocal and flush retains the original error.
    ///     The reciprocal is neither replaced by an ideal weight normalization nor canceled.
    /// </remarks>
    private static void ContractBlenderPointReference(ReadOnlySpan<Scalar> originalPoint,
        ReadOnlySpan<int> groups, ReadOnlySpan<float> weights, ReadOnlySpan<Scalar> channels,
        Scalar scale, Span<Scalar> completed, CancellationToken token)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var value = Scalar.Constant(0);
            for (var lane = 0; lane < 4; lane++)
            {
                var identity = Scalar.Constant(lane == axis ? 1 : 0);
                var delta = Scalar.Constant(0);
                for (var group = 0; group < groups.Length; group++)
                {
                    if (weights[group] <= 0)
                    {
                        continue;
                    }

                    var channel = channels[groups[group] * 16 + lane * 4 + axis];
                    delta = delta.Add(Scalar.Constant(weights[group]).Multiply(channel.Subtract(identity)));
                }

                var coefficient = identity.Add(scale.Multiply(delta));
                value = value.Add(lane == 3 ? coefficient : originalPoint[lane].Multiply(coefficient));
            }

            value.RequireFinite();
            var original = completed[axis];
            completed[axis] = new Scalar(IntersectReference(original.Value, value.Value),
                IntersectReference(original.First, value.First), IntersectReference(original.Second, value.Second),
                original.Error);
        }
    }

    /// <summary>Intersects two enclosures of the identical smooth reference, refusing inconsistent optional evidence.</summary>
    /// <param name="original">The completed operation-order enclosure.</param>
    /// <param name="candidate">The equivalent coefficient enclosure.</param>
    /// <returns>Their common enclosure.</returns>
    private static Bound IntersectReference(Bound original, Bound candidate)
    {
        var low = Math.Max(original.Low, candidate.Low);
        var high = Math.Min(original.High, candidate.High);
        if (low > high)
        {
            throw new ArithmeticException("Equivalent Blender reference bounds do not intersect.");
        }

        return Bound.FromBounds(low, high);
    }

    /// <summary>Uses Blender's ordered point reduction and explicit final vector store.</summary>
    private static void BlenderTransform(ReadOnlySpan<Scalar> matrix, ReadOnlySpan<Scalar> point, Span<Scalar> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = Scalar.Constant(0);
            for (var lane = 0; lane < 3; lane++)
            {
                sum = BlenderAdd(sum, BlenderMultiply(point[lane], matrix[lane * 4 + axis]));
            }

            result[axis] = BlenderAdd(sum, matrix[12 + axis]);
        }
    }

    /// <summary>Includes optional input flushing without differentiating the flushed value.</summary>
    private static Scalar BlenderInput(Scalar value)
    {
        const double minimumNormal = 1.1754943508222875E-38;
        if (value.LowInclusive >= minimumNormal || value.HighInclusive <= -minimumNormal ||
            (value.LowInclusive.Equals(0d) && value.HighInclusive.Equals(0d)))
        {
            return value;
        }

        return new Scalar(value.Value, value.First, value.Second,
            SceneHierarchyArithmetic.Sum(value.Error, minimumNormal));
    }

    /// <summary>Bounds unfused and contracted scalar operations conservatively with the same smooth reference.</summary>
    private static Scalar BlenderAdd(Scalar left, Scalar right)
    {
        return BlenderStore(BlenderInput(left).Add(BlenderInput(right)));
    }

    /// <summary>Encloses a Blender scalar product with optional input flushing and the explicit rounded Float32 store.</summary>
    /// <param name="left">The left reference and runtime-error enclosure.</param>
    /// <param name="right">The right reference and runtime-error enclosure.</param>
    /// <returns>The product's smooth reference, derivatives and separately charged runtime error.</returns>
    /// <exception cref="NotSupportedException">The completed product cannot be enclosed finitely.</exception>
    private static Scalar BlenderMultiply(Scalar left, Scalar right)
    {
        return BlenderStore(BlenderInput(left).Multiply(BlenderInput(right)));
    }

    /// <summary>Charges primitive rounding, binary32 storage and optional output flushing independently.</summary>
    private static Scalar BlenderStore(Scalar value)
    {
        var result = BlenderInput(value.Round(Math.ScaleB(1d, -53), double.Epsilon).StoreFloat32());
        result.RequireFinite();
        return result;
    }
}
