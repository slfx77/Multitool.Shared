// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Protects exact typed package numbers across JSON readers without rewriting source metadata.</summary>
public sealed class BlenderPackageNumberTests
{
    private static readonly int[] Joint = [0];
    private static readonly Matrix4x4[] Bind = [Matrix4x4.Identity];

    private static readonly double[] Doubles =
    [
        0, BitConverter.Int64BitsToDouble(long.MinValue),
        Math.ScaleB(1d, -25), -Math.ScaleB(1d, -25), double.MaxValue, -double.MaxValue,
        double.Epsilon, -double.Epsilon, Math.ScaleB(1d, -1022), Math.BitDecrement(1d)
    ];

    private static readonly float[] Singles =
    [
        0, BitConverter.Int32BitsToSingle(int.MinValue),
        MathF.ScaleB(1f, -25), -MathF.ScaleB(1f, -25), float.MaxValue, -float.MaxValue,
        float.Epsilon, -float.Epsilon, MathF.ScaleB(1f, -126), MathF.BitDecrement(1f)
    ];

    /// <summary>The real generated manifest context preserves singleton conditions, typed singles and verbatim JSON.</summary>
    [Fact]
    public void ManifestRetainsExactSingletonBoundsAndSignedZero()
    {
        const string raw = "{\"unchanged\":2.980232238769531E-08,\"zero\":-0.0}";
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity;
        matrix.M12 = MathF.ScaleB(1f, -25);
        matrix.M21 = BitConverter.Int32BitsToSingle(int.MinValue);
        var source = new ModelDocument("test", "numbers", [new SceneDefinition("scene", Joint)],
            [new SceneNode("joint", matrix)], [], skins: [new SceneSkin("skin", Joint, Bind)], extrasJson: raw);
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        var bounds = BlendArmatureStaticBounds.Create(source, 0, 1, [envelope], [envelope], token);
        var manifest = BlenderPackageWriter.BuildManifest(new BlenderPackageRequest(source,
            BlendTestWriter.Options(), new ModelFidelityReport([], token), []), token);
        manifest = manifest with { Skins = [manifest.Skins[0] with { StaticBounds = bounds }] };
        var json = JsonSerializer.SerializeToElement(manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var recipe = json.GetProperty("skins")[0].GetProperty("staticBounds");
        var minimum = recipe.GetProperty("restMinimum")[0];
        var maximum = recipe.GetProperty("restMaximum")[0];
        Assert.Equal("2.9802322387695312E-08", minimum[1].GetRawText());
        Assert.Equal(0x3E60000000000000L, BitConverter.DoubleToInt64Bits(minimum[1].GetDouble()));
        Assert.Equal(minimum[1].GetRawText(), maximum[1].GetRawText());
        Assert.Equal("-0.0", minimum[4].GetRawText());
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(minimum[4].GetDouble()));
        var local = json.GetProperty("nodes")[0].GetProperty("localMatrix");
        Assert.Equal("2.98023224E-08", local[1].GetRawText());
        Assert.Equal(BitConverter.SingleToInt32Bits(matrix.M12), BitConverter.SingleToInt32Bits(local[1].GetSingle()));
        Assert.Equal("-0.0", local[4].GetRawText());
        Assert.Equal(raw, json.GetProperty("extras").GetRawText());
    }

    /// <summary>Finite binary64 extremes, subnormals and signed zeros survive an independent numeric parse exactly.</summary>
    [Fact]
    public void DoubleTokensRetainEveryBit()
    {
        var converter = new BlenderPackageDoubleConverter();
        foreach (var value in Doubles)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(value),
                BitConverter.DoubleToInt64Bits(Number(converter, value).GetDouble()));
        }
    }

    /// <summary>Finite binary32 extremes, subnormals and signed zeros survive the emitted decimal representation.</summary>
    [Fact]
    public void SingleTokensRetainEveryBit()
    {
        var converter = new BlenderPackageSingleConverter();
        foreach (var value in Singles)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(value),
                BitConverter.SingleToInt32Bits(Number(converter, value).GetSingle()));
        }
    }

    /// <summary>Neither typed converter publishes a nonfinite JSON number.</summary>
    /// <param name="value">A NaN or signed infinity, invalid for both storage widths.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonfiniteNumbersAreRejected(double value)
    {
        Assert.Throws<ArgumentException>(() => Number(new BlenderPackageDoubleConverter(), value));
        Assert.Throws<ArgumentException>(() => Number(new BlenderPackageSingleConverter(), (float)value));
    }

    /// <summary>Writes one token through the production converter and reads its bytes with the JSON numeric parser.</summary>
    private static JsonElement Number<T>(JsonConverter<T> converter, T value)
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            converter.Write(writer, value, BlenderPackageJsonContext.Default.Options);
            writer.Flush();
        }

        using var document = JsonDocument.Parse(bytes.WrittenMemory);
        return document.RootElement.Clone();
    }
}
