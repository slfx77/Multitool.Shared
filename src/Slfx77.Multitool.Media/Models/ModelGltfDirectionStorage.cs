// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Shares the exact nonzero authored-direction storage between GLB preparation and transport certification.</summary>
internal static class ModelGltfDirectionStorage
{
    /// <summary>Normalizes a finite nonzero authored normal using the writer's binary64 length and Float32 storage.</summary>
    /// <param name="value">An authored nonzero direction already validated by the caller.</param>
    /// <returns>The original unit vector or the writer's rounded normalized components.</returns>
    internal static Vector3 Normal(Vector3 value)
    {
        var squared = (double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z;
        if (squared.Equals(1d))
        {
            return value;
        }

        var length = Math.Sqrt(squared);
        return new Vector3((float)(value.X / length), (float)(value.Y / length), (float)(value.Z / length));
    }

    /// <summary>Retains the existing tangent unit tolerance and exact handedness while normalizing other nonzero directions.</summary>
    /// <param name="value">A finite nonzero authored tangent and its exact handedness.</param>
    /// <returns>The Float32 vector actually stored in GLB, without inventing absent directions.</returns>
    internal static Vector4 Tangent(Vector4 value)
    {
        var direction = new Vector3(value.X, value.Y, value.Z);
        return MathF.Abs(direction.LengthSquared() - 1) <= .0001f ? value : new Vector4(Normal(direction), value.W);
    }
}
