// SPDX-License-Identifier: 0BSD

using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Cancels shared quaternion motion in quadratic coefficient space before taking interval ranges.</summary>
internal static class BlendDirectRigConversionMath
{
    /// <summary>Builds the exact-real WXYZ linear map from the converter's retained binary64 coefficients.</summary>
    internal static I[] QuaternionMap(IReadOnlyList<double> basis, IReadOnlyList<double> constant, double sign)
    {
        var result = new I[16];
        var determinant = BlendDirectRigMath.Determinant(basis) < 0 ? -1 : 1;
        for (var lane = 0; lane < 4; lane++)
        {
            var x = I.Exact(lane < 3 ? determinant * basis[lane] : 0);
            var y = I.Exact(lane < 3 ? determinant * basis[3 + lane] : 0);
            var z = I.Exact(lane < 3 ? determinant * basis[6 + lane] : 0);
            var w = I.Exact(lane == 3 ? 1 : 0);
            var qw = I.Exact(constant[0]); var qx = I.Exact(constant[1]);
            var qy = I.Exact(constant[2]); var qz = I.Exact(constant[3]);
            var s = I.Exact(sign);
            result[lane] = s * (w * qw - x * qx - y * qy - z * qz);
            result[4 + lane] = s * (w * qx + qw * x + y * qz - z * qy);
            result[8 + lane] = s * (w * qy + qw * y + z * qx - x * qz);
            result[12 + lane] = s * (w * qz + qw * z + x * qy - y * qx);
        }
        return result;
    }

    /// <summary>Bounds A R(q) C versus normalized(M q) times the actual stored signed diagonal scale.</summary>
    internal static (double Projection, double Normalization, double NormFloor) Linear(
        I[] left, I[] right, I[] map, I[] raw, IReadOnlyList<float> scale)
    {
        var identity = new I[16];
        for (var i = 0; i < 4; i++)
        {
            identity[i * 4 + i] = I.Exact(1);
        }
        var source = RotationNumerators(identity, false);
        var destination = RotationNumerators(map, true);
        var sourceNorm = NormPolynomial(identity);
        var destinationNorm = NormPolynomial(map);
        var n = SquaredNorm(raw);
        var mapped = Transform(map, raw, 4);
        var m = SquaredNorm(mapped);
        if (!(n.Low > 0) || !(m.Low > 0))
        {
            throw new NotSupportedException("The whole raw or mapped quaternion cell cannot be bounded away from zero.");
        }
        var normDifference = Evaluate(Subtract(destinationNorm, sourceNorm), raw).Magnitude();
        double projection = 0, normalization = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var original = new I[16];
                for (var a = 0; a < 3; a++)
                {
                    for (var b = 0; b < 3; b++)
                    {
                        AddScaled(original, source[a * 3 + b], left[row * 3 + a] * right[b * 3 + column]);
                    }
                }
                var written = Scale(destination[row * 3 + column], I.Exact(scale[column]));
                projection = Math.Max(projection, (Evaluate(Subtract(original, written), raw) / n).Magnitude());
                normalization = Math.Max(normalization,
                    (I.Exact(Evaluate(written, raw).Magnitude()) * I.Exact(normDifference) / (n * m)).High);
            }
        }
        return (Finite(projection), Finite(normalization), m.Sqrt().Low);
    }

    /// <summary>Forms one ideal column rotation, retaining quaternion amplitude through a proved positive norm.</summary>
    internal static I[] Rotation(I[] raw)
    {
        var identity = new I[16];
        for (var i = 0; i < 4; i++)
        {
            identity[i * 4 + i] = I.Exact(1);
        }
        var numerator = RotationNumerators(identity, false);
        var norm = SquaredNorm(raw);
        var result = new I[9];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = Evaluate(numerator[i], raw) / norm;
        }
        return result;
    }

    /// <summary>Promotes a retained row-vector affine matrix's linear block into column-vector interval storage.</summary>
    internal static I[] Column(IReadOnlyList<double> row) =>
        [I.Exact(row[0]), I.Exact(row[4]), I.Exact(row[8]), I.Exact(row[1]), I.Exact(row[5]), I.Exact(row[9]),
         I.Exact(row[2]), I.Exact(row[6]), I.Exact(row[10])];

    /// <summary>Multiplies two three-by-three interval matrices without contracting dependent operands.</summary>
    internal static I[] Multiply(I[] first, I[] second)
    {
        var result = new I[9];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                for (var k = 0; k < 3; k++)
                {
                    result[row * 3 + column] += first[row * 3 + k] * second[k * 3 + column];
                }
            }
        }
        return result;
    }

    /// <summary>Transforms an interval vector using a retained square map.</summary>
    internal static I[] Transform(I[] matrix, I[] vector, int width)
    {
        var result = new I[width];
        for (var row = 0; row < width; row++)
        {
            for (var column = 0; column < width; column++)
            {
                result[row] += matrix[row * width + column] * vector[column];
            }
        }
        return result;
    }

    /// <summary>Rejects an unbounded result rather than allowing it to look like a finite conversion allowance.</summary>
    internal static double Finite(double value)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new NotSupportedException("The ideal direct-conversion bound is not finite.");
        }
        return value;
    }

    /// <summary>Bounds a squared vector length while retaining the repeated-lane correlation.</summary>
    private static I SquaredNorm(I[] vector)
    {
        var result = I.Exact(0);
        foreach (var lane in vector)
        {
            result += lane.Square();
        }
        return result;
    }

    /// <summary>Builds all nine homogeneous quadratic numerators; map rows are XYZ W or W XYZ as declared.</summary>
    private static I[][] RotationNumerators(I[] map, bool wxyz)
    {
        var x = map.AsSpan(wxyz ? 4 : 0, 4).ToArray();
        var y = map.AsSpan(wxyz ? 8 : 4, 4).ToArray();
        var z = map.AsSpan(wxyz ? 12 : 8, 4).ToArray();
        var w = map.AsSpan(wxyz ? 0 : 12, 4).ToArray();
        var xx = Product(x, x); var yy = Product(y, y); var zz = Product(z, z); var ww = Product(w, w);
        var xy = Product(x, y); var xz = Product(x, z); var yz = Product(y, z);
        var xw = Product(x, w); var yw = Product(y, w); var zw = Product(z, w);
        return [Combine(ww, xx, yy, zz), Twice(xy, zw, -1), Twice(xz, yw, 1),
            Twice(xy, zw, 1), Combine(ww, yy, xx, zz), Twice(yz, xw, -1),
            Twice(xz, yw, -1), Twice(yz, xw, 1), Combine(ww, zz, xx, yy)];
    }

    /// <summary>Forms the squared norm polynomial of a four-row linear quaternion map.</summary>
    private static I[] NormPolynomial(I[] map)
    {
        var result = new I[16];
        for (var lane = 0; lane < 4; lane++)
        {
            var row = map.AsSpan(lane * 4, 4).ToArray();
            AddScaled(result, Product(row, row), I.Exact(1));
        }
        return result;
    }

    /// <summary>Collects commutative monomials before subtraction, so q[a]*q[b] and q[b]*q[a] cancel together.</summary>
    private static I[] Product(I[] first, I[] second)
    {
        var result = new I[16];
        for (var a = 0; a < 4; a++)
        {
            for (var b = a; b < 4; b++)
            {
                result[a * 4 + b] = a == b ? first[a] * second[b] : first[a] * second[b] + first[b] * second[a];
            }
        }
        return result;
    }

    /// <summary>Combines the diagonal rotation numerator's signed square terms.</summary>
    private static I[] Combine(I[] first, I[] second, I[] third, I[] fourth)
    {
        var result = new I[16];
        for (var i = 0; i < 16; i++)
        {
            result[i] = first[i] + second[i] - third[i] - fourth[i];
        }
        return result;
    }

    /// <summary>Combines the two off-diagonal quadratic terms.</summary>
    private static I[] Twice(I[] first, I[] second, int sign)
    {
        var result = new I[16];
        for (var i = 0; i < 16; i++)
        {
            result[i] = I.Exact(2) * (first[i] + I.Exact(sign) * second[i]);
        }
        return result;
    }

    /// <summary>Scales every coefficient by a constant factor.</summary>
    private static I[] Scale(I[] value, I scale)
    {
        var result = new I[16];
        for (var i = 0; i < 16; i++)
        {
            result[i] = value[i] * scale;
        }
        return result;
    }

    /// <summary>Accumulates a constant basis factor into an existing polynomial.</summary>
    private static void AddScaled(I[] target, I[] value, I scale)
    {
        for (var i = 0; i < 16; i++)
        {
            target[i] += value[i] * scale;
        }
    }

    /// <summary>Subtracts coefficients before interval evaluation, preserving cancellation of shared motion.</summary>
    private static I[] Subtract(I[] first, I[] second)
    {
        var result = new I[16];
        for (var i = 0; i < 16; i++)
        {
            result[i] = first[i] - second[i];
        }
        return result;
    }

    /// <summary>Encloses a quadratic form on a complete raw-control box, including nonunit amplitudes.</summary>
    private static I Evaluate(I[] polynomial, I[] raw)
    {
        var result = I.Exact(0);
        for (var a = 0; a < 4; a++)
        {
            for (var b = 0; b < 4; b++)
            {
                result += polynomial[a * 4 + b] * (a == b ? raw[a].Square() : raw[a] * raw[b]);
            }
        }
        return result;
    }
}
