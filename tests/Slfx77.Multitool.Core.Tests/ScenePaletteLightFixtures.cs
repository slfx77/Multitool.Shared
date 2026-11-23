// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Synthetic palette light documents, tables and environments shared by the palette light tests.</summary>
internal static class ScenePaletteLightFixtures
{
    /// <summary>The environment id every fixture program names.</summary>
    internal const string EnvironmentId = "fixture.environment";

    /// <summary>A rule naming the fixture mapping.</summary>
    internal static SceneMaterialRule Rule { get; } = new("fixture.palette-light", SceneValueProvenance.Assumed);

    /// <summary>A 256-entry gray palette, entry i = (i, i, i).</summary>
    /// <returns>The palette.</returns>
    internal static ScenePalette GrayPalette()
    {
        return Palette(Enumerable.Range(0, 256)
            .Select(static i => new ScenePaletteEntry((byte)i, (byte)i, (byte)i, 255)));
    }

    /// <summary>A palette of explicit entries.</summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The palette.</returns>
    internal static ScenePalette Palette(IEnumerable<ScenePaletteEntry> entries)
    {
        return new ScenePalette("fixture", ScenePaletteEncoding.Rgb8, "fixture", null, entries,
            new ScenePaletteRule("fixture.rgb8", SceneValueProvenance.Authored));
    }

    /// <summary>A table of explicit bytes.</summary>
    /// <param name="id">The id.</param>
    /// <param name="layout">The layout.</param>
    /// <param name="bytes">The bytes.</param>
    /// <param name="columns">ColorCodes columns.</param>
    /// <param name="shift">ColorCodes column shift.</param>
    /// <param name="format">ColorCodes format.</param>
    /// <returns>The table.</returns>
    internal static ScenePaletteLightTable Table(string id, ScenePaletteLightTableLayout layout, byte[] bytes,
        int columns = 256, int shift = 0, ScenePaletteLightCodeFormat format = ScenePaletteLightCodeFormat.X555)
    {
        return new ScenePaletteLightTable(id, layout, new ScenePaletteTable(id, "fixture", "fixture", bytes), columns,
            shift, format);
    }

    /// <summary>An IndexRemap table whose row r maps index t to (t + r) mod 256.</summary>
    /// <param name="id">The id.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The table.</returns>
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

        return Table(id, ScenePaletteLightTableLayout.IndexRemap, bytes);
    }

    /// <summary>A palettized PNG and its decoded image.</summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="index">The index at (x, y).</param>
    /// <param name="transparent">The transparent index, or null.</param>
    /// <returns>The PNG bytes, its decode and its digest.</returns>
    internal static (byte[] Png, ScenePaletteIndexImage Image, string Digest) Png(int width, int height,
        Func<int, int, int> index, int? transparent = null)
    {
        var indices = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                indices[y * width + x] = (byte)index(x, y);
            }
        }

        var palette = Enumerable.Range(0, 256)
            .Select(i => new ScenePaletteEntry((byte)i, (byte)i, (byte)i, (byte)(i == transparent ? 0 : 255)))
            .ToArray();
        var png = ScenePaletteIndexImage.EncodePng(width, height, indices, palette);
        return (png, ScenePaletteIndexImage.Decode(png), Convert.ToHexStringLower(SHA256.HashData(png)));
    }

    /// <summary>An environment with one default state and optional extras.</summary>
    /// <param name="tables">The tables.</param>
    /// <param name="sets">The light sets.</param>
    /// <param name="images">The images.</param>
    /// <param name="scalars">The default scalars.</param>
    /// <param name="states">The states; null for one default state.</param>
    /// <param name="selector">The selector.</param>
    /// <param name="placements">The placements.</param>
    /// <param name="engineFromWorld">The engine mapping; null for identity.</param>
    /// <returns>The environment.</returns>
    internal static ScenePaletteLightEnvironment FixtureEnvironment(IEnumerable<ScenePaletteLightTable>? tables = null,
        IEnumerable<ScenePaletteLightSet>? sets = null, IEnumerable<ScenePaletteIndexImage>? images = null,
        IReadOnlyDictionary<string, long>? scalars = null, IEnumerable<ScenePaletteLightState>? states = null,
        ScenePaletteLightStateSelector? selector = null, IEnumerable<ScenePaletteLightPlacement>? placements = null,
        Matrix4x4? engineFromWorld = null)
    {
        return new ScenePaletteLightEnvironment(EnvironmentId, engineFromWorld ?? Matrix4x4.Identity,
            states ?? [new ScenePaletteLightState("default")], tables,
            [new ScenePaletteLightPalette("gray", GrayPalette())], sets, scalars, selector, placements, images);
    }

    /// <summary>A Constant program reading one literal or value as its row.</summary>
    /// <param name="digest">The base image digest.</param>
    /// <param name="row">The row value.</param>
    /// <param name="table">The row table id, or null.</param>
    /// <param name="rawFrom">The raw-from row, or null.</param>
    /// <param name="post">The post, or null.</param>
    /// <param name="transparent">The transparent index, or null.</param>
    /// <returns>The program.</returns>
    internal static ScenePaletteLightProgram ConstantProgram(string digest, ScenePaletteLightValue row,
        string? table = "shift", int? rawFrom = null, ScenePaletteLightPost? post = null, int? transparent = null)
    {
        return new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant, [new ScenePaletteLightBaseTerm(row)],
                rawFrom: rawFrom),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), table, post, transparent);
    }

    /// <summary>A one-material document drawing a quad of two triangles with optional streams.</summary>
    /// <param name="png">The base PNG.</param>
    /// <param name="program">The program.</param>
    /// <param name="attributes">Streams on the quad.</param>
    /// <param name="faces">Whether the quad carries its triangle face list.</param>
    /// <returns>The document.</returns>
    internal static ModelDocument Document(byte[] png, ScenePaletteLightProgram program,
        IEnumerable<SceneAttributeStream>? attributes = null, bool faces = false)
    {
        return Document(png, ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program),
            attributes, faces);
    }

    /// <summary>A one-material document of a given material drawing a quad of two triangles with optional streams.</summary>
    /// <param name="png">The base PNG.</param>
    /// <param name="material">The material.</param>
    /// <param name="attributes">Streams on the quad.</param>
    /// <param name="faces">Whether the quad carries its triangle face list.</param>
    /// <returns>The document.</returns>
    internal static ModelDocument Document(byte[] png, SceneMaterial material,
        IEnumerable<SceneAttributeStream>? attributes = null, bool faces = false)
    {
        return new ModelDocument("fixture", "palette", [new SceneDefinition("main", [0])],
            [new SceneNode("quad", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("quad", [Quad(attributes, faces)])], [material], [new SceneImage("base", png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>A unit quad of two counterclockwise triangles at z = 0.</summary>
    /// <param name="attributes">Streams on the quad.</param>
    /// <param name="faces">Whether the quad carries its triangle face list.</param>
    /// <returns>The primitive.</returns>
    internal static ScenePrimitive Quad(IEnumerable<SceneAttributeStream>? attributes = null, bool faces = false)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(0, 0, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 1)),
            new(new Vector3(1, 0, 0), Vector3.UnitZ, Vector4.One, new Vector2(1, 1)),
            new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector4.One, new Vector2(1, 0)),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 0))
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        return new ScenePrimitive("quad", vertices, indices, 0)
        {
            Attributes = [.. attributes ?? []],
            Faces = faces ? new SceneFaceList([3, 3], indices) : null
        };
    }

    /// <summary>An Int32 stream.</summary>
    /// <param name="name">The name.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="components">Components per tuple.</param>
    /// <param name="values">The values, tuple-major.</param>
    /// <returns>The stream.</returns>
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

    /// <summary>A point reading inputs from a dictionary of (name, absolute component) values.</summary>
    /// <param name="position">The engine position.</param>
    /// <param name="eye">The engine eye.</param>
    /// <param name="depth">The view depth.</param>
    /// <param name="values">The input values.</param>
    /// <param name="placement">The placement.</param>
    /// <returns>The point.</returns>
    internal static ScenePaletteLightPoint Point(Vector3 position, Vector3 eye = default, float depth = 0,
        IReadOnlyDictionary<(string, int), double>? values = null, ScenePaletteLightPlacement? placement = null)
    {
        return new ScenePaletteLightPoint(position, depth, eye,
            (input, component) => values is not null && values.TryGetValue((input.Name, component), out var value)
                ? value
                : 0, placement);
    }
}
