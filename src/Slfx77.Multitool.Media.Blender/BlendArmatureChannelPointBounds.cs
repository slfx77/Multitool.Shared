// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Contracts an actual channel's factors against a point before taking independent matrix-lane magnitudes.</summary>
/// <remarks>This optional destination-only proof keeps every matrix product and transform rounding loss. It does
/// not replace an inverse with its ideal value, assume an affine inverse border, or compare against source skinning.
/// Four sixteen-lane local residual arrays, borrowed factors and four diagnostic widths use at most 2080 retained bytes per joint;
/// preparation and a query use at most 16 KiB fixed scratch. The binding reserves and charges these costs first.</remarks>
internal sealed class BlendArmatureChannelPointBounds
{
    internal const long RetainedBytes = 2080;
    internal const long WorkingBytes = 16_384;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private readonly BlendMatrixEnvelope _inverseRest;
    private readonly BlendMatrixEnvelope _helper;
    private readonly BlendMatrixEnvelope _jointWorld;
    private readonly BlendMatrixEnvelope _armatureInverse;
    private readonly double[][] _residuals;
    private readonly BlendMatrixInverseWitness? _inverseWitness;
    private readonly double _inverseRestWidth;
    private readonly double _helperWidth;
    private readonly double _jointWorldWidth;
    private readonly double _armatureInverseWidth;

    /// <summary>Borrows the exact graph factors and owns four complete local residual arrays.</summary>
    private BlendArmatureChannelPointBounds(BlendMatrixEnvelope inverseRest, BlendMatrixEnvelope helper,
        BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse, BlendMatrixEnvelope channel,
        double[][] residuals, BlendMatrixInverseWitness? inverseWitness)
    {
        _inverseRest = inverseRest;
        _helper = helper;
        _jointWorld = jointWorld;
        _armatureInverse = armatureInverse;
        Channel = channel;
        _residuals = residuals;
        _inverseWitness = inverseWitness;
        _inverseRestWidth = BlendArmaturePointDiagnostic.MatrixWidth(inverseRest);
        _helperWidth = BlendArmaturePointDiagnostic.MatrixWidth(helper);
        _jointWorldWidth = BlendArmaturePointDiagnostic.MatrixWidth(jointWorld);
        _armatureInverseWidth = BlendArmaturePointDiagnostic.MatrixWidth(armatureInverse);
    }

    /// <summary>The exact original completed runtime channel whose point result may be refined.</summary>
    internal BlendMatrixEnvelope Channel { get; }

    /// <summary>Fixed work charged before either the original or additional inverse contraction begins.</summary>
    internal int QueryWorkItems => _inverseWitness is null ? 1 : 2;

    /// <summary>Prepares only local product residuals; unsupported optional evidence preserves the original channel.</summary>
    internal static BlendArmatureChannelPointBounds? TryCreate(BlendMatrixEnvelope inverseRest,
        BlendMatrixEnvelope helper, BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse,
        BlendMatrixEnvelope channel, CancellationToken token) =>
        TryCreate(inverseRest, helper, jointWorld, armatureInverse, channel, null, token);

    /// <summary>Associates optional inverse evidence only with its exact original factor and completed channel graph.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Exact interval endpoints establish correspondence with the original channel graph; a tolerance cannot establish that identity.")]
    internal static BlendArmatureChannelPointBounds? TryCreate(BlendMatrixEnvelope inverseRest,
        BlendMatrixEnvelope helper, BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse,
        BlendMatrixEnvelope channel, BlendMatrixInverseWitness? inverseWitness, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (inverseWitness is not null && !ReferenceEquals(inverseWitness.Inverse, inverseRest))
            throw new ArgumentException("An inverse witness belongs to its exact original inverse envelope.", nameof(inverseWitness));
        try
        {
            var residuals = new double[4][];
            var target = Product(helper, jointWorld, out residuals[0], token);
            var world = Product(Identity, target, out residuals[1], token);
            var pose = Product(world, armatureInverse, out residuals[2], token);
            var actual = Product(inverseRest, pose, out residuals[3], token);
            // A witness must describe the same executed graph as the already completed original channel.
            for (var lane = 0; lane < 16; lane++)
                if (!actual.Components[lane].Low.Equals(channel.Components[lane].Low) ||
                    !actual.Components[lane].High.Equals(channel.Components[lane].High)) return null;
            token.ThrowIfCancellationRequested();
            return new BlendArmatureChannelPointBounds(inverseRest, helper, jointWorld, armatureInverse,
                channel, residuals, inverseWitness);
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
        => Refine(point, destination, out _, token);

    /// <summary>Copies existing terms for one local axis; the original arithmetic and intersection remain unchanged.</summary>
    internal void Refine(ReadOnlySpan<B> point, Span<B> destination,
        out BlendArmaturePointDiagnostic diagnostic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 3 || destination.Length < 3) throw new ArgumentException("A channel point requires three coordinates.");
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
            ExactTransform(reference, _jointWorld, next);
            ExactTransform(next, _armatureInverse, reference);
            context = context with { ReferenceBefore = reference[selected] };
            _inverseWitness?.RefineReference(original, _helper, _jointWorld, _armatureInverse, reference, token);
            context = context with { ReferenceAfter = reference[selected] };

            Span<B> beforeArmature = stackalloc B[4];
            Residual(restPoint, _residuals[0], beforeArmature);
            Span<B> term = stackalloc B[4];
            Residual(restPoint, _residuals[1], term);
            for (var axis = 0; axis < 4; axis++) beforeArmature[axis] += term[axis];
            ExactTransform(beforeArmature, _armatureInverse, next);
            Residual(restPoint, _residuals[2], term);
            context = context with { TargetWorldResidual = next[selected].Magnitude(), PoseResidual = term[selected].Magnitude() };
            for (var axis = 0; axis < 4; axis++) reference[axis] += next[axis] + term[axis];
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
                if (axis == selected) context = context with { TransformResidual = error, Candidate = value };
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
        catch (NotSupportedException) { token.ThrowIfCancellationRequested(); }
        catch (ArithmeticException) { token.ThrowIfCancellationRequested(); }
        diagnostic = context;
    }

    /// <summary>Uses all four intermediate coordinates; an inverse's fourth coordinate is never reset to one.</summary>
    private static void ExactTransform(ReadOnlySpan<B> point, BlendMatrixEnvelope matrix, Span<B> result)
    {
        for (var column = 0; column < 4; column++)
        {
            var value = B.Exact(0);
            for (var row = 0; row < 4; row++) value += point[row] * matrix.Components[row * 4 + column];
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
                radius += B.Exact(point[row].Magnitude()) * B.Exact(errors[row * 4 + column]);
            result[column] = B.FromBounds(-radius.High, radius.High);
        }
    }

    /// <summary>Replays the original pair reduction with error-free runtime operand references, isolating only this product's loss.</summary>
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
    private static Scalar Term(BlendMatrixEnvelope left, BlendMatrixEnvelope right, int row, int column, int index) =>
        Scalar.Multiply(Scalar.Input(left.Components[row * 4 + index]),
            Scalar.Input(right.Components[index * 4 + column])).Store();

    /// <summary>Charges the unchanged transform_point schedule after the factored exact-real channel application.</summary>
    private static double TransformError(ReadOnlySpan<B> point, BlendMatrixEnvelope channel, int axis)
    {
        var sum = Scalar.Exact(B.Exact(0));
        for (var component = 0; component < 3; component++)
            sum = Scalar.Add(sum, Scalar.Multiply(Scalar.Input(point[component]),
                Scalar.Input(channel.Components[component * 4 + axis])).Optional()).Optional();
        return Scalar.Add(sum, Scalar.Input(channel.Components[12 + axis])).Store().Error;
    }

    /// <summary>Separates exact operand expressions, executed images and absolute local loss without subtracting independent boxes.</summary>
    internal readonly record struct Scalar(B Reference, B Runtime, double Error)
    {
        /// <summary>Starts an error-free reference expression.</summary>
        internal static Scalar Exact(B value) => new(value, value, 0);
        /// <summary>Retains the actual stored operand while allowing its subnormal flush.</summary>
        internal static Scalar Input(B value) => new(value, A.Input(value), FlushError(value));
        /// <summary>Adds exact expressions and their independent inherited allowances.</summary>
        internal static Scalar Add(Scalar left, Scalar right) => new(left.Reference + right.Reference,
            left.Runtime + right.Runtime, (B.Exact(left.Error) + B.Exact(right.Error)).High);
        /// <summary>Retains the actual subtraction schedule while summing both inherited absolute losses.</summary>
        internal static Scalar Subtract(Scalar left, Scalar right) => new(left.Reference - right.Reference,
            left.Runtime - right.Runtime, (B.Exact(left.Error) + B.Exact(right.Error)).High);
        /// <summary>Includes both first-order inherited terms and their product.</summary>
        internal static Scalar Multiply(Scalar left, Scalar right) => new(left.Reference * right.Reference,
            left.Runtime * right.Runtime, (B.Exact(left.Reference.Magnitude()) * B.Exact(right.Error) +
                B.Exact(right.Reference.Magnitude()) * B.Exact(left.Error) + B.Exact(left.Error) * B.Exact(right.Error)).High);

        /// <summary>Charges nearest-even rounding and an optional flush after the actual finite store.</summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
            "An exact singleton domain permits its actual rounding error; nearby endpoints must use the general bound.")]
        internal Scalar Store()
        {
            var runtime = A.Store(Runtime);
            var rounded = B.FromBounds((float)Runtime.Low, (float)Runtime.High);
            var loss = Runtime.Low.Equals(Runtime.High)
                ? (B.Exact((float)Runtime.Low) - Runtime).Magnitude()
                : Float32RoundingBound.MaximumRoundoff(Runtime.Low, Runtime.High);
            var error = (B.Exact(Error) + B.Exact(loss) + B.Exact(FlushError(rounded))).High;
            if (!double.IsFinite(error)) throw new NotSupportedException("A factored Blender product has no finite local residual.");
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
