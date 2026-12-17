using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.MemoryCards;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>PlayStation 2 icon models and scenes, built by the tests.</summary>
public sealed class Ps2IconModelTests
{
    private const int TextureBytes = 128 * 128 * 2;

    /// <summary>Positions, normals, texture coordinates, colors and the animation are read for each shape.</summary>
    [Fact]
    public void AModelWithTwoShapesIsRead()
    {
        var model = Ps2IconModel.TryRead(Icon(2, 3, 7, Plain(0x7C1F)));

        Assert.NotNull(model);
        Assert.Equal(2, model.Shapes.Count);
        Assert.Equal([new Vector3(0, 0.5f, -1), new Vector3(1, 0.5f, -1), new Vector3(2, 0.5f, -1)], model.Shapes[0]);
        Assert.Equal([new Vector3(0, 1.5f, -1), new Vector3(1, 1.5f, -1), new Vector3(2, 1.5f, -1)], model.Shapes[1]);
        Assert.All(model.Normals, static normal => Assert.Equal(new Vector3(0, 0, -1), normal));
        Assert.Equal([new Vector2(0, 0.25f), new Vector2(1, 0.25f), new Vector2(2, 0.25f)], model.TextureCoordinates);
        Assert.All(model.Colors, static color => Assert.Equal(new Vector3(1, 0.5f, 0), color));
        Assert.Equal((60, 0.5f, 3), (model.Animation.Length, model.Animation.Speed, model.Animation.Offset));
        Assert.Equal([0, 1], model.Animation.Tracks.Select(static track => track.Shape));
        Assert.Equal([new Ps2IconKeyFrame(0, 1), new Ps2IconKeyFrame(30, 0)], model.Animation.Tracks[0].Keys);
        Assert.Equal([new Ps2IconKeyFrame(1, 1), new Ps2IconKeyFrame(31, 0)], model.Animation.Tracks[1].Keys);
        Assert.NotNull(model.Texture);
        Assert.Equal((128, 128), (model.Texture.Width, model.Texture.Height));
        Assert.Equal([255, 0, 255, 255], model.Texture.Pixels[..4].ToArray());
    }

    /// <summary>A packed picture holds runs of one texel and runs of different ones, and is opaque either way.</summary>
    [Fact]
    public void APackedPictureIsUnpacked()
    {
        var packed = new List<byte>();
        Add(packed, 2);
        Add(packed, 0x001F);
        Add(packed, 0x10000 - 3);
        Add(packed, 0x03E0);
        Add(packed, 0x7C00);
        Add(packed, 0x8000);
        Add(packed, 128 * 128 - 5);
        Add(packed, 0x7FFF);
        var model = Ps2IconModel.TryRead(Icon(1, 3, 15, WithLength(packed)));

        Assert.NotNull(model?.Texture);
        var pixels = model.Texture.Pixels.Span;
        Assert.Equal([255, 0, 0, 255, 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 0, 0, 255], pixels[..20].ToArray());
        Assert.Equal(-1, pixels[20..].IndexOfAnyExcept((byte)255));
    }

    /// <summary>A packed picture that ends early, runs past its end or claims more than the file holds is left out; the model stays.</summary>
    /// <param name="count">The number of texels the only run claims.</param>
    /// <param name="extraLength">How much longer the picture claims to be than it is.</param>
    [Theory]
    [InlineData(100, 0)]
    [InlineData(128 * 128 + 1, 0)]
    [InlineData(0x10000 - 8, 0)]
    [InlineData(128 * 128, 1)]
    public void ABrokenPictureIsLeftOut(int count, int extraLength)
    {
        var packed = new List<byte>();
        Add(packed, count);
        Add(packed, 0x7FFF);
        var picture = WithLength(packed);
        BinaryPrimitives.WriteInt32LittleEndian(picture, packed.Count + extraLength);
        var model = Ps2IconModel.TryRead(Icon(1, 3, 15, picture));

        Assert.NotNull(model);
        Assert.Null(model.Texture);
    }

    /// <summary>Every cut of the file before its picture is refused, as are counts that cannot be right.</summary>
    [Fact]
    public void WhatIsNotAnIconIsRefused()
    {
        var icon = Icon(2, 3, 7, []);
        for (var length = 0; length < icon.Length; length++)
        {
            Assert.Null(Ps2IconModel.TryRead(icon.AsSpan(0, length)));
        }

        Assert.NotNull(Ps2IconModel.TryRead(icon));
        foreach (var (offset, value) in new[] { (0, 1u), (4, 0u), (4, uint.MaxValue), (16, 0u), (16, 4u), (16, uint.MaxValue) })
        {
            var broken = (byte[])icon.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(broken.AsSpan(offset), value);
            Assert.Null(Ps2IconModel.TryRead(broken));
        }
    }

    /// <summary>The background and the lights of an <c>icon.sys</c> are read.</summary>
    [Fact]
    public void TheSceneIsRead()
    {
        var file = new byte[964];
        "PS2D"u8.CopyTo(file);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(0x0C), 64);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(0x10 + 3 * 16 + 4), 128);
        BinaryPrimitives.WriteSingleLittleEndian(file.AsSpan(0x50 + 16 + 8), -0.5f);
        BinaryPrimitives.WriteSingleLittleEndian(file.AsSpan(0x80 + 2 * 16), 0.75f);
        BinaryPrimitives.WriteSingleLittleEndian(file.AsSpan(0xB0 + 4), 0.25f);
        var scene = Ps2IconScene.TryRead(file);

        Assert.NotNull(scene);
        Assert.Equal(0.5f, scene.BackgroundOpacity);
        Assert.Equal([Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.UnitY], scene.BackgroundCorners);
        Assert.Equal([Vector3.Zero, new Vector3(0, 0, -0.5f), Vector3.Zero], scene.LightDirections);
        Assert.Equal([Vector3.Zero, Vector3.Zero, new Vector3(0.75f, 0, 0)], scene.LightColors);
        Assert.Equal(new Vector3(0, 0.25f, 0), scene.Ambient);
        Assert.Null(Ps2IconScene.TryRead(new byte[964]));
        Assert.Null(Ps2IconScene.TryRead(file.AsSpan(0, 0xBF)));
    }

    /// <summary>Builds an icon whose vertex n lies at x = n; its shape s lies at y = s + 0.5.</summary>
    internal static byte[] Icon(int shapes, int vertices, uint textureKind, byte[] picture)
    {
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write(0x010000);
        writer.Write(shapes);
        writer.Write(textureKind);
        writer.Write(1f);
        writer.Write(vertices);
        for (var vertex = 0; vertex < vertices; vertex++)
        {
            for (var shape = 0; shape < shapes; shape++)
            {
                Shorts(writer, vertex * 4096, shape * 4096 + 2048, -4096, 1024);
            }

            Shorts(writer, 0, 0, -4096, 0);
            Shorts(writer, vertex * 4096, 1024);
            writer.Write([128, 64, 0, 0]);
        }

        writer.Write(1);
        writer.Write(60);
        writer.Write(0.5f);
        writer.Write(3);
        writer.Write(shapes);
        for (var shape = 0; shape < shapes; shape++)
        {
            writer.Write(shape);
            writer.Write(2);
            writer.Write((float)shape);
            writer.Write(1f);
            writer.Write(shape + 30f);
            writer.Write(0f);
        }

        writer.Write(picture);
        return file.ToArray();
    }

    private static void Shorts(BinaryWriter writer, params int[] values)
    {
        foreach (var value in values)
        {
            writer.Write((short)value);
        }
    }

    private static byte[] Plain(ushort texel)
    {
        var picture = new byte[TextureBytes];
        for (var at = 0; at < picture.Length; at += 2)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(picture.AsSpan(at), texel);
        }

        return picture;
    }

    private static void Add(List<byte> data, int value)
    {
        data.Add((byte)value);
        data.Add((byte)(value >> 8));
    }

    private static byte[] WithLength(List<byte> packed)
    {
        var picture = new byte[4 + packed.Count];
        BinaryPrimitives.WriteInt32LittleEndian(picture, packed.Count);
        packed.CopyTo(picture, 4);
        return picture;
    }
}
