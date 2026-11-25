// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Validates exact native static receipts without simulating edit-bone conversion or launching a process.</summary>
public sealed class BlendArmatureStaticReadbackTests
{
    private const string RequestHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static readonly int[] Nodes = [0, 1];
    private static readonly int[] ReversedNodes = [1, 0];
    private static readonly int[] RootNode = [0];
    private static readonly Matrix4x4[] IdentityPair = [Matrix4x4.Identity, Matrix4x4.Identity];
    private static readonly Matrix4x4[] IdentitySingle = [Matrix4x4.Identity];
    private static readonly string[] InvalidHashes = ["", "a", new('A', 64), new('g', 64)];
    private static readonly double[] InvalidScales = [0, -1, double.NaN, double.PositiveInfinity];

    private static readonly string[] InvalidChannelProperties =
        ["\"restChannels\":[],\"restChannels\":", "\"absentChannels\":"];

    private static readonly Matrix4x4 SavedRest = new(1, 1.7005948e-6f, 0, 0,
        BitConverter.Int32BitsToSingle(int.MinValue), 1, 0, 0, 0, 0, 1, 0, 6, -8, 2, 1);

    private static readonly Matrix4x4 SavedHelper =
        Matrix4x4.CreateScale(-2, 3, .5f) * Matrix4x4.CreateTranslation(4, -2, .5f);

    /// <summary>Version two owns complete channel storage and rejects cross-layout, skin and scale reassociation.</summary>
    [Fact]
    public void MeasuredRestChannelsRetainAllRuntimeLanesAndExactOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var layout = BlendNativeHierarchyLayout.Create(source, Nodes, token);
        var channel = SavedRest;
        channel.M14 = .125f;
        channel.M44 = MathF.BitDecrement(1);
        var bytes = Response(evaluatedRoot: Matrix4x4.Identity, restChannel: channel, version: 2);
        var receipts = BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, bytes, token);
        Array.Fill(bytes, (byte)' ');
        var owner = Assert.IsType<BlendArmatureRestChannels>(receipts[0].RestChannelOwner);
        owner.RequireLayout(layout);
        owner.RequireSource(source, 0, 1);
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var expected = BitConverter.DoubleToInt64Bits(channel[row, column]);
            Assert.Equal(expected, BitConverter.DoubleToInt64Bits(owner.Matrices[0].Components[row * 4 + column].Low));
            Assert.Equal(expected, BitConverter.DoubleToInt64Bits(receipts[0].RestChannels![0][row * 4 + column]));
        }

        Assert.Equal(ReversedNodes, receipts[0].JointNodeIndices);
        Assert.Throws<ArgumentException>(() =>
            owner.RequireLayout(BlendNativeHierarchyLayout.Create(source, Nodes, token)));
        Assert.Throws<ArgumentException>(() => owner.RequireSource(Document(), 0, 1));
        Assert.Throws<ArgumentException>(() => owner.RequireSource(source, 1, 1));
        Assert.Throws<ArgumentException>(() => owner.RequireSource(source, 0, Math.BitIncrement(1)));
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<IReadOnlyList<double>>>(receipts[0].RestChannels!).Clear());
        Assert.Throws<OperationCanceledException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Response(evaluatedRoot: Matrix4x4.Identity, restChannel: channel, version: 2),
            new CancellationToken(true)));
    }

    /// <summary>Measured channels cannot be absent, partial, malformed or silently carried under an older response protocol.</summary>
    [Fact]
    public void MeasuredRestChannelsRequireCompleteVersionTwoStorage()
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Response(evaluatedRoot: Matrix4x4.Identity, version: 2), token));
        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Response(restChannel: Matrix4x4.Identity, version: 2), token));
        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Response(evaluatedRoot: Matrix4x4.Identity, restChannel: Matrix4x4.Identity), token));
        foreach (var malformed in InvalidMatrices().Take(6))
        {
            Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
                Response(evaluatedRoot: Matrix4x4.Identity, channelReplacement: malformed, version: 2), token));
        }

        var json = Encoding.UTF8.GetString(Response(evaluatedRoot: Matrix4x4.Identity, restChannel: Matrix4x4.Identity,
            version: 2));
        foreach (var replacement in InvalidChannelProperties)
        {
            Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
                Encoding.UTF8.GetBytes(json.Replace("\"restChannels\":", replacement, StringComparison.Ordinal)),
                token));
        }
    }

    /// <summary>Preparation receives original rest matrices, authored components, parents and the exact direct-node selection.</summary>
    [Fact]
    public void NativeRequestPreservesOriginalMixedRestLayout()
    {
        var token = TestContext.Current.CancellationToken;
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var trs = new SceneTrs(new Vector3(negativeZero, 3, 2), new Quaternion(.5f, -.5f, .5f, .5f),
            new Vector3(2, 3, 4));
        var source = new ModelDocument("fixture", "mixed", [new SceneDefinition("root", RootNode)],
            [new SceneNode("matrix", SavedRest, [1]), new SceneNode("trs", trs)], []);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            BlendArmatureNativePreparation.WriteRestNodes(writer, layout, token);
            writer.WriteEndObject();
        }

        using var json = JsonDocument.Parse(stream.ToArray());
        var nodes = json.RootElement.GetProperty("nodes");
        Assert.True(nodes[0].GetProperty("directMatrix").GetBoolean());
        Assert.False(nodes[1].GetProperty("directMatrix").GetBoolean());
        Assert.Equal(JsonValueKind.Null, nodes[0].GetProperty("trs").ValueKind);
        Assert.Equal(JsonValueKind.Null, nodes[0].GetProperty("parent").ValueKind);
        Assert.Equal(0, nodes[1].GetProperty("parent").GetInt32());
        Assert.Equal(SavedRest.M12, nodes[0].GetProperty("localMatrix")[1].GetDouble());
        for (var index = 0; index < source.Nodes.Count; index++)
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(source.Nodes[index].LocalTransform[row, column]),
                BitConverter.SingleToInt32Bits(nodes[index].GetProperty("localMatrix")[row * 4 + column].GetSingle()));
        }

        var stored = nodes[1].GetProperty("trs");
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(stored.GetProperty("translation")[0].GetSingle()));
        Assert.Equal([.5f, -.5f, .5f, .5f],
            stored.GetProperty("rotation").EnumerateArray().Select(static value => value.GetSingle()));
        Assert.Equal([2f, 3f, 4f],
            stored.GetProperty("scale").EnumerateArray().Select(static value => value.GetSingle()));
        Assert.Equal(trs, source.Nodes[1].LocalTrs);
    }

    /// <summary>Actual root storage narrows only destination input while retaining the ideal scale and exact final condition.</summary>
    [Fact]
    public void MeasuredRootRetainsExactStorageAndRequestedScale()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var layout = BlendNativeHierarchyLayout.Create(source, Nodes, token);
        var root = Matrix4x4.CreateScale(2);
        root.M11 = MathF.BitIncrement(root.M11);
        var response = Response(evaluatedRoot: root);
        var receipts = BlendArmatureStaticReadback.Parse(layout, 2, RequestHash, response, token);
        foreach (var receipt in receipts)
        {
            var measured = Assert.IsType<SceneAffineMatrixEnvelope>(receipt.EvaluatedRootEnvelope);
            Exact(measured, root);
            Assert.Equal(root.M11, receipt.EvaluatedRoot![0]);
            var output = BlendRootPrecision.Context(source, 2, measured);
            Exact(output.ActualDestinationRoot, root);
            Assert.Equal(2, output.IdealSourceTransform.Components[0].Low);
            Assert.InRange(root.M11 - 2d, 0, output.MaximumRootComponentErrors[0]);
            Assert.Equal(0, output.MaximumRootComponentErrors[15]);
        }

        Assert.Throws<InvalidDataException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, response, token));
        Assert.Throws<InvalidDataException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 2, new string('b', 64), response, token));
        Assert.Null(BlendArmatureStaticReadback.Parse(layout, 2, RequestHash, Response(), token)[0].EvaluatedRoot);
    }

    /// <summary>Malformed, duplicate and out-of-allowance measured roots cannot enter an owned static receipt.</summary>
    [Fact]
    public void MeasuredRootRequiresCompleteExactAffineStorage()
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        foreach (var malformed in InvalidMatrices())
        {
            Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
                Response(rootReplacement: malformed), token));
        }

        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Response(evaluatedRoot: Matrix4x4.CreateScale(2)), token));
        var json = Encoding.UTF8.GetString(Response(evaluatedRoot: Matrix4x4.Identity));
        var duplicate = json.Replace("\"evaluatedRoot\":", "\"evaluatedRoot\":[],\"evaluatedRoot\":",
            StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Encoding.UTF8.GetBytes(duplicate), token));
    }

    /// <summary>
    ///     Actual stored values beyond the old guessed rest width remain exact, source-associated and independently
    ///     owned.
    /// </summary>
    [Fact]
    public void CompleteReadbackOwnsExactStoredMatricesAndOriginalIdentities()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var layout = BlendNativeHierarchyLayout.Create(source, Nodes, token);
        var response = Response();
        var bounds = BlendArmatureStaticReadback.Parse(layout, .125, RequestHash, response, token);
        Array.Fill(response, (byte)' ');

        Assert.Equal(2, bounds.Count);
        Assert.Equal(ReversedNodes, bounds[0].JointNodeIndices);
        Assert.Equal(RootNode, bounds[1].JointNodeIndices);
        for (var skin = 0; skin < bounds.Count; skin++)
        {
            bounds[skin].RequireSource(source, skin, .125);
            Assert.Same(source, bounds[skin].Source);
            Exact(bounds[skin].RestMatrices[0], SavedRest);
            Exact(bounds[skin].HelperParentInverses[0], SavedHelper);
        }

        Assert.True(bounds[0].RestMinimum[0][1] > 1e-6);
        Assert.Equal(BitConverter.DoubleToInt64Bits(SavedRest.M21),
            BitConverter.DoubleToInt64Bits(bounds[0].RestMatrices[0].Components[4].Low));
        Assert.Equal(IdentityPair, source.Skins[0].InverseBindMatrices);
        Assert.All(source.Nodes, static node => Assert.Equal(Matrix4x4.Identity, node.LocalTransform));
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<BlendArmatureStaticBounds>>(bounds).Clear());
        Assert.Throws<ArgumentException>(() => bounds[0].RequireSource(Document(), 0, .125));
        Assert.Throws<ArgumentException>(() => bounds[0].RequireSource(source, 0, Math.BitIncrement(.125)));
    }

    /// <summary>Every root and skin field is mandatory, unique and exact; JSON member order itself carries no meaning.</summary>
    /// <param name="original">A complete response fragment to replace.</param>
    /// <param name="replacement">The malformed, absent, duplicate or mismatched replacement.</param>
    [Theory]
    [InlineData("\"version\":1", "\"version\":2")]
    [InlineData("\"version\":1", "\"version\":1.0")]
    [InlineData("\"version\":1,", "")]
    [InlineData("\"version\":1", "\"version\":1,\"version\":1")]
    [InlineData("\"version\":1", "\"version\":1,\"v\\u0065rsion\":1")]
    [InlineData("\"version\":1", "\"version\":1,\"unknown\":0")]
    [InlineData("\"blenderVersion\":[5,1,1]", "\"blenderVersion\":[4,5,0]")]
    [InlineData("\"blenderVersion\":[5,1,1]", "\"blenderVersion\":[5,1]")]
    [InlineData("\"blenderVersion\":[5,1,1]", "\"blenderVersion\":[5,1,1,0]")]
    [InlineData("\"blenderVersion\":[5,1,1]", "\"blenderVersion\":[5,-1,1]")]
    [InlineData("\"blenderVersion\":[5,1,1]", "\"blenderVersion\":[5,1.5,1]")]
    [InlineData("\"blenderVersion\":[5,1,1],", "")]
    [InlineData("\"skinIndex\":0", "\"skinIndex\":1")]
    [InlineData("\"skinIndex\":0", "\"skinIndex\":false")]
    [InlineData("\"skinIndex\":0", "\"skinIndex\":0,\"skinIndex\":0")]
    [InlineData(",\"skinIndex\":0", "")]
    [InlineData("\"joints\":[1,0]", "\"joints\":[0,1]")]
    [InlineData("\"joints\":[1,0]", "\"joints\":[1,1]")]
    [InlineData("\"joints\":[1,0]", "\"joints\":[1]")]
    [InlineData("\"joints\":[1,0]", "\"joints\":[1,0,0]")]
    [InlineData("\"joints\":[1,0]", "\"joints\":[1,\"0\"]")]
    [InlineData("\"joints\":[1,0]", "\"joints\":[1,0],\"extra\":[]")]
    [InlineData("\"joints\":[1,0],", "")]
    [InlineData("\"helper\":", "\"rest\":")]
    public void MalformedSchemaCannotPublishReadback(string original, string replacement)
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        var json = Encoding.UTF8.GetString(Response());
        Assert.Contains(original, json, StringComparison.Ordinal);
        var changed = Encoding.UTF8.GetBytes(json.Replace(original, replacement, StringComparison.Ordinal));
        IReadOnlyList<BlendArmatureStaticBounds>? published = null;
        Assert.Throws<InvalidDataException>(() =>
            published = BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, changed, token));
        Assert.Null(published);
    }

    /// <summary>Any Blender at or above the declared 5.0 minimum may measure the rests; the version is not pinned.</summary>
    /// <param name="version">The measuring Blender's reported version parts.</param>
    [Theory]
    [InlineData("[5,0,0]")]
    [InlineData("[5,1,2]")]
    [InlineData("[5,3,0]")]
    [InlineData("[6,1,2]")]
    public void SupportedRuntimeVersionsPublishReadback(string version)
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        var json = Encoding.UTF8.GetString(Response());
        const string measured = "\"blenderVersion\":[5,1,1]";
        Assert.Contains(measured, json, StringComparison.Ordinal);
        var changed = Encoding.UTF8.GetBytes(json.Replace(measured, "\"blenderVersion\":" + version,
            StringComparison.Ordinal));
        var expected = BlendArmatureStaticReadback.Parse(layout, 2, RequestHash, Response(), token);
        var published = BlendArmatureStaticReadback.Parse(layout, 2, RequestHash, changed, token);
        Assert.Equal(expected.Count, published.Count);
        Assert.Equal(expected.Select(static skin => skin.JointNodeIndices),
            published.Select(static skin => skin.JointNodeIndices));
    }

    /// <summary>Both actual factor families reject incomplete, extra, nonfinite, non-Float32 and nonaffine numeric lanes.</summary>
    /// <param name="helper">Whether to corrupt helper storage rather than the stored rest.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryMatrixRequiresCompleteExactAffineFloat32Storage(bool helper)
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        foreach (var malformed in InvalidMatrices())
        {
            var response = Response(helper ? null : malformed, helper ? malformed : null);
            Assert.Throws<InvalidDataException>(() =>
                BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, response, token));
        }
    }

    /// <summary>
    ///     Request association, exact skin coverage and complete JSON framing are checked independently of matrix
    ///     validity.
    /// </summary>
    [Fact]
    public void HashCoverageAndTrailingDataCannotBeSubstituted()
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        Assert.Throws<InvalidDataException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 1, new string('b', 64), Response(), token));
        Assert.Throws<InvalidDataException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, Response(skinCount: 1), token));
        Assert.Throws<InvalidDataException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, Response(skinCount: 3), token));
        var json = Encoding.UTF8.GetString(Response());
        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Encoding.UTF8.GetBytes(json + "{}"), token));
        Assert.Throws<InvalidDataException>(() => BlendArmatureStaticReadback.Parse(layout, 1, RequestHash,
            Encoding.UTF8.GetBytes(json[..^1]), token));
        Assert.Throws<InvalidDataException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, ReadOnlyMemory<byte>.Empty, token));
    }

    /// <summary>
    ///     Local argument and memory admission fail before parser allocation, while cancellation publishes no partial
    ///     palette.
    /// </summary>
    [Fact]
    public void CancellationArgumentsAndRetainedBudgetAreAdmittedBeforeParsing()
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(Document(), Nodes, token);
        foreach (var hash in InvalidHashes)
        {
            Assert.Throws<ArgumentException>(() =>
                BlendArmatureStaticReadback.Parse(layout, 1, hash, Response(), token));
        }

        foreach (var scale in InvalidScales)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                BlendArmatureStaticReadback.Parse(layout, scale, RequestHash, Response(), token));
        }

        Assert.Throws<ArgumentNullException>(() =>
            BlendArmatureStaticReadback.Parse(null!, 1, RequestHash, Response(), token));
        Assert.Throws<ArgumentNullException>(() =>
            BlendArmatureStaticReadback.Parse(layout, 1, null!, Response(), token));
        var canceled = new CancellationToken(true);
        IReadOnlyList<BlendArmatureStaticBounds>? published = null;
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => published =
            BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, Response(), canceled)).CancellationToken);
        Assert.Null(published);

        var original = Document();
        var excessive = new ModelDocument("fixture", "bounded readback", original.Scenes, original.Nodes, [],
            skins: Enumerable.Repeat(original.Skins[0], 16_385));
        var tooLarge = BlendNativeHierarchyLayout.Create(excessive, Nodes, token);
        var failure = Assert.Throws<NotSupportedException>(() =>
            BlendArmatureStaticReadback.Parse(tooLarge, 1, RequestHash, ReadOnlyMemory<byte>.Empty, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Same(layout.Source,
            BlendArmatureStaticReadback.Parse(layout, 1, RequestHash, Response(), token)[0].Source);
    }

    /// <summary>Builds duplicate-name skins whose different original palette order cannot be inferred from labels.</summary>
    private static ModelDocument Document()
    {
        return new ModelDocument("fixture", "actual rest receipt", [new SceneDefinition("same", Nodes)],
            [new SceneNode("same", Matrix4x4.Identity), new SceneNode("same", Matrix4x4.Identity)], [],
            skins:
            [
                new SceneSkin("same", ReversedNodes, IdentityPair), new SceneSkin("same", RootNode, IdentitySingle)
            ]);
    }

    /// <summary>Writes native-style binary64 JSON spellings of exact Float32 values, with deliberately reordered skin fields.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification = "Independent optional corruptions cover each field of the native receipt contract.")]
    private static byte[] Response(string? restMatrix = null, string? helperMatrix = null, int skinCount = 2,
        Matrix4x4? evaluatedRoot = null, string? rootReplacement = null,
        Matrix4x4? restChannel = null, string? channelReplacement = null, int version = 1)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("requestHash", RequestHash);
            writer.WriteNumber("version", version);
            writer.WriteStartArray("blenderVersion");
            writer.WriteNumberValue(5);
            writer.WriteNumberValue(1);
            writer.WriteNumberValue(1);
            writer.WriteEndArray();
            writer.WriteStartArray("skins");
            for (var index = 0; index < skinCount; index++)
            {
                var joints = index == 0 ? ReversedNodes : RootNode;
                writer.WriteStartObject();
                WritePalette(writer, "helper", SavedHelper, joints.Length, helperMatrix);
                writer.WriteStartArray("joints");
                foreach (var joint in joints)
                {
                    writer.WriteNumberValue(joint);
                }

                writer.WriteEndArray();
                WritePalette(writer, "rest", SavedRest, joints.Length, restMatrix);
                if (restChannel is not null || channelReplacement is not null)
                {
                    WritePalette(writer, "restChannels", restChannel ?? Matrix4x4.Identity, joints.Length,
                        channelReplacement);
                }

                writer.WriteNumber("skinIndex", index);
                if (rootReplacement is not null)
                {
                    writer.WritePropertyName("evaluatedRoot");
                    writer.WriteRawValue(rootReplacement, true);
                }
                else if (evaluatedRoot is { } root)
                {
                    writer.WriteStartArray("evaluatedRoot");
                    for (var row = 0; row < 4; row++)
                    for (var column = 0; column < 4; column++)
                    {
                        writer.WriteNumberValue((double)root[row, column]);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>Emits a complete factor palette or an intentionally malformed first matrix without normalizing its bytes.</summary>
    private static void WritePalette(Utf8JsonWriter writer, string name, Matrix4x4 first, int count,
        string? replacement)
    {
        writer.WriteStartArray(name);
        for (var joint = 0; joint < count; joint++)
        {
            if (joint == 0 && replacement is not null)
            {
                writer.WriteRawValue(replacement, true);
                continue;
            }

            writer.WriteStartArray();
            var matrix = joint == 0 ? first : Matrix4x4.Identity;
            for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                writer.WriteNumberValue((double)matrix[row, column]);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    /// <summary>Produces distinct structural, numeric and affine failures without allocating a large hostile response.</summary>
    private static IEnumerable<string> InvalidMatrices()
    {
        yield return "null";
        yield return "[1,0,0,0,0,1,0,0,0,0,1,0,0,0,1]";
        yield return "[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1,0]";
        yield return "[1e999,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]";
        yield return "[1e100,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]";
        yield return "[0.1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]";
        yield return "[1,0,0,0.125,0,1,0,0,0,0,1,0,0,0,0,1]";
        yield return "[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,0]";
        yield return "[true,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]";
        yield return "[\"1\",0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]";
    }

    /// <summary>Requires singleton domains for all exact returned stored components.</summary>
    private static void Exact(SceneAffineMatrixEnvelope envelope, Matrix4x4 matrix)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var lane = envelope.Components[row * 4 + column];
            Assert.Equal(matrix[row, column], lane.Low);
            Assert.Equal(lane.Low, lane.High);
        }
    }
}
