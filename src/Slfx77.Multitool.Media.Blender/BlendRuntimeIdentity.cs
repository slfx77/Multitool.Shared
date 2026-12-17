// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender version and build a Blender process reported about itself.</summary>
/// <remarks>
///     Any Blender at or above <see cref="BlenderToolDescriptor.MinimumVersion" /> is accepted; the identity is
///     stated in the report, never used to admit a runtime. Processes report bpy.app.version as three integers and
///     bpy.app.build_hash as text of 1 to 64 ASCII letters and digits, or "unknown" when the build reports none.
/// </remarks>
/// <param name="Version">The reported major, minor and patch version.</param>
/// <param name="BuildHash">The reported build hash, or "unknown".</param>
internal sealed record BlendRuntimeIdentity(Version Version, string BuildHash)
{
    /// <summary>The longest build hash text accepted from a process.</summary>
    internal const int MaximumBuildHashLength = 64;

    /// <summary>States the runtime as text, for example "Blender 5.3.0 (build 02f0899d78e3)".</summary>
    /// <returns>The version and build in report wording.</returns>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"Blender {Version.ToString(3)} (build {BuildHash})");
    }

    /// <summary>Whether a reported version is at or above the declared minimum Blender.</summary>
    /// <param name="version">A three-part reported version.</param>
    /// <returns>True for 5.0.0 and every later version.</returns>
    internal static bool IsSupported(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return version >= BlenderToolDescriptor.MinimumVersion;
    }

    /// <summary>Reads a reported [major, minor, patch] array of nonnegative integers.</summary>
    /// <param name="value">The reported JSON value.</param>
    /// <param name="version">The version, when the value has that exact shape.</param>
    /// <returns>Whether the value is exactly three nonnegative Int32 numbers.</returns>
    internal static bool TryReadVersion(JsonElement value, out Version version)
    {
        version = new Version(0, 0, 0);
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            return false;
        }

        var parts = new int[3];
        var index = 0;
        foreach (var part in value.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Number || !part.TryGetInt32(out parts[index]) || parts[index] < 0)
            {
                return false;
            }

            index++;
        }

        version = new Version(parts[0], parts[1], parts[2]);
        return true;
    }

    /// <summary>Whether reported build text has the shape processes write.</summary>
    /// <param name="value">The reported text.</param>
    /// <returns>True for 1 to 64 ASCII letters and digits.</returns>
    internal static bool IsBuildHash(string? value)
    {
        return value is { Length: > 0 and <= MaximumBuildHashLength } &&
               value.All(static character => char.IsAsciiLetterOrDigit(character));
    }

    /// <summary>Reads a process's reported version and build.</summary>
    /// <param name="version">The reported [major, minor, patch] array.</param>
    /// <param name="build">The reported build hash text.</param>
    /// <returns>The identity.</returns>
    /// <exception cref="InvalidDataException">Either value has another shape.</exception>
    internal static BlendRuntimeIdentity Read(JsonElement version, JsonElement build)
    {
        if (!TryReadVersion(version, out var parsed) || build.ValueKind != JsonValueKind.String ||
            build.GetString() is not { } hash || !IsBuildHash(hash))
        {
            throw new InvalidDataException("A Blender process reported a malformed version or build.");
        }

        return new BlendRuntimeIdentity(parsed, hash);
    }
}
