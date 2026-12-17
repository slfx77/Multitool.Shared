// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Builds PS1 GPU fixture documents: programs, materials, packet primitives, images and ordering.</summary>
internal static class ScenePs1GpuTestScenes
{
    /// <summary>The fixture's provenance.</summary>
    internal static SceneMaterialRule Rule { get; } = new("fixture.ps1-gpu", SceneValueProvenance.Assumed);

    /// <summary>One corner of a packet primitive.</summary>
    /// <param name="Position">The position.</param>
    /// <param name="TexCoord">The texel address.</param>
    /// <param name="Packet">The packet colour bytes (r, g, b).</param>
    /// <param name="Textured">Whether the corner is textured.</param>
    /// <param name="Gouraud">Whether the corner is Gouraud.</param>
    internal readonly record struct Corner(Vector3 Position, Vector2 TexCoord, (byte R, byte G, byte B) Packet,
        bool Textured, bool Gouraud);

    /// <summary>Creates a program.</summary>
    internal static ScenePs1GpuProgram Program(SceneTextureCoordinateInterpolation texels, bool dither, bool display,
        ScenePs1GpuBlendRate? rate = null)
    {
        return new ScenePs1GpuProgram(Rule, texels, dither, display, rate);
    }

    /// <summary>Creates a double-sided unlit material carrying a program.</summary>
    internal static SceneMaterial Material(string name, ScenePs1GpuProgram program, int? image,
        SceneAlphaMode alphaMode = SceneAlphaMode.Opaque, SceneDrawOrder? drawOrder = null)
    {
        // Derived from the source and its render state as a loader declares it, so the document validates as a scene
        // input's does: the image as the identity BaseColor layer, double-sided, and the alpha mode from the state.
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
        var over = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha),
            new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha));
        SceneTextureLayer[]? layers = image is { } index
            ?
            [
                new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(index, 0),
                    SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One, Vector4.One)
            ]
            : null;
        var state = new SceneRenderState(
            alphaMode == SceneAlphaMode.Blend
                ? new SceneBlendState(over, over)
                : new SceneBlendState(replace, replace, false),
            alphaMode == SceneAlphaMode.Mask
                ? new SceneAlphaTest(SceneCompareFunction.GreaterEqual, 0.5)
                : new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false),
            cull: SceneCullMode.None, drawOrder: drawOrder);
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, layers) { Ps1Gpu = program };
        var material = SceneMaterial.FromSource(name, source, state);
        Assert.Equal(alphaMode, material.AlphaMode);
        Assert.True(material.DoubleSided);
        return material;
    }

    /// <summary>Creates a packet primitive with both PS1 GPU streams.</summary>
    internal static ScenePrimitive Primitive(int material, IReadOnlyList<Corner> corners, int[] indices,
        ScenePs1Ordering? ordering = null, SceneSkinInfluences? skin = null)
    {
        var vertices = corners.Select(static corner =>
            new SceneVertex(corner.Position, Vector3.UnitZ, Vector4.One, corner.TexCoord)).ToArray();
        var packets = corners.SelectMany(static corner => (float[])
            [corner.Packet.R / 255f, corner.Packet.G / 255f, corner.Packet.B / 255f, 1f]).ToArray();
        var flags = corners.SelectMany(static corner => (float[])
            [corner.Textured ? 1f : 0f, corner.Gouraud ? 1f : 0f, 1f]).ToArray();
        return new ScenePrimitive("packets", vertices, indices, material, skinInfluences: skin)
        {
            Attributes =
            [
                Floats("flags", ScenePs1GpuProgram.PrimitiveFlagsSemantic, 3, flags),
                Floats("packet", ScenePs1GpuProgram.PacketColorSemantic, 4, packets)
            ],
            Ps1Ordering = ordering
        };
    }

    /// <summary>Creates a Float32 vertex stream.</summary>
    internal static SceneAttributeStream Floats(string name, string semantic, int components, float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 4), values[index]);
        }

        return new SceneAttributeStream(name, semantic, SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, components, values.Length / components, bytes);
    }

    /// <summary>Encodes an RGBA image of at most 256 colours as an indexed PNG with exact alphas.</summary>
    internal static byte[] Png(int width, int height, Func<int, int, ScenePaletteEntry> texel)
    {
        var palette = new List<ScenePaletteEntry>();
        var indices = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var entry = texel(x, y);
                var index = palette.IndexOf(entry);
                if (index < 0)
                {
                    index = palette.Count;
                    palette.Add(entry);
                }

                indices[y * width + x] = (byte)index;
            }
        }

        return ScenePaletteIndexImage.EncodePng(width, height, indices, palette);
    }

    /// <summary>A byte of a 5-bit value as the PS1 texture decode expands it.</summary>
    internal static byte Expand5(int value)
    {
        return (byte)((value << 3) | (value >> 2));
    }

    /// <summary>Creates a document of one scene whose roots are the nodes no other node lists as a child.</summary>
    internal static ModelDocument Document(IEnumerable<SceneMaterial> materials, IEnumerable<byte[]> images,
        IEnumerable<SceneMesh> meshes, IReadOnlyList<SceneNode> nodes, IEnumerable<SceneSkin>? skins = null)
    {
        var children = nodes.SelectMany(static node => node.Children).ToHashSet();
        return new ModelDocument("fixture", "ps1 gpu",
            [new SceneDefinition("main", Enumerable.Range(0, nodes.Count).Where(node => !children.Contains(node)))],
            nodes, meshes, materials,
            images.Select(static (png, index) => new SceneImage("image" + index, png)),
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest)], skins: skins);
    }

    /// <summary>A quad of two triangles over a pixel rectangle of a target, at one depth, under an identity view.</summary>
    /// <param name="width">The target width.</param>
    /// <param name="height">The target height.</param>
    /// <param name="left">The first column.</param>
    /// <param name="top">The first row.</param>
    /// <param name="right">One past the last column.</param>
    /// <param name="bottom">One past the last row.</param>
    /// <param name="z">The clip depth.</param>
    /// <returns>Corners top-left, top-right, bottom-right, bottom-left, texel addresses 0 to 1.</returns>
    internal static (Vector3 Position, Vector2 TexCoord)[] PixelQuad(int width, int height, int left, int top,
        int right, int bottom, float z)
    {
        float X(int column) => -1f + 2f * column / width;
        float Y(int row) => 1f - 2f * row / height;
        return
        [
            (new Vector3(X(left), Y(top), z), new Vector2(0, 0)),
            (new Vector3(X(right), Y(top), z), new Vector2(1, 0)),
            (new Vector3(X(right), Y(bottom), z), new Vector2(1, 1)),
            (new Vector3(X(left), Y(bottom), z), new Vector2(0, 1))
        ];
    }

    /// <summary>The indices of quads whose corners follow one another.</summary>
    /// <param name="quads">The quad count.</param>
    /// <returns>Two triangles per quad.</returns>
    internal static int[] QuadIndices(int quads)
    {
        return [.. Enumerable.Range(0, quads).SelectMany(static quad => (int[])
            [quad * 4, quad * 4 + 1, quad * 4 + 2, quad * 4, quad * 4 + 2, quad * 4 + 3])];
    }
}
