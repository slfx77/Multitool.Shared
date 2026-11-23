using System.Numerics;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Binary64 scratch coordinates for collision math; no source position buffer is copied or retained.</summary>
/// <param name="X">First Cartesian or horizontal component.</param>
/// <param name="Y">Second Cartesian or horizontal component.</param>
/// <param name="Z">Third Cartesian component, or signed height in the walk frame.</param>
internal readonly record struct SceneWalkVector(double X, double Y, double Z)
{
    /// <summary>Returns a finite squared length for every finite Float32 source vector or cross product.</summary>
    internal double LengthSquared => X * X + Y * Y + Z * Z;

    /// <summary>Promotes source coordinates before subtraction, products or normalization.</summary>
    internal static SceneWalkVector From(Vector3 value)
    {
        return new SceneWalkVector(value.X, value.Y, value.Z);
    }

    /// <summary>Adds scratch coordinates without reducing intermediate precision.</summary>
    public static SceneWalkVector operator +(SceneWalkVector left, SceneWalkVector right)
    {
        return new SceneWalkVector(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
    }

    /// <summary>Subtracts scratch coordinates without Float32 overflow or cancellation.</summary>
    public static SceneWalkVector operator -(SceneWalkVector left, SceneWalkVector right)
    {
        return new SceneWalkVector(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
    }

    /// <summary>Scales a scratch vector by a finite scalar.</summary>
    public static SceneWalkVector operator *(SceneWalkVector value, double scale)
    {
        return new SceneWalkVector(value.X * scale, value.Y * scale, value.Z * scale);
    }

    /// <summary>Computes an ordinary binary64 dot product.</summary>
    internal static double Dot(SceneWalkVector left, SceneWalkVector right)
    {
        return left.X * right.X + left.Y * right.Y + left.Z * right.Z;
    }

    /// <summary>Computes a face normal or an orthogonal direction without Float32 cross-product overflow.</summary>
    internal static SceneWalkVector Cross(SceneWalkVector left, SceneWalkVector right)
    {
        return new SceneWalkVector(left.Y * right.Z - left.Z * right.Y, left.Z * right.X - left.X * right.Z,
            left.X * right.Y - left.Y * right.X);
    }

    /// <summary>Returns a unit vector, rejecting missing directions instead of inventing a world-up axis.</summary>
    internal SceneWalkVector Normalized()
    {
        var length = Math.Sqrt(LengthSquared);
        if (!double.IsFinite(length) || length == 0)
        {
            throw new ArgumentException("Walk directions must be finite and nonzero.");
        }

        return this * (1 / length);
    }
}
