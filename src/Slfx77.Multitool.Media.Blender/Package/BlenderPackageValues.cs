// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Converts shared contract values into the manifest's plain arrays, member names and invariant paths.</summary>
internal static class BlenderPackageValues
{
    /// <summary>The manifest name of a float32 scalar stream component.</summary>
    internal const string Float32Name = "Float32";

    /// <summary>The manifest name of an int32 scalar stream component.</summary>
    internal const string Int32Name = "Int32";

    /// <summary>Returns (x, y).</summary>
    internal static float[] ToArray(Vector2 value)
    {
        return [value.X, value.Y];
    }

    /// <summary>Returns (x, y, z).</summary>
    internal static float[] ToArray(Vector3 value)
    {
        return [value.X, value.Y, value.Z];
    }

    /// <summary>Returns (x, y, z, w).</summary>
    internal static float[] ToArray(Vector4 value)
    {
        return [value.X, value.Y, value.Z, value.W];
    }

    /// <summary>Returns the quaternion as (x, y, z, w).</summary>
    internal static float[] ToArray(Quaternion value)
    {
        return [value.X, value.Y, value.Z, value.W];
    }

    /// <summary>Returns the sixteen row-major values of a row-vector matrix (translation in elements 12–14).</summary>
    internal static float[] ToArray(Matrix4x4 value)
    {
        return
        [
            value.M11, value.M12, value.M13, value.M14,
            value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34,
            value.M41, value.M42, value.M43, value.M44
        ];
    }

    /// <summary>Returns (x, y, z) or null.</summary>
    internal static float[]? ToOptionalArray(Vector3? value)
    {
        return value is { } vector ? ToArray(vector) : null;
    }

    /// <summary>Returns the enum member name, refusing an undefined value instead of emitting its number.</summary>
    /// <typeparam name="TEnum">The shared contract enum.</typeparam>
    /// <param name="value">The stored value.</param>
    /// <returns>The invariant member name.</returns>
    /// <exception cref="InvalidDataException">The value is not a defined member.</exception>
    internal static string Name<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new InvalidDataException($"The value {value} is not a defined {typeof(TEnum).Name} member.");
        }

        return value.ToString();
    }

    /// <summary>Returns the enum member name of an optional value, or null.</summary>
    /// <typeparam name="TEnum">The shared contract enum.</typeparam>
    /// <param name="value">The optional stored value.</param>
    /// <returns>The invariant member name, or null.</returns>
    internal static string? OptionalName<TEnum>(TEnum? value) where TEnum : struct, Enum
    {
        return value is { } defined ? Name(defined) : null;
    }

    /// <summary>Formats an index as four or more decimal digits with invariant culture.</summary>
    internal static string Index4(int value)
    {
        return value.ToString("D4", CultureInfo.InvariantCulture);
    }

    /// <summary>Formats an integer with invariant culture.</summary>
    internal static string Invariant(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Builds the entry path of one primitive stream.</summary>
    /// <param name="meshIndex">The document mesh index.</param>
    /// <param name="primitiveIndex">The primitive index within the mesh.</param>
    /// <param name="name">The stream name, such as <c>position</c>, <c>uv1</c> or <c>morph_0002.deltas</c>.</param>
    /// <returns><c>streams/mesh_MMMM_prim_PPPP.&lt;name&gt;.bin</c>.</returns>
    internal static string StreamPath(int meshIndex, int primitiveIndex, string name)
    {
        return "streams/mesh_" + Index4(meshIndex) + "_prim_" + Index4(primitiveIndex) + "." + name + ".bin";
    }

    /// <summary>Throws the shared fail-closed exception with a package-specific message.</summary>
    /// <param name="message">What the document violated.</param>
    /// <exception cref="InvalidDataException">Always.</exception>
    internal static void Fail(string message)
    {
        throw new InvalidDataException(message);
    }
}
