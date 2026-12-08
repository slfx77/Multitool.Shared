// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Synthetic palette light scenes for the route's portable and native tests.</summary>
internal static class ScenePaletteLightTestScenes
{
    /// <summary>The environment id.</summary>
    internal const string EnvironmentId = "fixture.environment";

    /// <summary>The fixture rule.</summary>
    internal static SceneMaterialRule Rule { get; } = new("fixture.palette-light", SceneValueProvenance.Assumed);

    /// <summary>A palettized PNG of one index per texel, its decode and digest; palette i = (i, i, i).</summary>
    internal static (byte[] Png, ScenePaletteIndexImage Image, string Digest) Png(int width, int height,
        Func<int, int, int> index)
    {
        var indices = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                indices[y * width + x] = (byte)index(x, y);
            }
        }

        var palette = Enumerable.Range(0, 256).Select(static i => new ScenePaletteEntry((byte)i, (byte)i, (byte)i, 255))
            .ToArray();
        var png = ScenePaletteIndexImage.EncodePng(width, height, indices, palette);
        return (png, ScenePaletteIndexImage.Decode(png), Convert.ToHexStringLower(SHA256.HashData(png)));
    }

    /// <summary>A palette of explicit entries.</summary>
    internal static ScenePalette Palette(IEnumerable<ScenePaletteEntry> entries)
    {
        return new ScenePalette("fixture", ScenePaletteEncoding.Rgb8, "fixture", null, entries,
            new ScenePaletteRule("fixture.rgb8", SceneValueProvenance.Authored));
    }

    /// <summary>An IndexRemap table whose row r maps t to (t + r) mod 256.</summary>
    internal static ScenePaletteLightTable ShiftTable(string id, int rows)
    {
        var bytes = new byte[rows * 256];
        for (var row = 0; row < rows; row++)
        {
            for (var index = 0; index < 256; index++)
            {
                bytes[row * 256 + index] = (byte)((index + row) & 0xFF);
            }
        }

        return new ScenePaletteLightTable(id, ScenePaletteLightTableLayout.IndexRemap,
            new ScenePaletteTable(id, "fixture", "fixture", bytes));
    }

    /// <summary>An environment over a gray palette.</summary>
    internal static ScenePaletteLightEnvironment FixtureEnvironment(IEnumerable<ScenePaletteLightTable> tables,
        IEnumerable<ScenePaletteIndexImage> images, IEnumerable<ScenePaletteLightSet>? sets = null,
        IEnumerable<ScenePaletteLightPlacement>? placements = null, ScenePalette? palette = null,
        ScenePaletteLightDepthScale? depthScale = null)
    {
        var gray = palette ?? Palette(Enumerable.Range(0, 256)
            .Select(static i => new ScenePaletteEntry((byte)i, (byte)i, (byte)i, 255)));
        return new ScenePaletteLightEnvironment(EnvironmentId, Matrix4x4.Identity,
            [new ScenePaletteLightState("default")], tables, [new ScenePaletteLightPalette("gray", gray)], sets,
            placements: placements, images: images, depthScale: depthScale);
    }

    /// <summary>A Constant program whose row is a value.</summary>
    internal static ScenePaletteLightProgram Constant(string digest, ScenePaletteLightValue row, int? rawFrom = null)
    {
        return new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant, [new ScenePaletteLightBaseTerm(row)],
                rawFrom: rawFrom),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
    }

    /// <summary>
    ///     A Placement-frame program: QuadraticFalloff over a placement's registered lights at the mesh-frame position,
    ///     the light value as the row (clamped to 0..63).
    /// </summary>
    internal static ScenePaletteLightProgram Placed(string digest)
    {
        var registration = new ScenePaletteLightInput("lights", ScenePaletteLightInputDomain.PlacementFace,
            SceneAttributeComponentType.Int32, 0, 5);
        var position = new ScenePaletteLightInput("mesh", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Float32, 0, 3);
        var term = ScenePaletteLightTerm.QuadraticFalloff("none", ScenePaletteLightFrame.Placement,
            SceneCompareFunction.LessEqual, ScenePaletteLightAccumulation.SumThenTruncate, registration, position);
        return new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term], minimum: 0, maximum: 63),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
    }

    /// <summary>A unit quad (two triangles) with streams.</summary>
    internal static ScenePrimitive Quad(int material, IEnumerable<SceneAttributeStream>? streams = null,
        bool faces = false)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 1)),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, new Vector2(1, 1)),
            new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector4.One, new Vector2(1, 0)),
            new(new Vector3(-1, 1, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 0))
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        return new ScenePrimitive("quad", vertices, indices, material)
        {
            Attributes = [.. streams ?? []],
            Faces = faces ? new SceneFaceList([3, 3], indices) : null
        };
    }

    /// <summary>An Int32 stream.</summary>
    internal static SceneAttributeStream Ints(string name, SceneAttributeDomain domain, int components,
        params int[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * 4), values[index]);
        }

        return new SceneAttributeStream(name, "fixture." + name, domain, SceneAttributeComponentType.Int32, components,
            values.Length / components, bytes);
    }

    /// <summary>A Float32 Vertex stream of three components per vertex.</summary>
    internal static SceneAttributeStream Positions(string name, params Vector3[] values)
    {
        var bytes = new byte[values.Length * 12];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 12), values[index].X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 12 + 4), values[index].Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 12 + 8), values[index].Z);
        }

        return new SceneAttributeStream(name, "fixture." + name, SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, 3, values.Length, bytes);
    }

    /// <summary>A document of one node drawing one mesh of the given primitives.</summary>
    internal static ModelDocument Document(IReadOnlyList<SceneMaterial> materials, IReadOnlyList<byte[]> images,
        IEnumerable<ScenePrimitive> primitives, SceneNodePresentation? presentation = null)
    {
        return new ModelDocument("fixture", "palette", [new SceneDefinition("main", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0, presentation: presentation)],
            [new SceneMesh("quad", primitives)], materials,
            images.Select(static (png, index) => new SceneImage("image" + index, png)),
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }
}
