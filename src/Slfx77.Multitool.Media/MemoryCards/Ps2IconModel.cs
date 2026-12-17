using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>The small textured model a PlayStation 2 shows for a save.</summary>
/// <remarks>
///     Every three vertices in a row make one triangle. As stored, x runs to the right, y runs down the screen and a smaller
///     z is nearer to the viewer. Every list has one entry for each vertex.
/// </remarks>
public sealed class Ps2IconModel
{
    private const uint Version = 0x010000;
    private const int HeaderBytes = 20;
    private const int PositionBytes = 8;
    private const int SurfaceBytes = 16;
    private const int AnimationBytes = 20;
    private const uint PackedTexture = 8;
    private const float Unit = 4096f;
    private const float FullColor = 128f;

    private Ps2IconModel(IReadOnlyList<IReadOnlyList<Vector3>> shapes, IReadOnlyList<Vector3> normals,
        IReadOnlyList<Vector2> textureCoordinates, IReadOnlyList<Vector3> colors, Ps2IconAnimation animation,
        DecodedImage? texture)
    {
        Shapes = shapes;
        Normals = normals;
        TextureCoordinates = textureCoordinates;
        Colors = colors;
        Animation = animation;
        Texture = texture;
    }

    /// <summary>Gets the positions of the vertices in each shape the icon moves between. There is at least one shape.</summary>
    public IReadOnlyList<IReadOnlyList<Vector3>> Shapes { get; }

    /// <summary>Gets the normals as stored. Some icons keep them longer than 1.</summary>
    public IReadOnlyList<Vector3> Normals { get; }

    /// <summary>Gets the texture coordinates, with (0, 0) at the picture's first pixel. They may go past 1, where the picture repeats.</summary>
    public IReadOnlyList<Vector2> TextureCoordinates { get; }

    /// <summary>Gets the colors the picture is multiplied by. 1 leaves it as it is.</summary>
    public IReadOnlyList<Vector3> Colors { get; }

    /// <summary>Gets how the icon moves between its shapes.</summary>
    public Ps2IconAnimation Animation { get; }

    /// <summary>Gets the picture on the model, or null when the file holds none that can be read.</summary>
    public DecodedImage? Texture { get; }

    /// <summary>Reads an icon file.</summary>
    /// <param name="file">The whole file.</param>
    /// <returns>The model, or null when the file is not an icon or is cut short before its picture.</returns>
    public static Ps2IconModel? TryRead(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderBytes || BinaryPrimitives.ReadUInt32LittleEndian(file) != Version)
        {
            return null;
        }

        var shapeCount = BinaryPrimitives.ReadUInt32LittleEndian(file[4..]);
        var textureKind = BinaryPrimitives.ReadUInt32LittleEndian(file[8..]);
        var vertexCount = BinaryPrimitives.ReadUInt32LittleEndian(file[16..]);
        var data = file[HeaderBytes..];
        var stride = shapeCount * (ulong)PositionBytes + SurfaceBytes;
        if (shapeCount == 0 || vertexCount == 0 || vertexCount % 3 != 0 || stride > (ulong)data.Length / vertexCount)
        {
            return null;
        }

        var vertices = data[..(int)(stride * vertexCount)];
        data = data[vertices.Length..];
        if (TryReadAnimation(ref data) is not { } animation)
        {
            return null;
        }

        var shapes = new Vector3[shapeCount][];
        for (var shape = 0; shape < shapes.Length; shape++)
        {
            shapes[shape] = Vectors(vertices, (int)stride, shape * PositionBytes);
        }

        var surface = shapes.Length * PositionBytes;
        var (coordinates, colors) = Surfaces(vertices, (int)stride, surface);
        return new Ps2IconModel(shapes, Vectors(vertices, (int)stride, surface), coordinates, colors, animation,
            Ps2IconTexture.TryRead(data, (textureKind & PackedTexture) != 0));
    }

    private static Vector3[] Vectors(ReadOnlySpan<byte> vertices, int stride, int offset)
    {
        var vectors = new Vector3[vertices.Length / stride];
        for (var vertex = 0; vertex < vectors.Length; vertex++)
        {
            var data = vertices[(vertex * stride + offset)..];
            vectors[vertex] = new Vector3(Fixed(data), Fixed(data[2..]), Fixed(data[4..]));
        }

        return vectors;
    }

    // Behind the normal lie the texture coordinates and the color.
    private static (Vector2[] Coordinates, Vector3[] Colors) Surfaces(ReadOnlySpan<byte> vertices, int stride, int offset)
    {
        var coordinates = new Vector2[vertices.Length / stride];
        var colors = new Vector3[coordinates.Length];
        for (var vertex = 0; vertex < coordinates.Length; vertex++)
        {
            var data = vertices[(vertex * stride + offset + PositionBytes)..];
            coordinates[vertex] = new Vector2(Fixed(data), Fixed(data[2..]));
            colors[vertex] = new Vector3(data[4], data[5], data[6]) / FullColor;
        }

        return (coordinates, colors);
    }

    private static Ps2IconAnimation? TryReadAnimation(ref ReadOnlySpan<byte> data)
    {
        if (data.Length < AnimationBytes)
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        var speed = BinaryPrimitives.ReadSingleLittleEndian(data[8..]);
        var offset = BinaryPrimitives.ReadInt32LittleEndian(data[12..]);
        var trackCount = BinaryPrimitives.ReadUInt32LittleEndian(data[16..]);
        data = data[AnimationBytes..];
        if (trackCount > data.Length / 8)
        {
            return null;
        }

        var tracks = new Ps2IconTrack[trackCount];
        for (var track = 0; track < tracks.Length; track++)
        {
            if (data.Length < 8 || BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) is var keyCount && keyCount > (data.Length - 8) / 8)
            {
                return null;
            }

            var keys = new Ps2IconKeyFrame[keyCount];
            for (var key = 0; key < keys.Length; key++)
            {
                var pair = data[(8 + key * 8)..];
                keys[key] = new Ps2IconKeyFrame(BinaryPrimitives.ReadSingleLittleEndian(pair),
                    BinaryPrimitives.ReadSingleLittleEndian(pair[4..]));
            }

            tracks[track] = new Ps2IconTrack(BinaryPrimitives.ReadInt32LittleEndian(data), keys);
            data = data[(8 + keys.Length * 8)..];
        }

        return new Ps2IconAnimation(length, speed, offset, tracks);
    }

    private static float Fixed(ReadOnlySpan<byte> value) => BinaryPrimitives.ReadInt16LittleEndian(value) / Unit;
}
