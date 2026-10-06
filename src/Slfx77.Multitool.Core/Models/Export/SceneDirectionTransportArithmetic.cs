// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

#pragma warning disable S1244 // Exact arithmetic-profile literals and zero bounds select operation schedules, not approximate values.

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Propagates common-reference polynomial errors through cofactor normals and raw forward tangent bases.</summary>
internal static class SceneDirectionTransportArithmetic
{
    private const double DoubleUnit = 1d / 9007199254740992;
    private const double FloatUnit = 1d / 16777216;

    /// <summary>Bounds one execution's directions without subtracting independently selected matrix envelopes.</summary>
    /// <param name="reference">Common exact-real affine reference.</param><param name="errors">Already charged map errors.</param>
    /// <param name="normal">Actual authored or written normal.</param><param name="tangent">Optional actual tangent and sign.</param>
    /// <param name="binary32">Selects the declared target profile instead of the source double profile.</param>
    /// <param name="minimumCondition">Exclusive reciprocal infinity-condition threshold.</param>
    /// <returns>Angular radii, runtime condition floor and invariant determinant sign.</returns>
    internal static (double Normal, double? Tangent, double? Bitangent, double Condition, int Sign) Evaluate(
        SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors, Vector3 normal, Vector4? tangent,
        bool binary32, double minimumCondition) =>
        Evaluate(reference, errors, Vector(normal), tangent, binary32, minimumCondition);

    /// <summary>Bounds destination execution for every completed stored input in the supplied component box.</summary>
    /// <param name="reference">Exact-real destination map over the complete common window.</param>
    /// <param name="errors">Complete destination map errors relative to that reference.</param>
    /// <param name="normal">Three validated stored-component intervals; no additional input store is charged.</param>
    /// <param name="minimumCondition">Exclusive destination reciprocal infinity-condition threshold.</param>
    /// <returns>Normal arithmetic radius, runtime condition floor and invariant determinant sign under the declared profile.</returns>
    internal static (double Normal, double? Tangent, double? Bitangent, double Condition, int Sign) EvaluateStoredNormal(
        SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors, ReadOnlySpan<Bound> normal,
        double minimumCondition) => Evaluate(reference, errors, Vector(normal), null, true, minimumCondition);

    /// <summary>Executes every vector-dependent stage against completed immutable binary32 map work.</summary>
    /// <param name="preparation">The completed runtime map preparation for this same input phase.</param>
    /// <param name="normal">Three validated completed stored-component intervals.</param>
    /// <returns>The unchanged arithmetic radius, condition floor and determinant sign.</returns>
    internal static (double Normal, double Condition, int Sign) EvaluateStoredNormal(
        SceneStoredNormalMapPreparation preparation, ReadOnlySpan<Bound> normal)
    {
        var input = Vector(normal);
        if (Product(8, Sum(input[0].Value.Magnitude(), Sum(input[1].Value.Magnitude(), input[2].Value.Magnitude()))) > float.MaxValue)
            throw new NotSupportedException("Direction transport may overflow the actual scaled binary32 normal kernel.");
        var transported = Forward(preparation.Cofactors, input, FloatUnit, float.Epsilon);
        var normalFloor = ProductFloor(NormFloor(input), preparation.NormalFloorFactor);
        var normalError = Direction(transported, normalFloor, true, true);
        return (normalError, preparation.Condition, preparation.Sign);
    }

    /// <summary>Prepares only the input-independent work of the unchanged scaled binary32 normal kernel.</summary>
    /// <param name="reference">Immutable destination reference over the complete caller-qualified window.</param>
    /// <param name="errors">Validated component errors, consumed without retaining the mutable collection.</param>
    /// <param name="minimumCondition">Validated exclusive reciprocal-condition threshold.</param>
    /// <returns>Private rounded cofactors and completed map scalars; no input direction is admitted.</returns>
    /// <remarks>The operation order matches Evaluate. Normal-component overflow and every vector-dependent
    /// check remain in the prepared evaluator. Work and owned storage are fixed for a three-by-three map.</remarks>
    internal static SceneStoredNormalMapPreparation PrepareStoredNormalMap(SceneAffineMatrixEnvelope reference,
        IReadOnlyList<double> errors, double minimumCondition)
    {
        var map = Map(reference, errors);
        double maximum = 0;
        foreach (var value in map) maximum = Math.Max(maximum, Magnitude(value));
        if (!(maximum > 0)) throw Unresolved();
        if (maximum > float.MaxValue)
            throw new NotSupportedException("Direction transport may overflow the actual scaled binary32 normal kernel.");
        var scale = Math.ScaleB(1, Math.ILogB(maximum) + 1);
        var scaled = new Scalar[9];
        for (var lane = 0; lane < 9; lane++)
        {
            var value = map[lane];
            scaled[lane] = new Scalar(value.Value / Bound.Exact(scale), Bound.Exact(0), Bound.Exact(0),
                Divide(value.Error, scale)).Round(FloatUnit, float.Epsilon);
        }
        var cofactor = Cofactors(scaled, FloatUnit, float.Epsilon);
        var determinant = Dot([scaled[0], scaled[1], scaled[2]], [cofactor[0], cofactor[1], cofactor[2]],
            FloatUnit, float.Epsilon);
        var determinantFloor = PositiveMagnitude(determinant.Value);
        var runtimeDeterminantFloor = SubtractFloor(determinantFloor, determinant.Error);
        if (!(runtimeDeterminantFloor > 0)) throw Unresolved();
        var conditionDenominator = Product(RowNorm(scaled, false), RowNorm(cofactor, true));
        for (var operation = 0; operation < 8; operation++)
            conditionDenominator = Sum(conditionDenominator,
                Sum(Product(FloatUnit, conditionDenominator), float.Epsilon));
        var condition = (Bound.Exact(runtimeDeterminantFloor) / Bound.Exact(conditionDenominator)).Low;
        condition = SubtractFloor(condition, Sum(Product(FloatUnit, condition), float.Epsilon));
        if (!(condition > minimumCondition))
            throw new NotSupportedException("Direction transport cannot prove the requested reciprocal condition; narrow the parameter window or retain the diagnostic.");
        return new SceneStoredNormalMapPreparation(cofactor,
            DivideFloor(determinantFloor, NormUpper(scaled, false)), condition, determinant.Value.Low > 0 ? 1 : -1);
    }

    /// <summary>Prepares the original ideal cofactor and determinant-sign work without runtime rounding.</summary>
    /// <param name="reference">The immutable exact-real map whose complete determinant sign must be proved.</param>
    /// <returns>Private ideal cofactors, distinct from rounded destination cofactors.</returns>
    internal static SceneStoredNormalIdealPreparation PrepareIdealNormal(SceneAffineMatrixEnvelope reference)
    {
        var map = Map(reference, new double[16]);
        var cofactor = Cofactors(map, 0, 0);
        var determinant = Dot([map[0], map[1], map[2]], [cofactor[0], cofactor[1], cofactor[2]], 0, 0);
        if (!(PositiveMagnitude(determinant.Value) > 0)) throw Unresolved();
        return new SceneStoredNormalIdealPreparation(cofactor, determinant.Value.High < 0);
    }

    /// <summary>Shares the qualified cofactor and normalization schedule for exact and interval normal inputs.</summary>
    /// <param name="reference">Common exact-real affine reference.</param><param name="errors">Already charged map errors.</param>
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
        var map = Map(reference, errors);
        double maximum = 0;
        foreach (var value in map) maximum = Math.Max(maximum, Magnitude(value));
        if (!(maximum > 0)) throw Unresolved();
        if (binary32 && (maximum > float.MaxValue ||
            Product(8, Sum(input[0].Value.Magnitude(), Sum(input[1].Value.Magnitude(), input[2].Value.Magnitude()))) > float.MaxValue))
            throw new NotSupportedException("Direction transport may overflow the actual scaled binary32 normal kernel.");
        var scale = Math.ScaleB(1, Math.ILogB(maximum) + 1);
        var scaled = new Scalar[9];
        for (var lane = 0; lane < 9; lane++)
        {
            var value = map[lane];
            scaled[lane] = new Scalar(value.Value / Bound.Exact(scale), Bound.Exact(0), Bound.Exact(0),
                Divide(value.Error, scale)).Round(unit, underflow);
        }
        // Actual max-absolute scaling uses a varying positive divisor sigma <= scale. Transporting each
        // operation back by sigma/scale (or its square/cube) preserves relative error and only shrinks the
        // absolute underflow allowance. These virtual scaled nodes therefore bound that actual algorithm.
        var cofactor = Cofactors(scaled, unit, underflow);
        var determinant = Dot([scaled[0], scaled[1], scaled[2]], [cofactor[0], cofactor[1], cofactor[2]], unit, underflow);
        var determinantFloor = PositiveMagnitude(determinant.Value);
        var runtimeDeterminantFloor = SubtractFloor(determinantFloor, determinant.Error);
        if (!(runtimeDeterminantFloor > 0)) throw Unresolved();
        var conditionDenominator = Product(RowNorm(scaled, false), RowNorm(cofactor, true));
        // Two row sums, their product and the final reciprocal-condition division execute in the chosen precision.
        for (var operation = 0; operation < 8; operation++)
            conditionDenominator = Sum(conditionDenominator, Sum(Product(unit, conditionDenominator), underflow));
        var condition = (Bound.Exact(runtimeDeterminantFloor) / Bound.Exact(conditionDenominator)).Low;
        condition = SubtractFloor(condition, Sum(Product(unit, condition), underflow));
        if (!(condition > minimumCondition))
            throw new NotSupportedException("Direction transport cannot prove the requested reciprocal condition; narrow the parameter window or retain the diagnostic.");
        var transported = Forward(cofactor, input, unit, underflow);
        var normalFloor = ProductFloor(NormFloor(input), DivideFloor(determinantFloor, NormUpper(scaled, false)));
        var normalError = Direction(transported, normalFloor, binary32, true);
        double? tangentError = null, bitangentError = null;
        if (tangent is { } basis)
        {
            var tangentInput = Vector(new Vector3(basis.X, basis.Y, basis.Z));
            var bitangentInput = Cross(input, tangentInput, basis.W, unit, underflow);
            var rawCofactor = Cofactors(map, 0, 0);
            var rawDeterminant = Dot([map[0], map[1], map[2]], [rawCofactor[0], rawCofactor[1], rawCofactor[2]], 0, 0);
            var singularFloor = DivideFloor(PositiveMagnitude(rawDeterminant.Value), NormUpper(rawCofactor, false));
            tangentError = Direction(Forward(map, tangentInput, unit, underflow),
                ProductFloor(NormFloor(tangentInput), singularFloor), binary32, false);
            bitangentError = Direction(Forward(map, bitangentInput, unit, underflow),
                ProductFloor(NormFloor(bitangentInput), singularFloor), binary32, false);
        }
        return (normalError, tangentError, bitangentError, condition, determinant.Value.Low > 0 ? 1 : -1);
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
        if (!(floor > 0)) throw Unresolved();
        return Divide(Product(NormUpper(map, false), NormUpper(cofactor, false)), floor);
    }

    /// <summary>Compares new source/written boxes using only previously completed map-dependent ideal work.</summary>
    /// <param name="sourceDocumentNormal">Three validated original source stores before ideal output conversion.</param>
    /// <param name="preparation">The exact destination and optional output preparation.</param>
    /// <param name="destinationNormal">Three validated completed destination local stores.</param>
    /// <returns>The unchanged source amplitude and ideal comparison-space angular enclosure.</returns>
    internal static (Bound SourceLength, double Degrees) CompareStoredNormalRange(
        ReadOnlySpan<Bound> sourceDocumentNormal, SceneStoredNormalPreparation preparation,
        ReadOnlySpan<Bound> destinationNormal)
    {
        var source = Vector(sourceDocumentNormal);
        var length = NormInterval(source);
        if (!(length.Low > 0)) throw Unresolved();
        if (preparation.SourceIdeal is { } output) source = IdealNormal(output, source);
        var destination = IdealNormal(preparation.DestinationIdeal, Vector(destinationNormal));
        return (length, StoredInputChange(source, destination));
    }

    /// <summary>Compares complete stored source normal ranges with an ideal destination normal without inventing source-map execution.</summary>
    /// <param name="sourceDocumentNormal">Three finite stored-source component ranges before ideal output conversion.</param>
    /// <param name="destinationReference">Complete comparison-space destination reference.</param>
    /// <param name="destinationNormal">Actually written finite nonzero local normal.</param>
    /// <param name="idealOutput">Optional ideal inverse-transpose source output conversion.</param>
    /// <returns>Original source length and a conservative ideal-direction difference in comparison-space degrees.</returns>
    internal static (Bound SourceLength, double Degrees) CompareStoredNormalRange(ReadOnlySpan<Bound> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, Vector3 destinationNormal, SceneAffineMatrixEnvelope? idealOutput) =>
        CompareStoredNormalRange(sourceDocumentNormal, destinationReference, Vector(destinationNormal), idealOutput);

    /// <summary>Compares source stores with ideal destination transport of every admitted local normal store.</summary>
    /// <param name="sourceDocumentNormal">Three validated completed source component intervals.</param>
    /// <param name="destinationReference">Complete comparison-space destination reference.</param>
    /// <param name="destinationNormal">Three validated completed destination local component intervals.</param>
    /// <param name="idealOutput">Optional ideal inverse-transpose source output conversion.</param>
    /// <returns>Original source length and conservative ideal direction difference in degrees.</returns>
    internal static (Bound SourceLength, double Degrees) CompareStoredNormalRange(ReadOnlySpan<Bound> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, ReadOnlySpan<Bound> destinationNormal,
        SceneAffineMatrixEnvelope? idealOutput) =>
        CompareStoredNormalRange(sourceDocumentNormal, destinationReference, Vector(destinationNormal), idealOutput);

    /// <summary>Retains one comparison schedule for exact and interval destination inputs without evaluating a source map.</summary>
    /// <param name="sourceDocumentNormal">Three validated completed source component intervals.</param>
    /// <param name="destinationReference">Complete comparison-space destination reference.</param>
    /// <param name="destinationNormal">Completed destination local normal expressions with zero extra input error.</param>
    /// <param name="idealOutput">Optional ideal source output conversion after storage.</param>
    /// <returns>Original source length and the ideal comparison-space angular enclosure.</returns>
    private static (Bound SourceLength, double Degrees) CompareStoredNormalRange(ReadOnlySpan<Bound> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, Scalar[] destinationNormal, SceneAffineMatrixEnvelope? idealOutput)
    {
        var source = Vector(sourceDocumentNormal);
        var length = NormInterval(source);
        if (!(length.Low > 0)) throw Unresolved();
        if (idealOutput is not null) source = IdealNormal(idealOutput, source);
        var destination = IdealNormal(destinationReference, destinationNormal);
        return (length, StoredInputChange(source, destination));
    }

    /// <summary>Compares independent completed stores without charging or inventing either side's execution arithmetic.</summary>
    /// <param name="sourceDocumentNormal">Three admitted original source component intervals.</param>
    /// <param name="destinationObjectNormal">Three admitted original destination component intervals.</param>
    /// <param name="sourceToComparison">Optional ideal source inverse-transpose coordinate conversion.</param>
    /// <param name="destinationToComparison">Optional ideal destination inverse-transpose coordinate conversion.</param>
    /// <returns>Original lengths, explicit zero agreement and the complete ideal comparison-space angular bound.</returns>
    internal static (Bound SourceLength, Bound DestinationLength, bool BothZero, double Degrees) CompareStoredNormalPair(
        ReadOnlySpan<Bound> sourceDocumentNormal, ReadOnlySpan<Bound> destinationObjectNormal,
        SceneAffineMatrixEnvelope? sourceToComparison, SceneAffineMatrixEnvelope? destinationToComparison)
    {
        var source = Vector(sourceDocumentNormal);
        var destination = Vector(destinationObjectNormal);
        var bothZero = IsZero(sourceDocumentNormal) && IsZero(destinationObjectNormal);
        var sourceLength = bothZero ? Bound.Exact(0) : NormInterval(source);
        var destinationLength = bothZero ? Bound.Exact(0) : NormInterval(destination);
        if (!bothZero && (!(sourceLength.Low > 0) || !(destinationLength.Low > 0))) throw Unresolved();
        if (sourceToComparison is not null) source = IdealNormal(sourceToComparison, source);
        if (destinationToComparison is not null) destination = IdealNormal(destinationToComparison, destination);
        return (sourceLength, destinationLength, bothZero, bothZero ? 0 : StoredInputChange(source, destination));
    }

    /// <summary>Recognizes an identically zero box; signed zeros agree here while the original endpoints remain retained.</summary>
    /// <param name="normal">Three validated component intervals, retaining either sign of exact zero.</param>
    /// <returns>Whether every endpoint is exactly zero.</returns>
    private static bool IsZero(ReadOnlySpan<Bound> normal)
    {
        foreach (var component in normal)
        {
            if (!component.Low.Equals(0d) || !component.High.Equals(0d)) return false;
        }
        return true;
    }

    /// <summary>Applies prepared ideal cofactors while preserving post-product reflection-sign correction.</summary>
    /// <param name="preparation">Completed ideal cofactor and determinant-sign owner.</param>
    /// <param name="normal">Fresh vector nodes; neither vector results nor normalization are cached.</param>
    /// <returns>The same positive multiple of the ideal transported direction as the unprepared path.</returns>
    private static Scalar[] IdealNormal(SceneStoredNormalIdealPreparation preparation, Scalar[] normal)
    {
        var result = Forward(preparation.Cofactors, normal, 0, 0);
        if (preparation.Reflected)
        {
            for (var lane = 0; lane < result.Length; lane++) result[lane] = result[lane].Multiply(Scalar.Constant(-1));
        }
        return result;
    }

    /// <summary>Retains an exact ideal inverse-transpose direction, including reflection sign, without normalization or runtime rounding.</summary>
    /// <param name="reference">Finite affine reference with a provable invariant nonzero determinant.</param>
    /// <param name="normal">Three exact input expressions.</param>
    /// <returns>A positive scalar multiple of the ideal transported normal, sufficient for directional comparison only.</returns>
    private static Scalar[] IdealNormal(SceneAffineMatrixEnvelope reference, Scalar[] normal)
    {
        var map = Map(reference, new double[16]);
        var cofactor = Cofactors(map, 0, 0);
        var determinant = Dot([map[0], map[1], map[2]], [cofactor[0], cofactor[1], cofactor[2]], 0, 0);
        if (!(PositiveMagnitude(determinant.Value) > 0)) throw Unresolved();
        var result = Forward(cofactor, normal, 0, 0);
        if (determinant.Value.High < 0)
        {
            for (var lane = 0; lane < result.Length; lane++) result[lane] = result[lane].Multiply(Scalar.Constant(-1));
        }
        return result;
    }

    /// <summary>Bounds changed authored versus written input directions after the reference linear map.</summary>
    /// <param name="reference">Common comparison-space map.</param><param name="sourceNormal">Original normal.</param>
    /// <param name="destinationNormal">Actually written normal.</param><param name="sourceTangent">Original optional tangent.</param>
    /// <param name="destinationTangent">Actually written optional tangent.</param>
    /// <returns>Normal, tangent and bitangent input-change angular radii after map conditioning.</returns>
    internal static (double Normal, double Tangent, double Bitangent) InputChanges(SceneAffineMatrixEnvelope reference,
        Vector3 sourceNormal, Vector3 destinationNormal, Vector4? sourceTangent, Vector4? destinationTangent)
    {
        var condition = Condition(reference);
        var source = Vector(sourceNormal);
        var destination = Vector(destinationNormal);
        var normal = InputChange(source, destination, condition);
        if (sourceTangent is not { } a || destinationTangent is not { } b) return (normal, 0, 0);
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
        ReadOnlySpan<Bound> destinationNormal) =>
        InputChange(Vector(sourceNormal), Vector(destinationNormal), Condition(reference));

    /// <summary>Amplifies an already qualified angular radius through an exact ideal output transform.</summary>
    /// <param name="degrees">The source document-space angular radius.</param><param name="condition">Spectral-condition upper bound.</param>
    /// <returns>A comparison-space radius; 180 degrees denotes no useful directional agreement, never acceptance.</returns>
    internal static double Amplify(double degrees, double condition)
    {
        if (degrees == 0) return 0;
        if (degrees >= 90) return 180;
        // The angular radius bounds its sine. Mapping the inscribed error ball gives an arcsine bound;
        // the chord from zero to pi/2 bounds arcsine above without a transcendental-error premise.
        var ratio = Product(condition, Product(degrees,
            (Bound.Exact(Math.BitIncrement(Math.PI)) / Bound.Exact(180)).High));
        return ratio >= 1 ? 180 : Product(90, ratio);
    }

    /// <summary>Builds nine scalar nodes retaining source identity and separate supplied deviations.</summary>
    /// <param name="reference">Common affine reference.</param><param name="errors">Sixteen admitted component errors.</param>
    /// <returns>Row-major linear nodes; translation does not affect directions.</returns>
    private static Scalar[] Map(SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors)
    {
        var result = new Scalar[9];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                result[row * 3 + column] = new Scalar(reference.Components[lane], Bound.Exact(0), Bound.Exact(0), errors[lane]);
            }
        }
        return result;
    }

    /// <summary>Expands the same row-vector cofactor matrix used by the source, without an accidental transpose.</summary>
    /// <param name="map">Nine row-major linear components.</param><param name="unit">Operation relative error.</param>
    /// <param name="underflow">Operation absolute underflow allowance.</param><returns>Nine row-major cofactors.</returns>
    private static Scalar[] Cofactors(Scalar[] map, double unit, double underflow)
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
                    .Subtract(Operation(map[a * 3 + y].Multiply(map[b * 3 + x]), unit, underflow)), unit, underflow);
            }
        }
        return result;
    }

    /// <summary>Transforms a raw row-vector direction before any normalization.</summary>
    /// <param name="map">Nine row-major map or cofactor entries.</param><param name="input">Three raw components.</param>
    /// <param name="unit">Operation relative error.</param><param name="underflow">Absolute underflow allowance.</param>
    /// <returns>Three reference outputs with separately propagated execution errors.</returns>
    private static Scalar[] Forward(ReadOnlySpan<Scalar> map, Scalar[] input, double unit, double underflow) =>
        [Dot(input, [map[0], map[3], map[6]], unit, underflow),
         Dot(input, [map[1], map[4], map[7]], unit, underflow),
         Dot(input, [map[2], map[5], map[8]], unit, underflow)];

    /// <summary>Encloses three products followed by two ordered additions, including fused implementations that remove rounding.</summary>
    /// <param name="left">Three first operands.</param><param name="right">Three matching operands.</param>
    /// <param name="unit">Operation relative error.</param><param name="underflow">Absolute underflow allowance.</param>
    /// <returns>The exact common expression and carried execution error.</returns>
    private static Scalar Dot(Scalar[] left, Scalar[] right, double unit, double underflow)
    {
        var result = Operation(left[0].Multiply(right[0]), unit, underflow);
        for (var lane = 1; lane < 3; lane++)
            result = Operation(result.Add(Operation(left[lane].Multiply(right[lane]), unit, underflow)), unit, underflow);
        return result;
    }

    /// <summary>Retains authored cross-product amplitudes and handedness before forward transport.</summary>
    /// <param name="normal">Raw normal.</param><param name="tangent">Raw tangent.</param><param name="sign">Exact positive or negative one.</param>
    /// <param name="unit">Arithmetic relative error.</param><param name="underflow">Absolute underflow allowance.</param>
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

    /// <summary>Bounds a nonzero transported direction, preserving the source's final raw Float32 tangent store.</summary>
    /// <param name="vector">Three reference outputs and execution errors.</param><param name="algebraicFloor">Singular-value-based norm floor.</param>
    /// <param name="binary32">Whether the target uses binary32 arithmetic.</param><param name="normal">Whether scaled normalization precedes storage.</param>
    /// <returns>A degree radius against the exact reference direction.</returns>
    private static double Direction(Scalar[] vector, double algebraicFloor, bool binary32, bool normal)
    {
        var floor = Math.Max(NormFloor(vector), algebraicFloor);
        if (!(floor > 0)) throw Unresolved();
        if (!normal)
        {
            for (var lane = 0; lane < vector.Length; lane++)
            {
                vector[lane] = vector[lane].StoreFloat32();
                vector[lane].RequireFinite();
            }
        }
        var error = NormErrors(vector);
        var ratio = Divide(error, floor);
        if (!(ratio < 1)) throw Unresolved();
        var degrees = Product(90, ratio);
        if (normal)
        {
            // Max-component scaling leaves one component exactly +/-1 and all others <=1. Six division,
            // product/add and correctly rounded sqrt stages plus final component division have a conservative
            // unit-vector error <=64u. Source uses binary64 then one Float32 store; target already uses binary32.
            var normalization = Product(64, binary32 ? FloatUnit : DoubleUnit);
            if (!binary32) normalization = Sum(normalization,
                Sum(Product(FloatUnit, Sum(1, normalization)), Product(2, float.Epsilon)));
            degrees = Sum(degrees, Product(90, normalization));
        }
        return degrees;
    }

    /// <summary>Intersects independent completed-store direction bounds without adding execution or normalization error.</summary>
    /// <param name="first">Original stored direction after its optional ideal comparison transform.</param>
    /// <param name="last">Destination stored direction after its optional ideal comparison transform.</param>
    /// <returns>The smaller of the existing normalized-distance bound and a qualified acute-angle bound.</returns>
    /// <remarks>The existing calculation runs first, preserving its domain failures. The supplementary bound
    /// does not assume equal amplitudes, correlated boxes or shared parameter values. Runtime arithmetic
    /// remains separately charged by the calling certificate.</remarks>
    private static double StoredInputChange(Scalar[] first, Scalar[] last) =>
        Math.Min(InputChange(first, last, 1), AcuteInputChange(first, last));

    /// <summary>Bounds an acute angle directly from outward cross-product and dot-product enclosures.</summary>
    /// <param name="first">Three finite ideal source component intervals.</param>
    /// <param name="last">Three finite ideal destination component intervals.</param>
    /// <returns>A conservative degree bound, or 180 when the optional calculation supplies no improvement.</returns>
    /// <remarks>Each vector is divided by a constant positive magnitude, preserving every direction without
    /// interval normalization. A strictly positive dot floor proves an acute angle, where theta is at most
    /// tan(theta) = |cross|/dot in radians. Outward arithmetic and a lower bound on pi qualify conversion to
    /// degrees without a transcendental-function error premise. This is ideal comparison arithmetic only;
    /// completed stores and their original lengths are never changed.</remarks>
    private static double AcuteInputChange(Scalar[] first, Scalar[] last)
    {
        double firstScale = 0, lastScale = 0;
        for (var lane = 0; lane < 3; lane++)
        {
            firstScale = Math.Max(firstScale, first[lane].Value.Magnitude());
            lastScale = Math.Max(lastScale, last[lane].Value.Magnitude());
        }
        if (!(firstScale > 0) || !(lastScale > 0) || !double.IsFinite(firstScale) || !double.IsFinite(lastScale)) return 180;
        Span<Bound> a = stackalloc Bound[3];
        Span<Bound> b = stackalloc Bound[3];
        var dot = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            a[lane] = first[lane].Value / Bound.Exact(firstScale);
            b[lane] = last[lane].Value / Bound.Exact(lastScale);
            dot += a[lane] * b[lane];
        }
        if (!(dot.Low > 0)) return 180;
        var crossSquared = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            var j = (lane + 1) % 3;
            var k = (lane + 2) % 3;
            crossSquared += (a[j] * b[k] - a[k] * b[j]).Square();
        }
        var ratio = crossSquared.Sqrt() / Bound.Exact(dot.Low);
        var degrees = (ratio * (Bound.Exact(180) / Bound.Exact(Math.BitDecrement(Math.PI)))).High;
        return double.IsFinite(degrees) && degrees >= 0 ? Math.Min(180, degrees) : 180;
    }

    /// <summary>Bounds the angular change of two independently enclosed nonzero inputs through an invertible common map.</summary>
    /// <param name="first">Original exact input expression.</param><param name="last">Written exact input expression.</param>
    /// <param name="condition">Map spectral-condition upper bound.</param><returns>Conservative mapped angle in degrees.</returns>
    private static double InputChange(Scalar[] first, Scalar[] last, double condition)
    {
        var firstNorm = NormInterval(first);
        var lastNorm = NormInterval(last);
        if (!(firstNorm.Low > 0) || !(lastNorm.Low > 0)) throw Unresolved();
        var sum = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
            sum += (first[lane].Value / firstNorm - last[lane].Value / lastNorm).Square();
        var distance = sum.Sqrt().High;
        var mapped = Product(condition, distance);
        return mapped >= 1 ? 180 : Product(90, mapped);
    }

    /// <summary>Captures unchanged Float32 vector components as exact real constants.</summary>
    /// <param name="vector">Finite original or written vector.</param><returns>Three constant scalar nodes.</returns>
    private static Scalar[] Vector(Vector3 vector) => [Scalar.Constant(vector.X), Scalar.Constant(vector.Y), Scalar.Constant(vector.Z)];

    /// <summary>Retains completed component ranges as exact-real expressions without an additional runtime store.</summary>
    /// <param name="vector">Three validated stored-component intervals.</param><returns>Three independent scalar nodes.</returns>
    private static Scalar[] Vector(ReadOnlySpan<Bound> vector) =>
        [new(vector[0], Bound.Exact(0), Bound.Exact(0), 0),
         new(vector[1], Bound.Exact(0), Bound.Exact(0), 0),
         new(vector[2], Bound.Exact(0), Bound.Exact(0), 0)];

    /// <summary>Charges one explicitly qualified operation and rejects possible nonfinite binary32 arithmetic.</summary>
    /// <param name="value">Reference operation and propagated errors.</param><param name="unit">Relative rounding unit, or zero for exact reference.</param>
    /// <param name="underflow">Absolute rounding allowance.</param><returns>The charged finite operation.</returns>
    private static Scalar Operation(Scalar value, double unit, double underflow)
    {
        var result = unit == 0 ? value : value.Round(unit, underflow);
        result.RequireFinite();
        if (unit == FloatUnit && Magnitude(result) > float.MaxValue)
            throw new NotSupportedException("Direction transport may overflow the declared binary32 arithmetic.");
        return result;
    }

    /// <summary>Bounds a row infinity norm, or the adjugate row norm obtained from cofactor columns.</summary>
    /// <param name="matrix">Nine matrix or cofactor nodes.</param><param name="transpose">Whether rows are read as columns.</param>
    /// <returns>A finite upper infinity norm including all runtime error.</returns>
    private static double RowNorm(Scalar[] matrix, bool transpose)
    {
        double maximum = 0;
        for (var row = 0; row < 3; row++)
        {
            double sum = 0;
            for (var column = 0; column < 3; column++) sum = Sum(sum, Magnitude(matrix[transpose ? column * 3 + row : row * 3 + column]));
            maximum = Math.Max(maximum, sum);
        }
        return maximum;
    }

    /// <summary>Bounds a reference vector or matrix Frobenius norm.</summary>
    /// <param name="values">Reference scalar components.</param><param name="errors">Whether to include runtime deviations.</param>
    /// <returns>A finite norm upper bound.</returns>
    private static double NormUpper(Scalar[] values, bool errors)
    {
        var sum = Bound.Exact(0);
        foreach (var value in values) sum += Bound.Exact(errors ? Magnitude(value) : value.Value.Magnitude()).Square();
        return Finite(sum.Sqrt().High);
    }

    /// <summary>Encloses a reference vector's exact Euclidean length.</summary>
    /// <param name="values">Reference components, without runtime deviations.</param><returns>A nonnegative length interval.</returns>
    private static Bound NormInterval(Scalar[] values)
    {
        var sum = Bound.Exact(0);
        foreach (var value in values) sum += value.Value.Square();
        return sum.Sqrt();
    }

    /// <summary>Returns a nonnegative direct reference norm floor.</summary>
    /// <param name="values">Reference vector components.</param><returns>Zero when independent intervals cannot prove a nonzero vector.</returns>
    private static double NormFloor(Scalar[] values) => Math.Max(0, NormInterval(values).Low);

    /// <summary>Bounds the Euclidean length of an execution's separate component deviations.</summary>
    /// <param name="values">Reference scalars carrying runtime errors.</param><returns>Finite error norm.</returns>
    private static double NormErrors(Scalar[] values)
    {
        var sum = Bound.Exact(0);
        foreach (var value in values) sum += Bound.Exact(value.Error).Square();
        return Finite(sum.Sqrt().High);
    }

    /// <summary>Bounds a scalar's reference plus runtime magnitude.</summary>
    /// <param name="value">Qualified scalar node.</param><returns>A finite nonnegative magnitude.</returns>
    private static double Magnitude(Scalar value) => Sum(value.Value.Magnitude(), value.Error);

    /// <summary>Extracts an absolute floor only when the interval has a proven invariant nonzero sign.</summary>
    /// <param name="value">Finite determinant or scalar enclosure.</param><returns>Positive floor, or zero if its sign is unresolved.</returns>
    private static double PositiveMagnitude(Bound value) => value.Low > 0 ? value.Low : Math.Max(0, -value.High);

    /// <summary>Adds nonnegative bounds with outward rounding.</summary>
    /// <param name="first">First nonnegative radius.</param><param name="last">Second radius.</param><returns>Finite outward sum.</returns>
    internal static double Sum(double first, double last) => Finite(SceneHierarchyArithmetic.Sum(first, last));
    /// <summary>Multiplies nonnegative bounds with outward rounding.</summary>
    /// <param name="first">First nonnegative magnitude.</param><param name="last">Second magnitude.</param><returns>Finite outward product.</returns>
    private static double Product(double first, double last) => first == 0 || last == 0 ? 0 :
        Finite((Bound.Exact(first) * Bound.Exact(last)).High);
    /// <summary>Divides finite nonnegative bounds using a proved positive lower denominator.</summary>
    /// <param name="value">Nonnegative numerator.</param><param name="divisor">Positive lower denominator.</param><returns>Finite quotient upper bound.</returns>
    private static double Divide(double value, double divisor) => value == 0 ? 0 : Finite((Bound.Exact(value) / Bound.Exact(divisor)).High);
    /// <summary>Returns an outward lower quotient for positive norm and determinant floors.</summary>
    /// <param name="value">Nonnegative numerator floor.</param><param name="divisor">Positive denominator upper bound.</param><returns>Nonnegative quotient floor.</returns>
    private static double DivideFloor(double value, double divisor) => Math.Max(0, (Bound.Exact(value) / Bound.Exact(divisor)).Low);
    /// <summary>Returns an outward lower product of nonnegative floors.</summary>
    /// <param name="first">First floor.</param><param name="last">Second floor.</param><returns>Nonnegative product floor.</returns>
    private static double ProductFloor(double first, double last) => Math.Max(0, (Bound.Exact(first) * Bound.Exact(last)).Low);
    /// <summary>Subtracts a certified error without claiming a negative magnitude floor.</summary>
    /// <param name="value">Reference magnitude floor.</param><param name="error">Execution error radius.</param><returns>Nonnegative remaining floor.</returns>
    private static double SubtractFloor(double value, double error) => Math.Max(0, (Bound.Exact(value) - Bound.Exact(error)).Low);
    /// <summary>Refuses nonfinite bounds rather than publishing a fabricated directional radius.</summary>
    /// <param name="value">Candidate nonnegative bound.</param><returns>The unchanged finite bound.</returns>
    private static double Finite(double value) => double.IsFinite(value) && value >= 0 ? value : throw Unresolved();
    /// <summary>Explains the unresolved map/vector domain so callers can narrow the parameter interval.</summary>
    /// <returns>A concrete unsupported-domain exception without discarding source evidence.</returns>
    private static NotSupportedException Unresolved() => new("Direction transport cannot prove a finite nonzero vector and invariant determinant; narrow the parameter window or retain the diagnostic.");
}
#pragma warning restore S1244
