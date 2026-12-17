// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using static Slfx77.Multitool.Core.Models.Export.SceneDirectionBounds;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneDirectionTransportArithmetic;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Map-dependent arithmetic for transporting any vertex normal through one immutable affine envelope.</summary>
/// <remarks>The zero-error binary32 case is shared by the vertices that use a completed destination skin matrix.
/// The map identity owns its cache lifetime. Vertex values and requested condition thresholds are always evaluated
/// separately. Bounds supplied by callers are checked by value and are never retained.</remarks>
internal sealed class SceneDirectionNormalMap
{
    private static readonly ConditionalWeakTable<SceneAffineMatrixEnvelope, SceneDirectionNormalMap> CompletedMaps = new();
    private static readonly double[] ZeroErrors = new double[16];

    private SceneDirectionNormalMap(Scalar[] map, Scalar[] cofactor, double minimumStretch, double condition, int sign)
    {
        Map = map;
        Cofactor = cofactor;
        MinimumStretch = minimumStretch;
        Condition = condition;
        Sign = sign;
    }

    /// <summary>Original row-major entries for forward tangent and bitangent transport.</summary>
    internal Scalar[] Map { get; }
    /// <summary>Scaled cofactor entries including all map and arithmetic errors.</summary>
    internal Scalar[] Cofactor { get; }
    /// <summary>Lower bound on the length retained by the ideal scaled cofactor map for a unit normal.</summary>
    internal double MinimumStretch { get; }
    /// <summary>Lower bound on the runtime reciprocal condition, before applying the caller's threshold.</summary>
    internal double Condition { get; }
    /// <summary>Invariant sign of the determinant over the entire matrix domain.</summary>
    internal int Sign { get; }

    /// <summary>Reuses only the same precision and complete zero additional error domain.</summary>
    internal static SceneDirectionNormalMap Prepare(SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors,
        bool binary32)
    {
        if (binary32)
        {
            for (var lane = 0; lane < errors.Count; lane++)
            {
                if (!errors[lane].Equals(0d))
                {
                    return Create(reference, errors, true);
                }
            }

            return CompletedMaps.GetValue(reference, static map => Create(map, ZeroErrors, true));
        }

        return Create(reference, errors, false);
    }

    /// <summary>Computes the scaled cofactors, determinant sign, condition and minimum stretch using the declared precision.</summary>
    private static SceneDirectionNormalMap Create(SceneAffineMatrixEnvelope reference, IReadOnlyList<double> errors,
        bool binary32)
    {
        var unit = binary32 ? FloatUnit : DoubleUnit;
        var underflow = binary32 ? float.Epsilon : double.Epsilon;
        var map = Arithmetic.Map(reference, errors);
        double maximum = 0;
        foreach (var value in map)
        {
            maximum = Math.Max(maximum, Magnitude(value));
        }

        if (!(maximum > 0))
        {
            throw Unresolved();
        }

        if (binary32 && maximum > float.MaxValue)
        {
            throw new NotSupportedException(
                "Direction transport may overflow the actual scaled binary32 normal kernel.");
        }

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
        var cofactor = Arithmetic.Cofactors(scaled, unit, underflow);
        var determinant = Arithmetic.Dot([scaled[0], scaled[1], scaled[2]], [cofactor[0], cofactor[1], cofactor[2]], unit,
            underflow);
        var determinantFloor = PositiveMagnitude(determinant.Value);
        var runtimeDeterminantFloor = SubtractFloor(determinantFloor, determinant.Error);
        if (!(runtimeDeterminantFloor > 0))
        {
            throw Unresolved();
        }

        var conditionDenominator = Product(RowNorm(scaled, false), RowNorm(cofactor, true));
        // Two row sums, their product and the final reciprocal-condition division execute in the chosen precision.
        for (var operation = 0; operation < 8; operation++)
        {
            conditionDenominator = Sum(conditionDenominator, Sum(Product(unit, conditionDenominator), underflow));
        }

        var condition = (Bound.Exact(runtimeDeterminantFloor) / Bound.Exact(conditionDenominator)).Low;
        condition = SubtractFloor(condition, Sum(Product(unit, condition), underflow));
        var minimumStretch = DivideFloor(determinantFloor, NormUpper(scaled, false));
        return new SceneDirectionNormalMap(map, cofactor, minimumStretch, condition, determinant.Value.Low > 0 ? 1 : -1);
    }
}
