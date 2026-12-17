using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>The background and lights an <c>icon.sys</c> asks for around its icon.</summary>
/// <param name="BackgroundOpacity">How strongly the background covers what is behind it, from 0 to 1.</param>
/// <param name="BackgroundCorners">The background's colors at the upper left, upper right, lower left and lower right, from 0 to 1.</param>
/// <param name="LightDirections">The directions of the three lights, as stored. They need not have the length 1.</param>
/// <param name="LightColors">The colors of the three lights.</param>
/// <param name="Ambient">The light that reaches every side.</param>
public sealed record Ps2IconScene(float BackgroundOpacity, IReadOnlyList<Vector3> BackgroundCorners,
    IReadOnlyList<Vector3> LightDirections, IReadOnlyList<Vector3> LightColors, Vector3 Ambient)
{
    private const int OpacityOffset = 0x0C;
    private const int CornersOffset = 0x10;
    private const int DirectionsOffset = 0x50;
    private const int ColorsOffset = 0x80;
    private const int AmbientOffset = 0xB0;
    private const int RowBytes = 16;

    // The console counts 128 as full.
    private const float Full = 128f;

    /// <summary>Reads the scene from an <c>icon.sys</c> file.</summary>
    /// <param name="file">The whole file.</param>
    /// <returns>The scene, or null when the file is not an <c>icon.sys</c>.</returns>
    public static Ps2IconScene? TryRead(ReadOnlySpan<byte> file)
    {
        if (file.Length < AmbientOffset + RowBytes || !file.StartsWith("PS2D"u8))
        {
            return null;
        }

        var corners = new Vector3[4];
        for (var corner = 0; corner < corners.Length; corner++)
        {
            var row = file[(CornersOffset + corner * RowBytes)..];
            corners[corner] = new Vector3(Part(row), Part(row[4..]), Part(row[8..]));
        }

        return new Ps2IconScene(Part(file[OpacityOffset..]), corners, Rows(file[DirectionsOffset..], 3),
            Rows(file[ColorsOffset..], 3), Row(file[AmbientOffset..]));
    }

    private static float Part(ReadOnlySpan<byte> value) =>
        Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(value) / Full, 1f);

    private static Vector3[] Rows(ReadOnlySpan<byte> data, int count)
    {
        var rows = new Vector3[count];
        for (var row = 0; row < count; row++)
        {
            rows[row] = Row(data[(row * RowBytes)..]);
        }

        return rows;
    }

    private static Vector3 Row(ReadOnlySpan<byte> data) => new(BinaryPrimitives.ReadSingleLittleEndian(data),
        BinaryPrimitives.ReadSingleLittleEndian(data[4..]), BinaryPrimitives.ReadSingleLittleEndian(data[8..]));
}
