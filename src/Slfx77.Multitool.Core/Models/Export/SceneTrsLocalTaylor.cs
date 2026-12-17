// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Differentiates the pinned written TRS reference while retaining its independent executed-local errors.</summary>
/// <remarks>
///     All work is bounded to three previously admitted channels and sixteen matrix lanes. Trigonometric
///     references use the actual stored dot/Acos/reciprocal-Sin constants; they are not ideal unit-endpoint SLERP.
/// </remarks>
internal static class SceneTrsLocalTaylor
{
    /// <summary>Selects one immutable runtime branch shared by the complete interval and both endpoint proofs.</summary>
    /// <param name="track">Previously validated written keyed channel.</param>
    /// <param name="first">First output second.</param>
    /// <param name="last">Final output second.</param>
    /// <param name="upper">Receives the first later key index.</param>
    /// <returns>False for unsupported metadata or an interval reaching a different key owner.</returns>
    internal static bool TrySelect(SceneTransformTrack track, float first, float last, out int upper)
    {
        upper = 0;
        if (track.State != SceneAnimationChannelState.Keyed ||
            track.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step) ||
            track.Clock is not null || track.Spline is not null || track.GrannyCurve is not null ||
            track.TbcParameters is not null || track.TbcEndpoints is not null ||
            track.GamebryoSquadPolicy is not null ||
            track.Times.Count is 0 or > 65_536)
        {
            return false;
        }

        var width = track.Property == SceneTransformProperty.Rotation ? 4 : 3;
        if (track.Values.Count != (long)width * track.Times.Count)
        {
            return false;
        }

        upper = SceneTrsSourceChannels.Upper(track.Times, first);
        if (upper < track.Times.Count && last >= track.Times[upper])
        {
            return false;
        }

        if (upper > 0 && upper < track.Times.Count &&
            (!float.IsFinite(track.Times[upper - 1]) || !float.IsFinite(track.Times[upper]) ||
             !(track.Times[upper] > track.Times[upper - 1])))
        {
            return false;
        }

        return true;
    }

    /// <summary>Produces one phase's row-vector local matrix with derivatives per output second.</summary>
    /// <param name="rest">Unchanged authored ordinary rest.</param>
    /// <param name="tracks">Selected translation, rotation and scale channels.</param>
    /// <param name="branches">Fixed upper-key owners chosen for the whole interval.</param>
    /// <param name="first">Phase start.</param>
    /// <param name="last">Phase end.</param>
    /// <param name="token">Cancels complete publication.</param>
    /// <returns>Sixteen finite matrix lanes with independent destination runtime errors.</returns>
    internal static Node[] Enclose(SceneTrs rest, SceneTransformTrack?[] tracks, int[] branches,
        float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Span<Node> translation = stackalloc Node[3];
        Span<Node> scale = stackalloc Node[3];
        Span<Node> rotation = stackalloc Node[4];
        Vector(tracks[0], branches[0], rest.Translation, first, last, translation);
        Vector(tracks[2], branches[2], rest.Scale, first, last, scale);
        var (rotationError, referenceNorm, componentErrors) = Rotation(tracks[1], branches[1], rest.Rotation,
            first, last, rotation);
        var quaternion = new B[4];
        for (var lane = 0; lane < 4; lane++)
        {
            quaternion[lane] = rotation[lane].Value;
        }

        var errors = SceneTrsMatrixArithmetic.RotationErrors(quaternion, rotationError, referenceNorm);
        var result = Matrix(rotation);
        for (var row = 0; row < 3; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var column = 0; column < 3; column++)
            {
                var index = row * 4 + column;
                var error = SceneTrsMatrixArithmetic.ScaleError(result[index].Value, scale[row].Value,
                    errors[index], scale[row].Error);
                var product = result[index].Multiply(WithoutError(scale[row]));
                result[index] = new Node(product.Value, product.First, product.Second, error);
            }

            result[12 + row] = translation[row];
        }

        foreach (var lane in result)
        {
            lane.RequireFinite();
            if (Math.Max(Math.Abs(lane.LowInclusive), Math.Abs(lane.HighInclusive)) > float.MaxValue)
            {
                throw new NotSupportedException("Written local motion may leave the admitted finite Float32 domain.");
            }
        }

        if (componentErrors.Length == 4)
        {
            RefineRotation(quaternion, componentErrors, referenceNorm, scale, result, token);
        }

        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Refines component losses only after the complete original scaled matrix has passed finite admission.</summary>
    /// <param name="quaternion">The same normalized smooth rotation reference.</param>
    /// <param name="components">Qualified deviations of its four independently executed stored components.</param>
    /// <param name="norm">Original reference norm bound.</param>
    /// <param name="scale">Unchanged scale references and runtime errors.</param>
    /// <param name="result">The complete original local graph; only its errors may contract.</param>
    /// <param name="token">Cancels before atomic publication.</param>
    /// <remarks>
    ///     Optional arithmetic failure preserves every original lane. Work and scratch are constant for nine linear
    ///     lanes.
    /// </remarks>
    private static void RefineRotation(B[] quaternion, double[] components, double norm,
        ReadOnlySpan<Node> scale, Node[] result, CancellationToken token)
    {
        try
        {
            var errors = SceneTrsMatrixArithmetic.RotationComponentErrors(quaternion, components, norm);
            var reference = SceneTrsMatrixArithmetic.Matrix(quaternion);
            Span<double> refined = stackalloc double[16];
            for (var row = 0; row < 3; row++)
            {
                token.ThrowIfCancellationRequested();
                for (var column = 0; column < 3; column++)
                {
                    var lane = row * 4 + column;
                    refined[lane] = Math.Min(result[lane].Error, SceneTrsMatrixArithmetic.ScaleError(
                        reference[lane], scale[row].Value, errors[lane], scale[row].Error));
                }
            }

            token.ThrowIfCancellationRequested();
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                var original = result[lane];
                result[lane] = new Node(original.Value, original.First, original.Second, refined[lane]);
            }
        }
        catch (NotSupportedException)
        {
            // The original finite proof remains valid when optional component evidence is unavailable.
        }
    }

    /// <summary>Retains the exact affine vector reference and both qualified Float32 Lerp execution orders.</summary>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only identical stored controls have an exactly constant ideal reference; runtime interpolation error remains separate.")]
    private static void Vector(SceneTransformTrack? track, int upper, Vector3 rest,
        float first, float last, Span<Node> result)
    {
        if (track is null)
        {
            for (var lane = 0; lane < 3; lane++)
            {
                result[lane] = Node.Constant(rest[lane]);
            }

            return;
        }

        var lower = Math.Max(0, upper - 1);
        var linear = track.Interpolation == SceneInterpolation.Linear && upper > 0 && upper < track.Times.Count;
        if (!linear)
        {
            for (var lane = 0; lane < 3; lane++)
            {
                result[lane] = Node.Constant(track.Values[lower * 3 + lane]);
            }

            return;
        }

        var amount = Amount(track.Times[lower], track.Times[upper], first, last);
        var fractionError = A.FractionError(track.Times[lower], track.Times[upper]);
        for (var lane = 0; lane < 3; lane++)
        {
            var a = track.Values[lower * 3 + lane];
            var b = track.Values[upper * 3 + lane];
            // The smooth affine reference is exactly constant for equal controls. Execution may still round;
            // retain its separate complete bound unless the sampler proves an exact zero or signed unit.
            var reference = a.Equals(b)
                ? Node.Constant(a)
                : Node.Constant(a).Add(amount.Multiply(Node.Constant(b).Subtract(Node.Constant(a))));
            result[lane] = new Node(reference.Value, reference.First, reference.Second,
                SceneTrsVectorBounds.DestinationError(a, b, fractionError));
        }
    }

    /// <summary>Differentiates the same normalized reference used by the existing destination sanitation proof.</summary>
    private static (double Error, double Norm, double[] Components) Rotation(SceneTransformTrack? track, int upper,
        Quaternion rest,
        float first, float last, Span<Node> result)
    {
        var linear = track is not null && track.Interpolation == SceneInterpolation.Linear &&
                     upper > 0 && upper < track.Times.Count;
        if (!linear)
        {
            // A held LINEAR sampler may still execute Slerp at zero. Retain that exact stored execution,
            // including its finite trigonometric rounding, instead of substituting the authored key.
            var held = track is null ? rest : SceneTrsSourceChannels.SampleRotation(track, first, true);
            B[] values = [B.Exact(held.X), B.Exact(held.Y), B.Exact(held.Z), B.Exact(held.W)];
            var norm = SceneQuaternionGeometry.Norm(values);
            var lengthError = A.Multiply(16 * A.UnitRoundoff, norm.High);
            if (!(norm.Low - lengthError > 1 - (double).00769f && norm.High + lengthError < 1 + (double).00769f))
            {
                throw new NotSupportedException(
                    "Held destination sanitation is not proved to retain the stored quaternion.");
            }

            for (var lane = 0; lane < 4; lane++)
            {
                result[lane] = Node.Constant(values[lane].Low);
            }

            return (0, norm.High, []);
        }

        var lower = upper - 1;
        var a = SceneTrsSourceChannels.ReadRotationKey(track!.Values, lower);
        var b = SceneTrsSourceChannels.ReadRotationKey(track.Values, upper);
        var amount = Amount(track.Times[lower], track.Times[upper], first, last);
        var admitted = SceneTrsRotationBounds.Linear(a, b, amount.Value,
            A.FractionError(track.Times[lower], track.Times[upper]));
        var cosine = Quaternion.Dot(a, b);
        if (cosine < 0)
        {
            b = -b;
            cosine = -cosine;
        }

        Span<Node> raw = stackalloc Node[4];
        if (cosine > 1f - 1e-6f)
        {
            for (var lane = 0; lane < 4; lane++)
            {
                raw[lane] = Node.Constant(a[lane])
                    .Add(amount.Multiply(Node.Constant(b[lane]).Subtract(Node.Constant(a[lane]))));
            }
        }
        else
        {
            var omega = MathF.Acos(cosine);
            var inverseSine = 1 / MathF.Sin(omega);
            var left = Sin(Node.Constant(1).Subtract(amount).Multiply(Node.Constant(omega)), omega)
                .Multiply(Node.Constant(inverseSine));
            var right = Sin(amount.Multiply(Node.Constant(omega)), omega).Multiply(Node.Constant(inverseSine));
            for (var lane = 0; lane < 4; lane++)
            {
                raw[lane] = left.Multiply(Node.Constant(a[lane])).Add(right.Multiply(Node.Constant(b[lane])));
            }
        }

        var normSquared = Node.Constant(0);
        for (var lane = 0; lane < 4; lane++)
        {
            normSquared = normSquared.Add(raw[lane].Multiply(raw[lane]));
        }

        // The original Gram identity bounds this same exact numerator's norm without independent moving-box loss.
        normSquared = new Node(Intersect(normSquared.Value, admitted.Norm.Square()),
            normSquared.First, normSquared.Second, 0);
        var reciprocal = ReciprocalRoot(normSquared);
        for (var lane = 0; lane < 4; lane++)
        {
            var normalized = raw[lane].Multiply(reciprocal);
            result[lane] = new Node(Intersect(normalized.Value, admitted.Reference[lane]),
                normalized.First, normalized.Second, 0);
        }

        var error = SceneTrsRotationBounds.SanitizedError(admitted.Norm, admitted.RawError);
        SceneTrsQuaternionComponentErrors.TryEnclose(admitted.Reference, admitted.Norm, admitted.RawComponents,
            out _, out var components);
        return (error, 1, components);
    }

    /// <summary>Forms one exact stored-key time fraction with derivatives in output seconds.</summary>
    private static Node Amount(float firstKey, float lastKey, float first, float last)
    {
        var duration = B.Exact(lastKey) - B.Exact(firstKey);
        var value = SceneTrsSourceChannels.Fraction(firstKey, lastKey, first, last);
        value = Intersect(value, B.FromBounds(0, 1));
        return new Node(value, B.Exact(1) / duration, B.Exact(0), 0);
    }

    /// <summary>Differentiates mathematical sine without charging runtime errors already held by the admitted sampler proof.</summary>
    private static Node Sin(Node argument, float omega)
    {
        var sine = SceneTrsRotationBounds.SinRange(argument.Value, omega);
        var cosine = Cos(argument.Value);
        return new Node(sine, cosine * argument.First,
            B.Exact(0) - sine * argument.First.Square() + cosine * argument.Second, 0);
    }

    /// <summary>Bounds mathematical cosine with an outward Taylor center and its unit Lipschitz constant.</summary>
    private static B Cos(B argument)
    {
        var center = argument.Center();
        if (!double.IsFinite(center) || Math.Abs(center) >= 2)
        {
            throw new NotSupportedException("Written rotation curvature leaves its bounded trigonometric domain.");
        }

        var squared = B.Exact(center).Square();
        var term = B.Exact(1);
        var sum = term;
        for (var index = 1; index < 24; index++)
        {
            var degree = 2 * index;
            term = B.Exact(0) - term * squared / B.Exact((double)degree * (degree - 1));
            sum += term;
        }

        var omitted = (term * squared / B.Exact(48d * 47)).Magnitude();
        var radius = A.Add(omitted, (argument - B.Exact(center)).Magnitude());
        return sum + B.Around(0, radius);
    }

    /// <summary>Differentiates exact reciprocal square root without inventing a destination normalization operation.</summary>
    private static Node ReciprocalRoot(Node value)
    {
        if (!(value.Value.Low > 0))
        {
            throw new NotSupportedException("Written rotation has no positive reference norm.");
        }

        var factor = B.Exact(1) / value.Value.Sqrt();
        var cube = factor * factor * factor;
        var fifth = cube * factor * factor;
        return new Node(factor, B.Exact(-.5) * cube * value.First,
            B.Exact(.75) * fifth * value.First.Square() - B.Exact(.5) * cube * value.Second, 0);
    }

    /// <summary>Builds the exact row-vector quaternion polynomial while preserving all first and second derivatives.</summary>
    private static Node[] Matrix(ReadOnlySpan<Node> q)
    {
        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        var one = Node.Constant(1);
        var two = Node.Constant(2);
        var result = new Node[16];
        result[0] = one.Subtract(two.Multiply(y.Multiply(y).Add(z.Multiply(z))));
        result[1] = two.Multiply(x.Multiply(y).Add(z.Multiply(w)));
        result[2] = two.Multiply(x.Multiply(z).Subtract(y.Multiply(w)));
        result[4] = two.Multiply(x.Multiply(y).Subtract(z.Multiply(w)));
        result[5] = one.Subtract(two.Multiply(x.Multiply(x).Add(z.Multiply(z))));
        result[6] = two.Multiply(y.Multiply(z).Add(x.Multiply(w)));
        result[8] = two.Multiply(x.Multiply(z).Add(y.Multiply(w)));
        result[9] = two.Multiply(y.Multiply(z).Subtract(x.Multiply(w)));
        result[10] = one.Subtract(two.Multiply(x.Multiply(x).Add(y.Multiply(y))));
        result[15] = one;
        return result;
    }

    /// <summary>
    ///     Discards no runtime loss: it separates an ideal factor before the complete existing scale-error proof is
    ///     attached.
    /// </summary>
    private static Node WithoutError(Node value)
    {
        return new Node(value.Value, value.First, value.Second, 0);
    }

    /// <summary>Intersects two independent enclosures of exactly the same reference or refuses inconsistent optional evidence.</summary>
    private static B Intersect(B left, B right)
    {
        var low = Math.Max(left.Low, right.Low);
        var high = Math.Min(left.High, right.High);
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
        {
            throw new NotSupportedException("Written local reference images do not have a finite common enclosure.");
        }

        return B.FromBounds(low, high);
    }
}
