// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains double-precision intermediates for ideal billboard facing.</summary>
/// <param name="X">The first component.</param>
/// <param name="Y">The second component.</param>
/// <param name="Z">The third component.</param>
internal readonly record struct SceneBillboardVector(double X, double Y, double Z)
{
    /// <summary>The squared Euclidean length before destination rounding.</summary>
    internal double LengthSquared => Dot(this);

    /// <summary>Copies an authored Float32 vector without changing its components.</summary>
    internal static SceneBillboardVector From(Vector3 value)
    {
        return new SceneBillboardVector(value.X, value.Y, value.Z);
    }

    /// <summary>Computes the scalar product of two finite directions.</summary>
    internal double Dot(SceneBillboardVector other)
    {
        return X * other.X + Y * other.Y + Z * other.Z;
    }

    /// <summary>Computes a right-handed cross product without Float32 underflow.</summary>
    internal SceneBillboardVector Cross(SceneBillboardVector other)
    {
        return new SceneBillboardVector(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z,
            X * other.Y - Y * other.X);
    }

    /// <summary>Adds a displacement or basis contribution.</summary>
    internal SceneBillboardVector Add(SceneBillboardVector other)
    {
        return new SceneBillboardVector(X + other.X, Y + other.Y, Z + other.Z);
    }

    /// <summary>Subtracts a displacement or projection.</summary>
    internal SceneBillboardVector Subtract(SceneBillboardVector other)
    {
        return new SceneBillboardVector(X - other.X, Y - other.Y, Z - other.Z);
    }

    /// <summary>Scales a direction without rounding to destination storage.</summary>
    internal SceneBillboardVector Scale(double scale)
    {
        return new SceneBillboardVector(X * scale, Y * scale, Z * scale);
    }

    /// <summary>Normalizes a finite nonzero direction without selecting a fallback axis.</summary>
    /// <param name="meaning">The direction identified in an unsupported diagnostic.</param>
    /// <exception cref="NotSupportedException">The direction is zero or cannot be normalized finitely.</exception>
    internal SceneBillboardVector Unit(string meaning)
    {
        var length = Math.Sqrt(LengthSquared);
        if (!(length > 0) || !double.IsFinite(length))
        {
            throw new NotSupportedException($"Billboard {meaning} has no finite nonzero direction.");
        }

        return Scale(1 / length);
    }

    /// <summary>Removes the component along a unit axis.</summary>
    internal SceneBillboardVector ProjectPerpendicular(SceneBillboardVector axis)
    {
        return Subtract(axis.Scale(Dot(axis)));
    }

    /// <summary>Applies Rodrigues rotation around a unit axis with a unit sine/cosine pair.</summary>
    internal SceneBillboardVector Rotate(SceneBillboardVector axis, double sine, double cosine)
    {
        return Scale(cosine).Add(axis.Cross(this).Scale(sine)).Add(axis.Scale(axis.Dot(this) * (1 - cosine)));
    }
}
