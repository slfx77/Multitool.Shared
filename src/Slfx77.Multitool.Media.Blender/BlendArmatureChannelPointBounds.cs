// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Contracts an actual channel's factors against a point before taking independent matrix-lane magnitudes.</summary>
/// <remarks>
///     This optional destination-only proof keeps every matrix product and transform rounding loss. It does
///     not replace an inverse with its ideal value, assume an affine inverse border, or compare against source skinning.
///     Four sixteen-lane local residual arrays, borrowed factors, an optional exact joint reference image and four
///     diagnostic widths use at most 2432 retained bytes per joint; preparation and a query use at most 16 KiB fixed
///     scratch. The binding reserves and charges these costs first. When the joint's hierarchy node carries Core's
///     destination point recurrence, the joint-world stage also intersects the exact reference image plus that
///     contracted destination error; the interval image remains and bounds the result on its own.
/// </remarks>
internal sealed class BlendArmatureChannelPointBounds
{
    internal const long RetainedBytes = 2432;
    internal const long WorkingBytes = 16_384;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private readonly BlendMatrixEnvelope _armatureInverse;
    private readonly double _armatureInverseWidth;
    private readonly BlendMatrixEnvelope _helper;
    private readonly double _helperWidth;
    private readonly BlendMatrixEnvelope _inverseRest;
    private readonly double _inverseRestWidth;
    private readonly BlendMatrixInverseWitness? _inverseWitness;
    private readonly SceneHierarchyNodeError? _jointNode;
    private readonly BlendMatrixEnvelope? _jointReference;
    private readonly BlendMatrixEnvelope _jointWorld;
    private readonly double _jointWorldWidth;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly double[][] _residuals;

    /// <summary>Borrows the exact graph factors and owns four complete local residual arrays.</summary>
    [SuppressMessage("Sonar", "S107", Justification =
        "Retains the exact channel factors, the completed channel and both optional contraction owners.")]
    private BlendArmatureChannelPointBounds(BlendMatrixEnvelope inverseRest, BlendMatrixEnvelope helper,
        BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse, BlendMatrixEnvelope channel,
        double[][] residuals, BlendMatrixInverseWitness? inverseWitness, SceneHierarchyNodeError? jointNode,
        SceneHierarchyOutputTransform? output)
    {
        _inverseRest = inverseRest;
        _helper = helper;
        _jointWorld = jointWorld;
        _armatureInverse = armatureInverse;
        Channel = channel;
        _residuals = residuals;
        _inverseWitness = inverseWitness;
        _jointNode = jointNode;
        _output = output;
        _jointReference = jointNode is null ? null : BlendMatrixEnvelope.FromAffine(jointNode.ReferenceWorld);
        _inverseRestWidth = BlendArmaturePointDiagnostic.MatrixWidth(inverseRest);
        _helperWidth = BlendArmaturePointDiagnostic.MatrixWidth(helper);
        _jointWorldWidth = BlendArmaturePointDiagnostic.MatrixWidth(jointWorld);
        _armatureInverseWidth = BlendArmaturePointDiagnostic.MatrixWidth(armatureInverse);
    }

    /// <summary>The exact original completed runtime channel whose point result may be refined.</summary>
    internal BlendMatrixEnvelope Channel { get; }

    /// <summary>
    ///     Fixed work charged before the original contraction, the inverse contraction and the bounded joint recurrence
    ///     begin.
    /// </summary>
    internal int QueryWorkItems =>
        (_inverseWitness is null ? 1 : 2) + (_jointNode?.DestinationPointComparisonWork ?? 0);

    /// <summary>Prepares only local product residuals; unsupported optional evidence preserves the original channel.</summary>
    internal static BlendArmatureChannelPointBounds? TryCreate(BlendMatrixEnvelope inverseRest,
        BlendMatrixEnvelope helper, BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse,
        BlendMatrixEnvelope channel, CancellationToken token)
    {
        return TryCreate(inverseRest, helper, jointWorld, armatureInverse, channel, null, null, null, token);
    }

    /// <summary>Associates optional inverse evidence only with its exact original factor and completed channel graph.</summary>
    internal static BlendArmatureChannelPointBounds? TryCreate(BlendMatrixEnvelope inverseRest,
        BlendMatrixEnvelope helper, BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse,
        BlendMatrixEnvelope channel, BlendMatrixInverseWitness? inverseWitness, CancellationToken token)
    {
        return TryCreate(inverseRest, helper, jointWorld, armatureInverse, channel, inverseWitness, null, null, token);
    }

    /// <summary>
    ///     Associates optional inverse and joint-node evidence only with their exact original factors and completed
    ///     channel graph.
    /// </summary>
    /// <param name="inverseRest">Blender's actual inverse of the stored edit-bone rest.</param>
    /// <param name="helper">The stored helper parent inverse.</param>
    /// <param name="jointWorld">The window's actual destination joint world, including its executed output root.</param>
    /// <param name="armatureInverse">The actual armature world inverse.</param>
    /// <param name="channel">The completed runtime channel produced from the same factors.</param>
    /// <param name="inverseWitness">Optional reciprocal evidence for the inverse rest.</param>
    /// <param name="jointNode">Optional hierarchy evidence whose destination image is exactly the joint world.</param>
    /// <param name="output">The window's output owner required by the node's destination recurrence.</param>
    /// <param name="token">Cancels residual preparation before publication.</param>
    /// <returns>The proof, or null when the replayed graph differs or its arithmetic is unsupported.</returns>
    /// <exception cref="ArgumentException">A witness or node does not belong to its exact factor.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact interval endpoints establish correspondence with the original channel graph; a tolerance cannot establish that identity.")]
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps every exact channel factor and both optional evidence owners explicit at the single construction site.")]
    internal static BlendArmatureChannelPointBounds? TryCreate(BlendMatrixEnvelope inverseRest,
        BlendMatrixEnvelope helper, BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse,
        BlendMatrixEnvelope channel, BlendMatrixInverseWitness? inverseWitness, SceneHierarchyNodeError? jointNode,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (inverseWitness is not null && !ReferenceEquals(inverseWitness.Inverse, inverseRest))
        {
            throw new ArgumentException("An inverse witness belongs to its exact original inverse envelope.",
                nameof(inverseWitness));
        }

        if (jointNode is not null)
        {
            var image = BlendMatrixEnvelope.FromAffine(jointNode.DestinationRuntimeWorld);
            for (var lane = 0; lane < 16; lane++)
            {
                if (!image.Components[lane].Low.Equals(jointWorld.Components[lane].Low) ||
                    !image.Components[lane].High.Equals(jointWorld.Components[lane].High))
                {
                    throw new ArgumentException("A joint node belongs to its exact destination joint world envelope.",
                        nameof(jointNode));
                }
            }
        }

        try
        {
            var residuals = new double[4][];
            var target = Product(helper, jointWorld, out residuals[0], token);
            var world = Product(Identity, target, out residuals[1], token);
            var pose = Product(world, armatureInverse, out residuals[2], token);
            var actual = Product(inverseRest, pose, out residuals[3], token);
            // A witness must describe the same executed graph as the already completed original channel.
            for (var lane = 0; lane < 16; lane++)
            {
                if (!actual.Components[lane].Low.Equals(channel.Components[lane].Low) ||
                    !actual.Components[lane].High.Equals(channel.Components[lane].High))
                {
                    return null;
                }
            }

            token.ThrowIfCancellationRequested();
            return new BlendArmatureChannelPointBounds(inverseRest, helper, jointWorld, armatureInverse,
                channel, residuals, inverseWitness, jointNode, output);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Intersects only a complete finite independent destination enclosure, leaving output unchanged on failure.</summary>
    internal void Refine(ReadOnlySpan<B> point, Span<B> destination, CancellationToken token)
    {
        Refine(point, destination, out _, token);
    }

    /// <summary>Copies existing terms for one local axis; the original arithmetic and intersection remain unchanged.</summary>
    internal void Refine(ReadOnlySpan<B> point, Span<B> destination,
        out BlendArmaturePointDiagnostic diagnostic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 3 || destination.Length < 3)
        {
            throw new ArgumentException("A channel point requires three coordinates.");
        }

        var start = BlendArmaturePointDiagnostic.Start(point, destination);
        var context = start with
        {
            PointProof = true, InverseWitness = _inverseWitness is not null,
            InverseRestWidth = _inverseRestWidth, HelperWidth = _helperWidth,
            JointWorldWidth = _jointWorldWidth, ArmatureInverseWidth = _armatureInverseWidth
        };
        var selected = context.Axis;
        try
        {
            Span<B> original = stackalloc B[4];
            point.CopyTo(original);
            original[3] = B.Exact(1);
            Span<B> restPoint = stackalloc B[4];
            Span<B> next = stackalloc B[4];
            Span<B> reference = stackalloc B[4];
            ExactTransform(original, _inverseRest, restPoint);
            ExactTransform(restPoint, _helper, reference);
            JointTransform(reference, next, ref context, token);
            ExactTransform(next, _armatureInverse, reference);
            context = context with { ReferenceBefore = reference[selected] };
            _inverseWitness?.RefineReference(original, _helper, _jointWorld, _armatureInverse, reference, token);
            context = context with { ReferenceAfter = reference[selected] };

            Span<B> beforeArmature = stackalloc B[4];
            Residual(restPoint, _residuals[0], beforeArmature);
            Span<B> term = stackalloc B[4];
            Residual(restPoint, _residuals[1], term);
            for (var axis = 0; axis < 4; axis++)
            {
                beforeArmature[axis] += term[axis];
            }

            ExactTransform(beforeArmature, _armatureInverse, next);
            Residual(restPoint, _residuals[2], term);
            context = context with
            {
                TargetWorldResidual = next[selected].Magnitude(), PoseResidual = term[selected].Magnitude()
            };
            for (var axis = 0; axis < 4; axis++)
            {
                reference[axis] += next[axis] + term[axis];
            }

            Residual(original, _residuals[3], term);
            context = context with { ChannelResidual = term[selected].Magnitude() };

            Span<B> candidate = stackalloc B[3];
            var complete = true;
            for (var axis = 0; axis < 3; axis++)
            {
                token.ThrowIfCancellationRequested();
                var value = reference[axis] + term[axis];
                var error = TransformError(point, Channel, axis);
                value += B.FromBounds(-error, error);
                if (axis == selected)
                {
                    context = context with { TransformResidual = error, Candidate = value };
                }

                var low = Math.Max(destination[axis].Low, value.Low);
                var high = Math.Min(destination[axis].High, value.High);
                if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
                {
                    complete = false;
                    break;
                }

                candidate[axis] = B.FromBounds(low, high);
            }

            token.ThrowIfCancellationRequested();
            if (complete)
            {
                candidate.CopyTo(destination);
                context = context with { Completed = true, After = candidate[selected] };
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
        }

        diagnostic = context;
    }

    /// <summary>
    ///     Applies the joint world's interval lanes, then intersects the exact reference image widened by the contracted
    ///     destination error.
    /// </summary>
    /// <param name="point">The joint-local point after the inverse rest and helper factors, with its actual fourth coordinate.</param>
    /// <param name="result">
    ///     Receives the four joint-world coordinates; lanes are replaced only by a complete finite
    ///     intersection.
    /// </param>
    /// <param name="context">Receives the selected axis's joint-stage intervals and contraction radius.</param>
    /// <param name="token">Cancels the bounded ancestor traversal and publication.</param>
    /// <remarks>
    ///     The recurrence bounds the destination-minus-reference difference for a point whose fourth coordinate
    ///     is exactly one, so the actual point is rescaled by its strictly positive fourth coordinate and the bound is
    ///     scaled back by that coordinate's magnitude. A missing recurrence, a nonpositive fourth coordinate or any
    ///     nonfinite lane keeps the interval image unchanged.
    /// </remarks>
    private void JointTransform(ReadOnlySpan<B> point, Span<B> result, ref BlendArmaturePointDiagnostic context,
        CancellationToken token)
    {
        ExactTransform(point, _jointWorld, result);
        var selected = context.Axis;
        context = context with { JointStageBefore = result[selected], JointStageAfter = result[selected] };
        if (_jointNode is null || _jointReference is null || _output is null ||
            _jointNode.DestinationPointComparisonWork == 0)
        {
            return;
        }

        var scale = point[3];
        if (scale.Low <= 0)
        {
            return;
        }

        Span<B> unit = stackalloc B[4];
        for (var row = 0; row < 3; row++)
        {
            unit[row] = point[row] / scale;
        }

        unit[3] = B.Exact(1);
        Span<double> errors = stackalloc double[3];
        if (!_jointNode.TryContractDestinationPoint(unit, _output, errors, token))
        {
            return;
        }

        Span<B> image = stackalloc B[4];
        ExactTransform(point, _jointReference, image);
        Span<B> candidate = stackalloc B[3];
        var magnitude = B.Exact(scale.Magnitude());
        var radii = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var radius = (B.Exact(errors[axis]) * magnitude).High;
            if (!double.IsFinite(radius))
            {
                return;
            }

            var contracted = image[axis] + B.FromBounds(-radius, radius);
            var low = Math.Max(result[axis].Low, contracted.Low);
            var high = Math.Min(result[axis].High, contracted.High);
            if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            {
                return;
            }

            candidate[axis] = B.FromBounds(low, high);
            if (axis == selected)
            {
                radii = radius;
            }
        }

        token.ThrowIfCancellationRequested();
        candidate.CopyTo(result);
        context = context with
        {
            JointContraction = true, JointContractionRadius = radii, JointStageAfter = result[selected]
        };
    }

    /// <summary>Uses all four intermediate coordinates; an inverse's fourth coordinate is never reset to one.</summary>
    private static void ExactTransform(ReadOnlySpan<B> point, BlendMatrixEnvelope matrix, Span<B> result)
    {
        for (var column = 0; column < 4; column++)
        {
            var value = B.Exact(0);
            for (var row = 0; row < 4; row++)
            {
                value += point[row] * matrix.Components[row * 4 + column];
            }

            result[column] = value;
        }
    }

    /// <summary>Contracts a local operation residual after the preceding exact-real point products.</summary>
    private static void Residual(ReadOnlySpan<B> point, double[] errors, Span<B> result)
    {
        for (var column = 0; column < 4; column++)
        {
            var radius = B.Exact(0);
            for (var row = 0; row < 4; row++)
            {
                radius += B.Exact(point[row].Magnitude()) * B.Exact(errors[row * 4 + column]);
            }

            result[column] = B.FromBounds(-radius.High, radius.High);
        }
    }

    /// <summary>
    ///     Replays the original pair reduction with error-free runtime operand references, isolating only this product's
    ///     loss.
    /// </summary>
    private static BlendMatrixEnvelope Product(BlendMatrixEnvelope left, BlendMatrixEnvelope right,
        out double[] errors, CancellationToken token)
    {
        errors = new double[16];
        var lanes = new B[16];
        for (var row = 0; row < 4; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var column = 0; column < 4; column++)
            {
                var first = Scalar.Add(Term(left, right, row, column, 0), Term(left, right, row, column, 1)).Store();
                var second = Scalar.Add(Term(left, right, row, column, 2), Term(left, right, row, column, 3)).Store();
                var value = Scalar.Add(first, second).Store();
                lanes[row * 4 + column] = value.Runtime;
                errors[row * 4 + column] = value.Error;
            }
        }

        return new BlendMatrixEnvelope(lanes);
    }

    /// <summary>Includes both stored operand flushes and the original mandatory product store.</summary>
    private static Scalar Term(BlendMatrixEnvelope left, BlendMatrixEnvelope right, int row, int column, int index)
    {
        return Scalar.Multiply(Scalar.Input(left.Components[row * 4 + index]),
            Scalar.Input(right.Components[index * 4 + column])).Store();
    }

    /// <summary>Charges the unchanged transform_point schedule after the factored exact-real channel application.</summary>
    private static double TransformError(ReadOnlySpan<B> point, BlendMatrixEnvelope channel, int axis)
    {
        var sum = Scalar.Exact(B.Exact(0));
        for (var component = 0; component < 3; component++)
        {
            sum = Scalar.Add(sum, Scalar.Multiply(Scalar.Input(point[component]),
                Scalar.Input(channel.Components[component * 4 + axis])).Optional()).Optional();
        }

        return Scalar.Add(sum, Scalar.Input(channel.Components[12 + axis])).Store().Error;
    }

    /// <summary>
    ///     Separates exact operand expressions, executed images and absolute local loss without subtracting independent
    ///     boxes.
    /// </summary>
    internal readonly record struct Scalar(B Reference, B Runtime, double Error)
    {
        /// <summary>Starts an error-free reference expression.</summary>
        internal static Scalar Exact(B value)
        {
            return new Scalar(value, value, 0);
        }

        /// <summary>Retains the actual stored operand while allowing its subnormal flush.</summary>
        internal static Scalar Input(B value)
        {
            return new Scalar(value, A.Input(value), FlushError(value));
        }

        /// <summary>Adds exact expressions and their independent inherited allowances.</summary>
        internal static Scalar Add(Scalar left, Scalar right)
        {
            return new Scalar(A.Sum(left.Reference, right.Reference),
                A.Sum(left.Runtime, right.Runtime), (B.Exact(left.Error) + B.Exact(right.Error)).High);
        }

        /// <summary>Retains the actual subtraction schedule while summing both inherited absolute losses.</summary>
        internal static Scalar Subtract(Scalar left, Scalar right)
        {
            return new Scalar(A.Difference(left.Reference, right.Reference),
                A.Difference(left.Runtime, right.Runtime), (B.Exact(left.Error) + B.Exact(right.Error)).High);
        }

        /// <summary>Includes both first-order inherited terms and their product.</summary>
        internal static Scalar Multiply(Scalar left, Scalar right)
        {
            return new Scalar(A.Multiply(left.Reference, right.Reference),
                A.Multiply(left.Runtime, right.Runtime), (B.Exact(left.Reference.Magnitude()) * B.Exact(right.Error) +
                                                          B.Exact(right.Reference.Magnitude()) * B.Exact(left.Error) +
                                                          B.Exact(left.Error) * B.Exact(right.Error)).High);
        }

        /// <summary>Charges nearest-even rounding and an optional flush after the actual finite store.</summary>
        [SuppressMessage("Sonar", "S1244", Justification =
            "An exact singleton domain permits its actual rounding error; nearby endpoints must use the general bound.")]
        internal Scalar Store()
        {
            var runtime = A.Store(Runtime);
            var rounded = B.FromBounds((float)Runtime.Low, (float)Runtime.High);
            var loss = Runtime.Low.Equals(Runtime.High)
                ? (B.Exact((float)Runtime.Low) - Runtime).Magnitude()
                : Float32RoundingBound.MaximumRoundoff(Runtime.Low, Runtime.High);
            // A real value just below the smallest normal can flush although it rounds to that normal.
            var error = (B.Exact(Error) + B.Exact(loss) + B.Exact(FlushError(A.Union(Runtime, rounded)))).High;
            if (!double.IsFinite(error))
            {
                throw new NotSupportedException("A factored Blender product has no finite local residual.");
            }

            return new Scalar(Reference, runtime, error);
        }

        /// <summary>Covers both the stored result and the intermediate removed by contraction.</summary>
        internal Scalar Optional()
        {
            var stored = Store();
            return new Scalar(Reference, A.Union(Runtime, stored.Runtime), stored.Error);
        }

        /// <summary>Bounds subnormal removal separately from the nearest-even rounding certificate.</summary>
        private static double FlushError(B value)
        {
            var minimum = BlendGrannySrtDestinationArithmetic.MinimumNormal;
            return value.Low < minimum && value.High > -minimum ? Math.Min(minimum, value.Magnitude()) : 0;
        }
    }
}
