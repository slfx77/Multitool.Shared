// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     A primitive that names a primary color attribute (<see cref="ScenePrimitive.PrimaryColorAttributeIndex" />)
///     gets that stream, not its legacy vertex colors, in the package color stream, with the declared space and matching
///     rows. The legacy colors of <see cref="BlendTestDocuments.Triangle" /> are all one, so other sample values
///     discriminate.
/// </summary>
public sealed class BlendPrimaryColorTests
{
    /// <summary>
    ///     A point-domain RGB byte stream fills the color stream in vertex order through the point mapping, with
    ///     alpha one, and the manifest names its byte storage, declared space and attribute; the attribute is also kept.
    /// </summary>
    [Fact]
    public async Task PointDomainBytesFillTheColorStreamThroughThePointMapping()
    {
        byte[] points = [10, 20, 30, 40, 50, 60, 70, 80, 90];
        var stream = new SceneAttributeStream("tint", "color", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt8, 3, 3,
            points, true, SceneColorSpace.Srgb, SceneValueProvenance.Authored);
        var primitive = new ScenePrimitive("prim", Triangle(), [0, 1, 2])
        {
            PointIndices = new ScenePointIndices(3, [2, 0, 1]), Attributes = [stream], PrimaryColorAttributeIndex = 0
        };

        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Single(primitive));
        float[] expected =
        [
            70 / 255f, 80 / 255f, 90 / 255f, 1f, 10 / 255f, 20 / 255f, 30 / 255f, 1f, 40 / 255f, 50 / 255f, 60 / 255f,
            1f
        ];
        Assert.Equal(expected, package.Floats(BlendTestPackage.Stream(0, 0, "color")));
        var manifest = package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        Assert.Equal("UnsignedByteNormalized", manifest.GetProperty("colorEncoding").GetString());
        Assert.Equal("Srgb", manifest.GetProperty("colorSpace").GetString());
        Assert.Equal("Authored", manifest.GetProperty("colorSpaceProvenance").GetString());
        Assert.Equal(0, manifest.GetProperty("primaryColorAttribute").GetInt32());
        Assert.True(package.Has(BlendTestPackage.Stream(0, 0, "attr_0000")));
    }

    /// <summary>Without a primary attribute the color stream still holds the legacy vertex colors (the control).</summary>
    [Fact]
    public async Task WithoutAPrimaryAttributeTheLegacyColorsRemain()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Single());
        Assert.Equal(Enumerable.Repeat(1f, 12), package.Floats(BlendTestPackage.Stream(0, 0, "color")));
        var manifest = package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        Assert.Equal("Unknown", manifest.GetProperty("colorSpace").GetString());
        Assert.False(manifest.TryGetProperty("primaryColorAttribute", out var index) &&
                     index.ValueKind != JsonValueKind.Null);
    }

    /// <summary>Ordinary jobs read all UVs, tangents and topology from the source and keep the projected color.</summary>
    [Fact]
    public async Task WorkerReadsOriginalGeometryAndKeepsTheProjectedColorStream()
    {
        var vertices = Triangle();
        var color = new SceneAttributeStream("tint", "color", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt8, 3, 3, [10, 20, 30, 40, 50, 60, 70, 80, 90], true,
            SceneColorSpace.Srgb, SceneValueProvenance.Authored);
        var primitive = new ScenePrimitive("prim", vertices, [0, 1, 2],
            tangents: new SceneTangents([new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, 1)]),
            additionalTextureCoordinates: [new SceneTextureCoordinates(vertices.Select(vertex => 2 * vertex.TexCoord)),
                new SceneTextureCoordinates(vertices.Select(vertex => -vertex.TexCoord))])
        {
            Faces = new SceneFaceList([3], [2, 0, 1]), PointIndices = new ScenePointIndices(3, [2, 0, 1]),
            Attributes = [color], PrimaryColorAttributeIndex = 0
        };
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var plan = Plan(Single(primitive));
        using var legacy = await BlendTestPackage.WriteAsync(plan, Path.Combine(tree.OutputDirectory, "diagnostic.zip"));
        var request = BlenderPackageRequest.FromPreparedPlan(plan, plan.Recipe, plan.Fidelity, true, token);
        var path = Path.Combine(tree.OutputDirectory, "worker.zip");
        await BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token);
        using var worker = new BlendTestPackage(path);

        const string source = "source/model-document.json";
        Assert.Equal(legacy.Read(source), worker.Read(source));
        Assert.False(legacy.Root.TryGetProperty("readDocumentGeometry", out _));
        var manifest = worker.Root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        foreach (var name in new[] { "position", "normal", "uv0", "uv1", "uv2", "tangent", "indices",
                     "faces.sizes", "faces.corners", "points" })
        {
            var member = BlendTestPackage.Stream(0, 0, name);
            Assert.True(legacy.Has(member), name);
            Assert.False(worker.Has(member), name);
        }
        Assert.False(manifest.TryGetProperty("faces", out _));
        Assert.False(manifest.TryGetProperty("points", out _));
        Assert.Empty(manifest.GetProperty("uv").EnumerateArray());
        Assert.False(manifest.TryGetProperty("tangent", out _));
        Assert.Equal(BlendTestPackage.Stream(0, 0, "color"), manifest.GetProperty("color").GetProperty("path").GetString());
        foreach (var name in new[] { "color", "attr_0000" })
        {
            var member = BlendTestPackage.Stream(0, 0, name);
            Assert.Equal(legacy.Read(member), worker.Read(member));
        }
    }

    /// <summary>Signed and wide integers normalize by the glTF rules and are written as float storage.</summary>
    [Fact]
    public async Task SignedSixteenBitSamplesNormalizeToFloatStorage()
    {
        var stream = Stream(SceneAttributeComponentType.Int16, SceneColorSpace.Linear,
            -32768, -32767, 0, 32767, 16384, 0, 0, 32767, 0, 32767, 0, 32767);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Single(Primary(stream)));
        float[] expected = [-1f, -1f, 0f, 1f, (float)(16384 / 32767d), 0f, 0f, 1f, 0f, 1f, 0f, 1f];
        Assert.Equal(expected, package.Floats(BlendTestPackage.Stream(0, 0, "color")));
        Assert.Equal("FloatingPoint",
            package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("colorEncoding")
                .GetString());
    }

    /// <summary>Storage and shading rows follow the component type and the declared space.</summary>
    /// <param name="type">The component type.</param>
    /// <param name="space">The declared color space.</param>
    /// <param name="storage">The expected storage outcome.</param>
    /// <param name="storageReason">The expected storage reason.</param>
    /// <param name="shading">The expected shading outcome.</param>
    /// <param name="shadingReason">The expected shading reason.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.UInt8, SceneColorSpace.Srgb, ModelFidelityOutcome.Exact, "color-byte",
        ModelFidelityOutcome.Exact, "color-shading-graph")]
    [InlineData(SceneAttributeComponentType.Float32, SceneColorSpace.Linear, ModelFidelityOutcome.Exact, "color-float",
        ModelFidelityOutcome.Exact, "color-shading-graph")]
    [InlineData(SceneAttributeComponentType.UInt16, SceneColorSpace.Linear, ModelFidelityOutcome.Converted,
        "color-encoding", ModelFidelityOutcome.Exact, "color-shading-graph")]
    [InlineData(SceneAttributeComponentType.UInt32, SceneColorSpace.Srgb, ModelFidelityOutcome.Approximated,
        "color-encoding", ModelFidelityOutcome.Exact, "color-shading-graph")]
    [InlineData(SceneAttributeComponentType.UInt8, SceneColorSpace.Unknown, ModelFidelityOutcome.Exact, "color-byte",
        ModelFidelityOutcome.Degraded, "color-space-unknown")]
    internal void RowsFollowTheTypeAndTheDeclaredSpace(SceneAttributeComponentType type, SceneColorSpace space,
        ModelFidelityOutcome storage, string storageReason, ModelFidelityOutcome shading, string shadingReason)
    {
        var values = Enumerable.Repeat(type == SceneAttributeComponentType.Float32 ? 0.5 : 1d, 12).ToArray();
        var plan = Plan(Single(Primary(Stream(type, space, values))));
        var storageRow = Row(plan, SceneElementKind.Primitive, "color/storage");
        Assert.Equal(storage, storageRow.Outcome);
        Assert.Equal(storageReason, storageRow.ReasonCode);
        Assert.StartsWith("Primary color attribute 0", storageRow.Description, StringComparison.Ordinal);
        if (storage == ModelFidelityOutcome.Approximated)
        {
            Assert.True(storageRow.Bounds!.IsWithinLimit);
        }

        var shadingRow = Row(plan, SceneElementKind.Primitive, "color/shading");
        Assert.Equal(shading, shadingRow.Outcome);
        Assert.Equal(shadingReason, shadingRow.ReasonCode);
    }

    /// <summary>
    ///     A negative sRGB sample is reported because the sRGB curve group clamps it; the same values declared
    ///     linear multiply directly and are exact, so the row is caused by the space and not by the values alone.
    /// </summary>
    [Fact]
    public void NegativeSrgbSamplesAreReportedButLinearOnesAreNot()
    {
        double[] values = [127, 127, 127, 127, 127, -64, 127, 127, 127, 127, 127, 127];
        var srgb = Row(Plan(Single(Primary(Stream(SceneAttributeComponentType.Int8, SceneColorSpace.Srgb, values)))),
            SceneElementKind.Primitive, "color/shading");
        Assert.Equal(ModelFidelityOutcome.Degraded, srgb.Outcome);
        Assert.Equal(BlendReasonCodes.ColorShadingClamped, srgb.ReasonCode);
        Assert.Contains("vertex 1", srgb.Description, StringComparison.Ordinal);

        var linear =
            Row(Plan(Single(Primary(Stream(SceneAttributeComponentType.Int8, SceneColorSpace.Linear, values)))),
                SceneElementKind.Primitive, "color/shading");
        Assert.Equal(ModelFidelityOutcome.Exact, linear.Outcome);
    }

    /// <summary>Without a primary attribute the legacy rows are unchanged (the control for the row theory).</summary>
    [Fact]
    public void LegacyColorsKeepTheirRows()
    {
        var plan = Plan(Single());
        var storage = Row(plan, SceneElementKind.Primitive, "color/storage");
        Assert.StartsWith("Floating-point vertex colors", storage.Description, StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Exact, Row(plan, SceneElementKind.Primitive, "color/shading").Outcome);
    }

    /// <summary>The triangle with its only attribute named as the primary color.</summary>
    /// <param name="stream">A vertex-domain stream of three tuples.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Primary(SceneAttributeStream stream)
    {
        return new ScenePrimitive("prim", Triangle(), [0, 1, 2])
            { Attributes = [stream], PrimaryColorAttributeIndex = 0 };
    }

    /// <summary>A vertex-domain RGBA stream of three tuples; integer types are normalized.</summary>
    /// <param name="type">The component type.</param>
    /// <param name="space">The declared color space.</param>
    /// <param name="values">Twelve raw component values, as stored integers or float samples.</param>
    /// <returns>The stream.</returns>
    private static SceneAttributeStream Stream(SceneAttributeComponentType type, SceneColorSpace space,
        params double[] values)
    {
        var size = type switch
        {
            SceneAttributeComponentType.UInt8 or SceneAttributeComponentType.Int8 => 1,
            SceneAttributeComponentType.UInt16 or SceneAttributeComponentType.Int16 => 2,
            _ => 4
        };
        var data = new byte[values.Length * size];
        for (var index = 0; index < values.Length; index++)
        {
            var span = data.AsSpan(index * size, size);
            switch (type)
            {
                case SceneAttributeComponentType.UInt8: span[0] = (byte)values[index]; break;
                case SceneAttributeComponentType.Int8: span[0] = unchecked((byte)(sbyte)values[index]); break;
                case SceneAttributeComponentType.UInt16:
                    BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)values[index]); break;
                case SceneAttributeComponentType.Int16:
                    BinaryPrimitives.WriteInt16LittleEndian(span, (short)values[index]); break;
                case SceneAttributeComponentType.UInt32:
                    BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)values[index]); break;
                default: BinaryPrimitives.WriteSingleLittleEndian(span, (float)values[index]); break;
            }
        }

        return new SceneAttributeStream("tint", "color", SceneAttributeDomain.Vertex, type, 4, 3, data,
            type != SceneAttributeComponentType.Float32, space,
            space == SceneColorSpace.Unknown ? SceneValueProvenance.Unknown : SceneValueProvenance.Authored);
    }
}
