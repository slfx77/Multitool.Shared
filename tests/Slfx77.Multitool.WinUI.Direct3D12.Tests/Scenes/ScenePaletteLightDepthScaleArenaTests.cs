// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Pins how the palette light arena carries an environment's optional depth scale (header word 12) and its art
///     map, the words ScenePaletteLight.hlsl reads: none at all without a scale, so every other environment's arena is
///     the one it was before the scale existed.
/// </summary>
public sealed class ScenePaletteLightDepthScaleArenaTests
{
    // The plain fixture's arena and environment digest measured under the code before the depth scale existed
    // (Multitool.Shared decfa7f3, where the four changed files are byte-identical to a8606ded), 2026-11-21, by a
    // throwaway test that built this same document and environment there.
    private const int PlainArenaLength = 3980;
    private const string PlainArenaSha256 = "2825a4612c695bb21155085126071e368c4fa83ecf32cae46b1b83b98b4d4240";
    private const string PlainEnvironmentDigest = "df7c22dbbbfa972693f30e827a20657f76b5323f74772d1c1336bf72f954ca4b";

    /// <summary>
    ///     Without a depth scale the arena is byte for byte the one the code before the scale wrote (its length and
    ///     SHA-256 measured there), as is the environment's digest; header words 12 to 15 are 0, and the image's info
    ///     word 3 is 0. Controls that must fail: any word or section written without a scale changes the pinned
    ///     SHA-256, and an image marked art-mapped without an art map changes word 3.
    /// </summary>
    [Fact]
    public void WithoutADepthScaleTheArenaIsTheOneMeasuredBeforeTheScale()
    {
        var (png, image, digest) = Png(2, 2, static (x, y) => x + y);
        var environment = FixtureEnvironment([ShiftTable("shift", 4)], [image]);

        var data = Build(png, digest, environment);

        Assert.Equal(PlainEnvironmentDigest, environment.Digest);
        Assert.Equal(PlainArenaLength, data.Bytes.Length);
        Assert.Equal(PlainArenaSha256, Convert.ToHexStringLower(SHA256.HashData(data.Bytes)));
        Assert.Equal((0u, 0u, 0u, 0u),
            (Word(data.Bytes, 12), Word(data.Bytes, 13), Word(data.Bytes, 14), Word(data.Bytes, 15)));
        Assert.Equal(0u, ImageInfoWord3(data));
        Assert.Equal(data.Bytes, Build(png, digest, Environment(image, null)).Bytes);
    }

    /// <summary>
    ///     With a depth scale, word 12 points at its 14 words in its order and a flag word 0, and the arena grows by
    ///     exactly those 15 words. With an art map the flag is 1, the 14 art words end the block, and the
    ///     art-mapped image's info word 3 is 1.
    /// </summary>
    [Fact]
    public void WithADepthScaleWord12PointsAtItsWordsAndTheArtMapEndsTheBlock()
    {
        var (png, image, digest) = Png(2, 2, static (x, y) => x + y);
        var scale = Scale();
        var mapped = scale.WithArtMap(new ScenePaletteLightArtMap(digest, 88f, 78f, -36f, 1f, 58f, 41f, 1f, 86f,
            0.5f, -0.5f, 1f, 90f, 176f, 156f));

        var plain = Build(png, digest, Environment(image, null));
        var scaled = Build(png, digest, Environment(image, scale));
        var withMap = Build(png, digest, Environment(image, mapped));

        var at = (int)Word(scaled.Bytes, 12) / 4;
        Assert.NotEqual(0, at);
        Assert.Equal(scale.Words(), Floats(scaled.Bytes, at, ScenePaletteLightDepthScale.WordCount));
        Assert.Equal(0u, Word(scaled.Bytes, at + ScenePaletteLightDepthScale.WordCount));
        Assert.Equal(4 * (ScenePaletteLightDepthScale.WordCount + 1), scaled.Bytes.Length - plain.Bytes.Length);
        Assert.Equal(0u, ImageInfoWord3(scaled));

        var mapAt = (int)Word(withMap.Bytes, 12) / 4;
        var artAt = mapAt + ScenePaletteLightDepthScale.WordCount + 1;
        Assert.Equal(1u, Word(withMap.Bytes, artAt - 1));
        Assert.Equal(mapped.ArtMap!.Words(), Floats(withMap.Bytes, artAt, ScenePaletteLightArtMap.WordCount));
        Assert.Equal(new[] { 176f, 156f }, Floats(withMap.Bytes, mapAt + 27, 2));
        Assert.Equal(4 * ScenePaletteLightArtMap.WordCount, withMap.Bytes.Length - scaled.Bytes.Length);
        Assert.Equal(1u, ImageInfoWord3(withMap));
    }

    private static ScenePaletteLightGpuData Build(byte[] png, string digest, ScenePaletteLightEnvironment environment)
    {
        var program = Constant(digest, ScenePaletteLightValue.FromLiteral(1));
        var material = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program, true);
        var document = Document([material], [png], [Quad(0)]);
        return ScenePaletteLightGpuData.Build(document, environment, [0], [(0, 0)], [],
            TestContext.Current.CancellationToken);
    }

    /// <summary>Word 3 of the image info record that material 0 reads (its record's word 4 holds the offset).</summary>
    private static uint ImageInfoWord3(ScenePaletteLightGpuData data)
    {
        var material = (int)data.MaterialOffsets[0] / 4;
        var info = (int)Word(data.Bytes, material + 4) / 4;
        return Word(data.Bytes, info + 3);
    }

    private static ScenePaletteLightEnvironment Environment(ScenePaletteIndexImage image,
        ScenePaletteLightDepthScale? depthScale)
    {
        var gray = Palette(Enumerable.Range(0, 256)
            .Select(static i => new ScenePaletteEntry((byte)i, (byte)i, (byte)i, 255)));
        return new ScenePaletteLightEnvironment(EnvironmentId, Matrix4x4.Identity,
            [new ScenePaletteLightState("default")], [ShiftTable("shift", 4)],
            [new ScenePaletteLightPalette("gray", gray)], images: [image], depthScale: depthScale);
    }

    private static ScenePaletteLightDepthScale Scale()
    {
        return new ScenePaletteLightDepthScale(1f, 300f, 25f, 2f, 0.002f, 2f, 0.002f, 500f, 10f, 3f, -4f,
            Vector3.UnitY, "fixture.depth-scale");
    }

    private static uint Word(byte[] arena, int index)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(arena.AsSpan(4 * index));
    }

    private static float[] Floats(byte[] arena, int index, int count)
    {
        var values = new float[count];
        for (var k = 0; k < count; k++)
        {
            values[k] = BitConverter.UInt32BitsToSingle(Word(arena, index + k));
        }

        return values;
    }
}
