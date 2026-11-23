// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;
using static Slfx77.Multitool.Core.Models.Export.SceneDirectionBounds;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

#pragma warning disable S1244 // Exact arithmetic-profile literals and zero bounds select operation schedules, not approximate values.

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Propagates common-reference polynomial errors through cofactor normals and raw forward tangent bases.</summary>
internal static class SceneDirectionTransportArithmetic
{
    // Mesh vertices share one immutable transform. Its derived data lives only as long as that envelope.
    private static readonly ConditionalWeakTable<SceneAffineMatrixEnvelope, IdealNormalTransform> IdealNormalTransforms = new();

    /// <summary>Bounds one execution's directions without subtracting independently selected matrix envelopes.</summary>
    /// <param name="reference">Common exact-real affine reference.</param>
    /// <param name="errors">Already charged map errors.</param>
    /// <param name="normal">Actual authored or written normal.</param>
    /// <param name="tangent">Optional actual tangent and sign.</param>
    /// <param name="binary32">Selects the declared target profile instead of the source double profile.</param>
    /// <param name="minimumCondition">Exclusive reciprocal infinity-condition threshold.</param>
    /// <returns>Angular radii, runtime condition floor and invariant determinant sign.</returns>
    internal static (double Normal, double? Tangent, double? Bitangent, double Condition, int Sign) Evaluate(
        SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors, Vector3 normal, Vector4? tangent,
        bool binary32, double minimumCondition)
    {
        return Evaluate(reference, errors, Vector(normal), tangent, binary32, minimumCondition);
    }

    /// <summary>Bounds destination execution for every completed stored input in the supplied component box.</summary>
    /// <param name="reference">Exact-real destination map over the complete common window.</param>
    /// <param name="errors">Complete destination map errors relative to that reference.</param>
    /// <param name="normal">Three validated stored-component intervals; no additional input store is charged.</param>
    /// <param name="minimumCondition">Exclusive destination reciprocal infinity-condition threshold.</param>
    /// <returns>Normal arithmetic radius, runtime condition floor and invariant determinant sign under the declared profile.</returns>
    internal static (double Normal, double? Tangent, double? Bitangent, double Condition, int Sign)
        EvaluateStoredNormal(
            SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors, ReadOnlySpan<Bound> normal,
            double minimumCondition)
    {
        return Evaluate(reference, errors, Vector(normal), null, true, minimumCondition);
    }

    /// <summary>Shares the qualified cofactor and normalization schedule for exact and interval normal inputs.</summary>
    /// <param name="reference">Common exact-real affine reference.</param>
    /// <param name="errors">Already charged map errors.</param>
    /// <param name="input">Three actual normal component expressions, without an invented input store.</param>
    /// <param name="tangent">Optional actual tangent and sign.</param>
    /// <param name="binary32">Whether to use the declared target profile instead of the source double profile.</param>
    /// <param name="minimumCondition">Exclusive reciprocal infinity-condition threshold.</param>
    /// <returns>Angular radii, runtime condition floor and invariant determinant sign.</returns>
    private static (double Normal, double? Tangent, double? Bitangent, double Condition, int Sign) Evaluate(
        SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors, Scalar[] input, Vector4? tangent,
        bool binary32, double minimumCondition)
    {
        var unit = binary32 ? FloatUnit : DoubleUnit;
        var underflow = binary32 ? float.Epsilon : double.Epsilon;
        if (binary32 && Product(8, Sum(input[0].Value.Magnitude(),
                Sum(input[1].Value.Magnitude(), input[2].Value.Magnitude()))) > float.MaxValue)
        {
            throw new NotSupportedException(
                "Direction transport may overflow the actual scaled binary32 normal kernel.");
        }

        var prepared = SceneDirectionNormalMap.Prepare(reference, errors, binary32);
        if (!(prepared.Condition > minimumCondition))
        {
            throw new NotSupportedException(
                "Direction transport cannot prove the requested reciprocal condition; narrow the parameter window or retain the diagnostic.");
        }

        var transported = Forward(prepared.Cofactor, input, unit, underflow);
        var normalFloor = ProductFloor(NormFloor(input), prepared.MinimumStretch);
        var normalError = Direction(transported, normalFloor, binary32, true);
        double? tangentError = null, bitangentError = null;
        if (tangent is { } basis)
        {
            var tangentInput = Vector(new Vector3(basis.X, basis.Y, basis.Z));
            var bitangentInput = Cross(input, tangentInput, basis.W, unit, underflow);
            var map = prepared.Map;
            var rawCofactor = Cofactors(map, 0, 0);
            var rawDeterminant = Dot([map[0], map[1], map[2]], [rawCofactor[0], rawCofactor[1], rawCofactor[2]], 0, 0);
            var singularFloor = DivideFloor(PositiveMagnitude(rawDeterminant.Value), NormUpper(rawCofactor, false));
            tangentError = Direction(Forward(map, tangentInput, unit, underflow),
                ProductFloor(NormFloor(tangentInput), singularFloor), binary32, false);
            bitangentError = Direction(Forward(map, bitangentInput, unit, underflow),
                ProductFloor(NormFloor(bitangentInput), singularFloor), binary32, false);
        }

        return (normalError, tangentError, bitangentError, prepared.Condition, prepared.Sign);
    }

    /// <summary>Bounds the spectral condition of an exact-real linear map without assuming orthogonality.</summary>
    /// <param name="reference">Affine envelope over the complete common parameter window.</param>
    /// <returns>An upper bound usable for either forward or inverse-transpose directional amplification.</returns>
    internal static double Condition(SceneAffineMatrixEnvelope reference)
    {
        var map = Map(reference, new double[16]);
        var cofactor = Cofactors(map, 0, 0);
        var determinant = Dot([map[0], map[1], map[2]], [cofactor[0], cofactor[1], cofactor[2]], 0, 0);
        var floor = PositiveMagnitude(determinant.Value);
        if (!(floor > 0))
        {
            throw Unresolved();
        }

        return Divide(Product(NormUpper(map, false), NormUpper(cofactor, false)), floor);
    }

    /// <summary>
    ///     Compares complete stored source normal ranges with an ideal destination normal without inventing source-map
    ///     execution.
    /// </summary>
    /// <param name="sourceDocumentNormal">Three finite stored-source component ranges before ideal output conversion.</param>
    /// <param name="destinationReference">Complete comparison-space destination reference.</param>
    /// <param name="destinationNormal">Actually written finite nonzero local normal.</param>
    /// <param name="idealOutput">Optional ideal inverse-transpose source output conversion.</param>
    /// <returns>Original source length and a conservative ideal-direction difference in comparison-space degrees.</returns>
    internal static (Bound SourceLength, double Degrees) CompareStoredNormalRange(
        ReadOnlySpan<Bound> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, Vector3 destinationNormal,
        SceneAffineMatrixEnvelope? idealOutput)
    {
        return CompareStoredNormalRange(sourceDocumentNormal, destinationReference, Vector(destinationNormal),
            idealOutput);
    }

    /// <summary>Compares source stores with ideal destination transport of every admitted local normal store.</summary>
    /// <param name="sourceDocumentNormal">Three validated completed source component intervals.</param>
    /// <param name="destinationReference">Complete comparison-space destination reference.</param>
    /// <param name="destinationNormal">Three validated completed destination local component intervals.</param>
    /// <param name="idealOutput">Optional ideal inverse-transpose source output conversion.</param>
    /// <returns>Original source length and conservative ideal direction difference in degrees.</returns>
    internal static (Bound SourceLength, double Degrees) CompareStoredNormalRange(
        ReadOnlySpan<Bound> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, ReadOnlySpan<Bound> destinationNormal,
        SceneAffineMatrixEnvelope? idealOutput)
    {
        return CompareStoredNormalRange(sourceDocumentNormal, destinationReference, Vector(destinationNormal),
            idealOutput);
    }

    /// <summary>Retains one comparison schedule for exact and interval destination inputs without evaluating a source map.</summary>
    /// <param name="sourceDocumentNormal">Three validated completed source component intervals.</param>
    /// <param name="destinationReference">Complete comparison-space destination reference.</param>
    /// <param name="destinationNormal">Completed destination local normal expressions with zero extra input error.</param>
    /// <param name="idealOutput">Optional ideal source output conversion after storage.</param>
    /// <returns>Original source length and the ideal comparison-space angular enclosure.</returns>
    private static (Bound SourceLength, double Degrees) CompareStoredNormalRange(
        ReadOnlySpan<Bound> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, Scalar[] destinationNormal,
        SceneAffineMatrixEnvelope? idealOutput)
    {
        var source = Vector(sourceDocumentNormal);
        var length = NormInterval(source);
        if (!(length.Low > 0))
        {
            throw Unresolved();
        }

        if (idealOutput is not null)
        {
            TransformIdealNormal(idealOutput, source);
        }

        TransformIdealNormal(destinationReference, destinationNormal);
        return (length, StoredInputChange(source, destinationNormal));
    }

    /// <summary>Compares independent completed stores without charging or inventing either side's execution arithmetic.</summary>
    /// <param name="sourceDocumentNormal">Three admitted original source component intervals.</param>
    /// <param name="destinationObjectNormal">Three admitted original destination component intervals.</param>
    /// <param name="sourceToComparison">Optional ideal source inverse-transpose coordinate conversion.</param>
    /// <param name="destinationToComparison">Optional ideal destination inverse-transpose coordinate conversion.</param>
    /// <returns>Original lengths, explicit zero agreement and the complete ideal comparison-space angular bound.</returns>
    internal static (Bound SourceLength, Bound DestinationLength, bool BothZero, double Degrees)
        CompareStoredNormalPair(
            ReadOnlySpan<Bound> sourceDocumentNormal, ReadOnlySpan<Bound> destinationObjectNormal,
            SceneAffineMatrixEnvelope? sourceToComparison, SceneAffineMatrixEnvelope? destinationToComparison)
    {
        var source = Vector(sourceDocumentNormal);
        var destination = Vector(destinationObjectNormal);
        var bothZero = IsZero(sourceDocumentNormal) && IsZero(destinationObjectNormal);
        var sourceLength = bothZero ? Bound.Exact(0) : NormInterval(source);
        var destinationLength = bothZero ? Bound.Exact(0) : NormInterval(destination);
        if (!bothZero && (!(sourceLength.Low > 0) || !(destinationLength.Low > 0)))
        {
            throw Unresolved();
        }

        if (sourceToComparison is not null)
        {
            TransformIdealNormal(sourceToComparison, source);
        }

        if (destinationToComparison is not null)
        {
            TransformIdealNormal(destinationToComparison, destination);
        }

        return (sourceLength, destinationLength, bothZero, bothZero ? 0 : StoredInputChange(source, destination));
    }

    /// <summary>Recognizes an identically zero box; signed zeros agree here while the original endpoints remain retained.</summary>
    /// <param name="normal">Three validated component intervals, retaining either sign of exact zero.</param>
    /// <returns>Whether every endpoint is exactly zero.</returns>
    private static bool IsZero(ReadOnlySpan<Bound> normal)
    {
        foreach (var component in normal)
        {
            if (!component.Low.Equals(0d) || !component.High.Equals(0d))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Retains an exact ideal inverse-transpose direction, including reflection sign, without normalization or
    ///     runtime rounding.
    /// </summary>
    /// <param name="reference">Finite affine reference with a provable invariant nonzero determinant.</param>
    /// <param name="normal">Three privately owned stored components, replaced by their comparison-space intervals.</param>
    private static void TransformIdealNormal(SceneAffineMatrixEnvelope reference, Scalar[] normal)
    {
        var transform = IdealNormalTransforms.GetValue(reference, PrepareIdealNormal);
        if (transform.SignedAxes is { } axes)
        {
            // The inverse transpose of a signed permutation is the same permutation.
            // Copy all three inputs before replacing a component in place.
            ReadOnlySpan<Scalar> source = [normal[0], normal[1], normal[2]];
            for (var lane = 0; lane < axes.Length; lane++)
            {
                var axis = axes[lane];
                var value = source[Math.Abs(axis) - 1];
                value.RequireFinite();
                normal[lane] = axis > 0 ? value : new Scalar(Negate(value.Value), Negate(value.First),
                    Negate(value.Second), value.Error);
            }

            return;
        }

        var map = transform.Cofactors;
        var x = normal[0].Value;
        var y = normal[1].Value;
        var z = normal[2].Value;
        // Stored directions have already been evaluated. Only their value intervals enter the ideal
        // angle comparison. Keep the row-vector operation order and outward rounding of every product and sum.
        for (var lane = 0; lane < normal.Length; lane++)
        {
            var component = x * map[lane] + y * map[3 + lane] + z * map[6 + lane];
            if (transform.Reflected)
            {
                component *= Bound.Exact(-1);
            }
            normal[lane] = new Scalar(component, Bound.Exact(0), Bound.Exact(0), 0);
            normal[lane].RequireFinite();
        }
    }

    /// <summary>Encloses the signed cofactor map once for all stored normals that share this affine envelope.</summary>
    private static IdealNormalTransform PrepareIdealNormal(SceneAffineMatrixEnvelope reference)
    {
        if (GetSignedAxes(reference) is { } axes)
        {
            return new IdealNormalTransform([], false, axes);
        }

        var map = Map(reference, new double[16]);
        var cofactor = Cofactors(map, 0, 0);
        var determinant = Dot([map[0], map[1], map[2]], [cofactor[0], cofactor[1], cofactor[2]], 0, 0);
        if (!(PositiveMagnitude(determinant.Value) > 0))
        {
            throw Unresolved();
        }

        return new IdealNormalTransform(Array.ConvertAll(cofactor, static lane => lane.Value), determinant.Value.High < 0);
    }

    // Each output column must select exactly one distinct input row with coefficient +1 or -1.
    // Store signed one-based indices so zero can represent a missing row during classification.
    private static int[]? GetSignedAxes(SceneAffineMatrixEnvelope reference)
    {
        Span<int> axes = stackalloc int[3];
        var used = 0;
        for (var column = 0; column < axes.Length; column++)
        {
            var axis = 0;
            for (var row = 0; row < axes.Length; row++)
            {
                var entry = reference.Components[row * 4 + column];
                if (entry.Low != entry.High)
                {
                    return null;
                }
                if (entry.Low == 0)
                {
                    continue;
                }
                if (entry.Low is not (1 or -1) || axis != 0 || (used & (1 << row)) != 0)
                {
                    return null;
                }
                axis = entry.Low > 0 ? row + 1 : -(row + 1);
                used |= 1 << row;
            }

            if (axis == 0)
            {
                return null;
            }
            axes[column] = axis;
        }

        return axes.ToArray();
    }

    private static Bound Negate(Bound value) => Bound.FromBounds(-value.High, -value.Low);

    private sealed record IdealNormalTransform(Bound[] Cofactors, bool Reflected, int[]? SignedAxes = null);

    /// <summary>Bounds changed authored versus written input directions after the reference linear map.</summary>
    /// <param name="reference">Common comparison-space map.</param>
    /// <param name="sourceNormal">Original normal.</param>
    /// <param name="destinationNormal">Actually written normal.</param>
    /// <param name="sourceTangent">Original optional tangent.</param>
    /// <param name="destinationTangent">Actually written optional tangent.</param>
    /// <returns>Normal, tangent and bitangent input-change angular radii after map conditioning.</returns>
    internal static (double Normal, double Tangent, double Bitangent) InputChanges(SceneAffineMatrixEnvelope reference,
        Vector3 sourceNormal, Vector3 destinationNormal, Vector4? sourceTangent, Vector4? destinationTangent)
    {
        var condition = Condition(reference);
        var source = Vector(sourceNormal);
        var destination = Vector(destinationNormal);
        var normal = InputChange(source, destination, condition);
        if (sourceTangent is not { } a || destinationTangent is not { } b)
        {
            return (normal, 0, 0);
        }

        var ta = Vector(new Vector3(a.X, a.Y, a.Z));
        var tb = Vector(new Vector3(b.X, b.Y, b.Z));
        return (normal, InputChange(ta, tb, condition),
            InputChange(Cross(source, ta, a.W, 0, 0), Cross(destination, tb, b.W, 0, 0), condition));
    }

    /// <summary>Charges the complete stored normal box against its original exact authored direction.</summary>
    /// <param name="reference">Common destination comparison-space map, including any ideal output root.</param>
    /// <param name="sourceNormal">Original exact authored normal before source-map execution.</param>
    /// <param name="destinationNormal">Three complete destination stored-component intervals over the same window.</param>
    /// <returns>A conservative angular input-change bound amplified by the reference map's condition.</returns>
    internal static double StoredNormalInputChange(SceneAffineMatrixEnvelope reference, Vector3 sourceNormal,
        ReadOnlySpan<Bound> destinationNormal)
    {
        return InputChange(Vector(sourceNormal), Vector(destinationNormal), Condition(reference));
    }

    /// <summary>Amplifies an already qualified angular radius through an exact ideal output transform.</summary>
    /// <param name="degrees">The source document-space angular radius.</param>
    /// <param name="condition">Spectral-condition upper bound.</param>
    /// <returns>A comparison-space radius; 180 degrees denotes no useful directional agreement, never acceptance.</returns>
    internal static double Amplify(double degrees, double condition)
    {
        if (degrees == 0)
        {
            return 0;
        }

        if (degrees >= 90)
        {
            return 180;
        }

        // The angular radius bounds its sine. Mapping the inscribed error ball gives an arcsine bound;
        // the chord from zero to pi/2 bounds arcsine above without a transcendental-error premise.
        var ratio = Product(condition, Product(degrees,
            (Bound.Exact(Math.BitIncrement(Math.PI)) / Bound.Exact(180)).High));
        return ratio >= 1 ? 180 : Product(90, ratio);
    }

    /// <summary>Builds nine scalar nodes retaining source identity and separate supplied deviations.</summary>
    /// <param name="reference">Common affine reference.</param>
    /// <param name="errors">Sixteen admitted component errors.</param>
    /// <returns>Row-major linear nodes; translation does not affect directions.</returns>
    internal static Scalar[] Map(SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors)
    {
        var result = new Scalar[9];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                result[row * 3 + column] =
                    new Scalar(reference.Components[lane], Bound.Exact(0), Bound.Exact(0), errors[lane]);
            }
        }

        return result;
    }

    /// <summary>Expands the same row-vector cofactor matrix used by the source, without an accidental transpose.</summary>
    /// <param name="map">Nine row-major linear components.</param>
    /// <param name="unit">Operation relative error.</param>
    /// <param name="underflow">Operation absolute underflow allowance.</param>
    /// <returns>Nine row-major cofactors.</returns>
    internal static Scalar[] Cofactors(Scalar[] map, double unit, double underflow)
    {
        var result = new Scalar[9];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var a = (row + 1) % 3;
                var b = (row + 2) % 3;
                var x = (column + 1) % 3;
                var y = (column + 2) % 3;
                result[row * 3 + column] = Operation(
                    Operation(map[a * 3 + x].Multiply(map[b * 3 + y]), unit, underflow)
                        .Subtract(Operation(map[a * 3 + y].Multiply(map[b * 3 + x]), unit, underflow)), unit,
                    underflow);
            }
        }

        return result;
    }

    /// <summary>Transforms a raw row-vector direction before any normalization.</summary>
    /// <param name="map">Nine row-major map or cofactor entries.</param>
    /// <param name="input">Three raw components.</param>
    /// <param name="unit">Operation relative error.</param>
    /// <param name="underflow">Absolute underflow allowance.</param>
    /// <returns>Three reference outputs with separately propagated execution errors.</returns>
    private static Scalar[] Forward(Scalar[] map, Scalar[] input, double unit, double underflow)
    {
        return
        [
            Dot(input, [map[0], map[3], map[6]], unit, underflow),
            Dot(input, [map[1], map[4], map[7]], unit, underflow),
            Dot(input, [map[2], map[5], map[8]], unit, underflow)
        ];
    }

    /// <summary>
    ///     Encloses three products followed by two ordered additions, including fused implementations that remove
    ///     rounding.
    /// </summary>
    /// <param name="left">Three first operands.</param>
    /// <param name="right">Three matching operands.</param>
    /// <param name="unit">Operation relative error.</param>
    /// <param name="underflow">Absolute underflow allowance.</param>
    /// <returns>The exact common expression and carried execution error.</returns>
    internal static Scalar Dot(ReadOnlySpan<Scalar> left, ReadOnlySpan<Scalar> right, double unit, double underflow)
    {
        var result = Operation(left[0].Multiply(right[0]), unit, underflow);
        for (var lane = 1; lane < 3; lane++)
        {
            result = Operation(result.Add(Operation(left[lane].Multiply(right[lane]), unit, underflow)), unit,
                underflow);
        }

        return result;
    }

    /// <summary>Retains authored cross-product amplitudes and handedness before forward transport.</summary>
    /// <param name="normal">Raw normal.</param>
    /// <param name="tangent">Raw tangent.</param>
    /// <param name="sign">Exact positive or negative one.</param>
    /// <param name="unit">Arithmetic relative error.</param>
    /// <param name="underflow">Absolute underflow allowance.</param>
    /// <returns>Three signed cross components; no normalization or orthogonalization is performed.</returns>
    private static Scalar[] Cross(Scalar[] normal, Scalar[] tangent, float sign, double unit, double underflow)
    {
        var result = new Scalar[3];
        for (var lane = 0; lane < 3; lane++)
        {
            var a = (lane + 1) % 3;
            var b = (lane + 2) % 3;
            result[lane] = Operation(Operation(normal[a].Multiply(tangent[b]), unit, underflow)
                    .Subtract(Operation(normal[b].Multiply(tangent[a]), unit, underflow)), unit, underflow)
                .Multiply(Scalar.Constant(sign));
        }

        return result;
    }
}
#pragma warning restore S1244
