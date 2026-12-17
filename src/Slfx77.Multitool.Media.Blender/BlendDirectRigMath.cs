// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Changes constant bind bases in binary64 without normalizing authored quaternion controls.</summary>
internal static class BlendDirectRigMath
{
    /// <summary>Promotes source row-vector matrix storage without transposing its convention.</summary>
    internal static double[] Row(Matrix4x4 m) =>
        [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24,
         m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44];

    /// <summary>Multiplies two row-major matrices in double precision.</summary>
    internal static double[] Multiply(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        var result = new double[16];
        for (var r = 0; r < 4; r++)
        {
            for (var c = 0; c < 4; c++)
            {
                for (var k = 0; k < 4; k++)
                {
                    result[r * 4 + c] += a[r * 4 + k] * b[k * 4 + c];
                }
            }
        }
        return result;
    }

    /// <summary>Inverts an admitted finite affine matrix using bounded pivoted elimination.</summary>
    internal static double[] Inverse(IReadOnlyList<double> matrix)
    {
        Span<double> work = stackalloc double[32];
        work.Clear();
        for (var r = 0; r < 4; r++)
        {
            for (var c = 0; c < 4; c++)
            {
                work[r * 8 + c] = matrix[r * 4 + c];
            }
            work[r * 8 + 4 + r] = 1;
        }
        for (var c = 0; c < 4; c++)
        {
            var pivot = c;
            for (var r = c + 1; r < 4; r++)
            {
                if (Math.Abs(work[r * 8 + c]) > Math.Abs(work[pivot * 8 + c]))
                {
                    pivot = r;
                }
            }
            if (work[pivot * 8 + c] == 0)
            {
                throw new BlendDirectRigRefusalException("Direct bone actions require invertible stored rest and bind matrices.");
            }
            for (var k = 0; k < 8; k++)
            {
                (work[c * 8 + k], work[pivot * 8 + k]) = (work[pivot * 8 + k], work[c * 8 + k]);
            }
            var divisor = work[c * 8 + c];
            for (var k = 0; k < 8; k++)
            {
                work[c * 8 + k] /= divisor;
            }
            for (var r = 0; r < 4; r++)
            {
                if (r == c)
                {
                    continue;
                }
                var factor = work[r * 8 + c];
                for (var k = 0; k < 8; k++)
                {
                    work[r * 8 + k] -= factor * work[c * 8 + k];
                }
            }
        }
        var result = new double[16];
        for (var r = 0; r < 4; r++)
        {
            for (var c = 0; c < 4; c++)
            {
                var value = work[r * 8 + c + 4];
                if (!double.IsFinite(value))
                {
                    throw new ArithmeticException("Direct bone basis inversion is nonfinite.");
                }
                result[r * 4 + c] = value;
            }
        }
        return result;
    }

    /// <summary>Extracts the equivalent column-vector three-by-three map.</summary>
    internal static double[] ColumnLinear(IReadOnlyList<double> row) =>
        [row[0], row[4], row[8], row[1], row[5], row[9], row[2], row[6], row[10]];

    /// <summary>Uses the existing bounded polar factorization, retaining a possible reflection.</summary>
    internal static double[] Orthogonal(double[] source)
    {
        Span<double> u = stackalloc double[9];
        Span<double> v = stackalloc double[9];
        Span<double> singular = stackalloc double[3];
        SceneLinearSlotPolar.Decompose(source, u, singular, v);
        if (!(singular[2] > 0))
        {
            throw new BlendDirectRigRefusalException("Direct bone actions require nonsingular constant basis factors.");
        }
        var result = new double[9];
        for (var r = 0; r < 3; r++)
        {
            for (var c = 0; c < 3; c++)
            {
                result[3 * r + c] = u[3 * r] * v[3 * c] + u[3 * r + 1] * v[3 * c + 1] +
                                    u[3 * r + 2] * v[3 * c + 2];
            }
        }
        return result;
    }

    /// <summary>Returns the signed determinant of a three-by-three column map.</summary>
    internal static double Determinant(IReadOnlyList<double> m) =>
        m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) +
        m[2] * (m[3] * m[7] - m[4] * m[6]);

    /// <summary>Transforms one ordinary XYZ vector through a constant column map.</summary>
    internal static double[] Transform(IReadOnlyList<double> m, IReadOnlyList<double> vector) =>
        [m[0] * vector[0] + m[1] * vector[1] + m[2] * vector[2],
         m[3] * vector[0] + m[4] * vector[1] + m[5] * vector[2],
         m[6] * vector[0] + m[7] * vector[1] + m[8] * vector[2]];

    /// <summary>Builds the proper quaternion constant for A * R(q) * C * D; D carries any reflection in scale.</summary>
    internal static double[] RotationConstant(double[] a, double[] c, out double reflection)
    {
        reflection = Determinant(a) * Determinant(c) < 0 ? -1 : 1;
        var m = new double[9];
        for (var r = 0; r < 3; r++)
        {
            for (var col = 0; col < 3; col++)
            {
                for (var k = 0; k < 3; k++)
                {
                    m[3 * r + col] += a[3 * r + k] * c[3 * k + col];
                }
                if (col == 2)
                {
                    m[3 * r + col] *= reflection;
                }
            }
        }
        return Quaternion(m);
    }

    /// <summary>Extracts and normalizes only a constant proper basis rotation, returning WXYZ.</summary>
    private static double[] Quaternion(double[] m)
    {
        double w, x, y, z;
        var trace = m[0] + m[4] + m[8];
        if (trace > 0)
        {
            var s = Math.Sqrt(trace + 1) * 2;
            w = s / 4; x = (m[7] - m[5]) / s; y = (m[2] - m[6]) / s; z = (m[3] - m[1]) / s;
        }
        else if (m[0] > m[4] && m[0] > m[8])
        {
            var s = Math.Sqrt(1 + m[0] - m[4] - m[8]) * 2;
            w = (m[7] - m[5]) / s; x = s / 4; y = (m[1] + m[3]) / s; z = (m[2] + m[6]) / s;
        }
        else if (m[4] > m[8])
        {
            var s = Math.Sqrt(1 + m[4] - m[0] - m[8]) * 2;
            w = (m[2] - m[6]) / s; x = (m[1] + m[3]) / s; y = s / 4; z = (m[5] + m[7]) / s;
        }
        else
        {
            var s = Math.Sqrt(1 + m[8] - m[0] - m[4]) * 2;
            w = (m[3] - m[1]) / s; x = (m[2] + m[6]) / s; y = (m[5] + m[7]) / s; z = s / 4;
        }
        var length = Math.Sqrt(w * w + x * x + y * y + z * z);
        return [w / length, x / length, y / length, z / length];
    }

    /// <summary>Applies a linear orthogonal basis change to raw XYZW controls, publishing WXYZ without normalization.</summary>
    internal static double[] Rotation(double[] a, double[] constant, IReadOnlyList<double> raw, double sign)
    {
        var xyz = Transform(a, raw);
        var determinant = Determinant(a) < 0 ? -1 : 1;
        var x = determinant * xyz[0]; var y = determinant * xyz[1]; var z = determinant * xyz[2];
        var w = raw[3];
        var qw = constant[0]; var qx = constant[1]; var qy = constant[2]; var qz = constant[3];
        return [sign * (w * qw - x * qx - y * qy - z * qz),
                sign * (w * qx + qw * x + y * qz - z * qy),
                sign * (w * qy + qw * y + z * qx - x * qz),
                sign * (w * qz + qw * z + x * qy - y * qx)];
    }

    /// <summary>Forms a row-vector unit rotation solely for candidate decomposition diagnostics.</summary>
    internal static double[] UnitRotationRow(IReadOnlyList<double> q)
    {
        var length = Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
        if (!(length > 0) || !double.IsFinite(length))
        {
            throw new BlendDirectRigRefusalException("A direct bone rotation requires a finite nonzero raw quaternion.");
        }
        var w = q[0] / length; var x = q[1] / length; var y = q[2] / length; var z = q[3] / length;
        return [1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
                2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
                2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0,
                0, 0, 0, 1];
    }
}
