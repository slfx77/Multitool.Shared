using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Finite, scaled arithmetic for camera bases and row-vector view matrices.</summary>
internal static class CameraMath
{
    /// <summary>Rejects a vector containing a non-finite component.</summary>
    /// <param name="value">Vector to inspect without modifying it.</param>
    /// <param name="parameterName">Public input name used in the exception.</param>
    internal static void RequireFinite(Vector3 value, string parameterName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Camera vectors must be finite.");
        }
    }

    /// <summary>Normalizes a nonzero finite vector without squaring its original scale.</summary>
    /// <param name="x">First component, including differences computed in double precision.</param>
    /// <param name="y">Second component.</param>
    /// <param name="z">Third component.</param>
    /// <param name="parameterName">Input name reported when the direction is undefined.</param>
    /// <returns>A finite Float32 unit direction.</returns>
    internal static Vector3 Unit(double x, double y, double z, string parameterName)
    {
        var scale = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        if (!double.IsFinite(scale) || scale == 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Camera directions must be finite and nonzero.");
        }

        x /= scale;
        y /= scale;
        z /= scale;
        var length = Math.Sqrt(x * x + y * y + z * z);
        return new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
    }

    /// <summary>Normalizes the cross product in double precision, rejecting parallel directions.</summary>
    /// <param name="left">First finite vector.</param>
    /// <param name="right">Second finite vector.</param>
    /// <param name="parameterName">Input name reported for parallel vectors.</param>
    /// <returns>The unit cross-product direction.</returns>
    internal static Vector3 UnitCross(Vector3 left, Vector3 right, string parameterName)
    {
        return Unit(
            (double)left.Y * right.Z - (double)left.Z * right.Y,
            (double)left.Z * right.X - (double)left.X * right.Z,
            (double)left.X * right.Y - (double)left.Y * right.X, parameterName);
    }

    /// <summary>Converts a calculated scalar to finite Float32 or reports an unrepresentable frame.</summary>
    /// <param name="value">Double-precision intermediate.</param>
    /// <returns>The finite rounded Float32 value.</returns>
    internal static float Scalar(double value)
    {
        var result = (float)value;
        if (!float.IsFinite(result))
        {
            throw new ArithmeticException("The camera frame exceeds the finite Float32 domain.");
        }

        return result;
    }

    /// <summary>Accumulates a three-component inner product without Float32 intermediate overflow.</summary>
    /// <param name="left">First finite vector.</param>
    /// <param name="right">Second finite vector.</param>
    /// <returns>The double-precision inner product.</returns>
    internal static double Dot(Vector3 left, Vector3 right)
    {
        return (double)left.X * right.X + (double)left.Y * right.Y + (double)left.Z * right.Z;
    }

    /// <summary>Rejects non-finite or subnormal matrix coefficients that cannot preserve this native shader profile.</summary>
    /// <param name="value">Calculated view, projection or combined matrix.</param>
    internal static void RequireShaderMatrix(Matrix4x4 value)
    {
        if (!ShaderScalar(value.M11) || !ShaderScalar(value.M12) || !ShaderScalar(value.M13) ||
            !ShaderScalar(value.M14) ||
            !ShaderScalar(value.M21) || !ShaderScalar(value.M22) || !ShaderScalar(value.M23) ||
            !ShaderScalar(value.M24) ||
            !ShaderScalar(value.M31) || !ShaderScalar(value.M32) || !ShaderScalar(value.M33) ||
            !ShaderScalar(value.M34) ||
            !ShaderScalar(value.M41) || !ShaderScalar(value.M42) || !ShaderScalar(value.M43) ||
            !ShaderScalar(value.M44))
        {
            throw new ArithmeticException("The camera matrix requires a non-finite or subnormal shader coefficient.");
        }
    }

    /// <summary>Admits zeros and normal finite coefficients without relying on GPU subnormal preservation.</summary>
    /// <param name="value">One rounded Float32 matrix coefficient.</param>
    /// <returns>Whether shader multiplication can receive the coefficient without denormal flushing.</returns>
    private static bool ShaderScalar(float value)
    {
        return float.IsFinite(value) && !float.IsSubnormal(value);
    }
}
