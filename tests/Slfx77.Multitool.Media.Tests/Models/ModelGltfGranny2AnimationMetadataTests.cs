// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks exact animated source retention and atomic failures without writing an output file.</summary>
public sealed class ModelGltfGranny2AnimationMetadataTests
{
    private static readonly int[] PreparedSources = [1, 2];
    private static readonly int[] WrongPreparedSources = [1];

    /// <summary>All clips, independent native policies, absent channels, original raw bits and skin identities survive.</summary>
    /// <param name="precision">The binding precision; sampling deliberately uses the other supported mode.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void EveryOriginalClipAndRawBitIsRetained(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(precision);
        var graph = Graph(source);
        var oldExtras = graph.Extras;
        var accessors = graph.LogicalAccessors.Count;
        ModelGltfGranny2StaticMetadata.Apply(graph, source, Draw(source), new Dictionary<int, ModelGltfAffineNode>(),
            token, Map());
        Assert.NotSame(oldExtras, graph.Extras);
        Assert.Null(oldExtras[ModelGltfGranny2StaticMetadata.ExtrasName]);
        Assert.Equal(accessors, graph.LogicalAccessors.Count);
        var carrier = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
        Assert.Equal(3, carrier["version"]!.GetValue<int>());
        Assert.Equal("sourceMetadataOnly", carrier["execution"]!.GetValue<string>());
        Assert.Equal(3, carrier["sourceAnimationCount"]!.GetValue<int>());
        Assert.Equal(2, carrier["preparedAnimationCount"]!.GetValue<int>());
        Assert.Equal(2, carrier["outputAnimationCount"]!.GetValue<int>());
        var bytes = graph.LogicalBufferViews[carrier["binaryBufferView"]!.GetValue<int>()].Content.AsSpan();
        var clips = carrier["clips"]!.AsArray();
        Assert.Equal(3, clips.Count);
        for (var index = 0; index < clips.Count; index++)
        {
            Assert.Equal(index, clips[index]!["sourceAnimation"]!.GetValue<int>());
            Assert.Equal("duplicate", clips[index]!["name"]!.GetValue<string>());
            Assert.Equal(Map().PreparedIndex(index), clips[index]!["preparedAnimation"]?.GetValue<int>());
            Assert.Equal(Map().OutputIndex(index), clips[index]!["outputAnimation"]?.GetValue<int>());
        }

        var metadataOnly = clips[0]!;
        Assert.Empty(metadataOnly["tracks"]!.AsArray());
        Assert.Equal(int.MinValue, ReadBits(bytes, metadataOnly["durationByteOffset"]!.GetValue<int>()));
        var events = metadataOnly["events"]!.AsArray();
        Assert.Equal(2, events.Count);
        Assert.Equal(0, events[0]!["ordinal"]!.GetValue<int>());
        Assert.Equal(1, events[1]!["ordinal"]!.GetValue<int>());
        Assert.Equal(int.MinValue, ReadBits(bytes, events[0]!["timeByteOffset"]!.GetValue<int>()));
        Assert.Equal(" first\r\n", events[0]!["text"]!.GetValue<string>());
        Assert.Equal(" first\r\n", events[1]!["text"]!.GetValue<string>());
        var timing = metadataOnly["timing"]!;
        Assert.Equal(BitConverter.DoubleToInt64Bits(30000d / 1001),
            BinaryPrimitives.ReadInt64LittleEndian(bytes[timing["framesPerSecondByteOffset"]!.GetValue<int>()..]));
        Assert.Equal(BitConverter.DoubleToInt64Bits(29.97),
            BinaryPrimitives.ReadInt64LittleEndian(bytes[timing["rawRateByteOffset"]!.GetValue<int>()..]));
        Assert.Equal(" fps ", timing["rawRateUnit"]!.GetValue<string>());

        var original = source.Animations[1].MatrixTracks[0];
        var raw = original.Granny2Srt!;
        var track = Assert.Single(clips[1]!["tracks"]!.AsArray())!;
        Assert.Equal(0, track["sourceTrack"]!.GetValue<int>());
        Assert.Equal(0, track["sourceNode"]!.GetValue<int>());
        Assert.Equal(0, track["outputNode"]!.GetValue<int>());
        Assert.Null(track["helperNode"]);
        Assert.Equal((int)raw.Components, track["components"]!.GetValue<int>());
        Assert.Equal(raw.BindingPrecision.ToString(), track["bindingPrecision"]!.GetValue<string>());
        Assert.Equal(raw.SamplingPrecision.ToString(), track["samplingPrecision"]!.GetValue<string>());
        Assert.Equal(raw.QuaternionMode.ToString(), track["quaternionMode"]!.GetValue<string>());
        AssertBind(bytes, track["bindFrameByteOffset"]!.GetValue<int>(), raw.BindFrame);
        AssertCurve(bytes, track["translation"]!, raw.Translation!);
        AssertCurve(bytes, track["rotation"]!, raw.Rotation!);
        for (var row = 0; row < 3; row++)
        {
            AssertCurve(bytes, track["scaleRows"]![row]!, raw.ScaleRows[row]);
        }

        AssertClock(bytes, clips[1]!["clock"]!, source.Animations[1].Clock!);
        AssertClock(bytes, track["clock"]!, original.Clock!);
        Assert.Equal(-7, track["sourcePolicy"]!["priority"]!.GetValue<int>());
        Assert.Equal(" track evidence ", track["sourcePolicy"]!["evidence"]!.GetValue<string>());
        var policy = clips[1]!["sourcePolicy"]!;
        Assert.Equal(int.MinValue, ReadBits(bytes, policy["weightByteOffset"]!.GetValue<int>()));
        Assert.Equal(1, policy["root"]!["node"]!.GetValue<int>());
        Assert.Equal(" unresolved duplicate ", policy["root"]!["name"]!.GetValue<string>());
        Assert.Equal("{\"source\":true}", clips[1]!["extrasJson"]!.GetValue<string>());
        var empty = Assert.Single(clips[2]!["tracks"]!.AsArray())!;
        Assert.Equal(0, empty["components"]!.GetValue<int>());
        Assert.Null(empty["translation"]);
        Assert.Null(empty["rotation"]);
        Assert.Empty(empty["scaleRows"]!.AsArray());
        Assert.Null(empty["clock"]);
        Assert.Null(clips[2]!["durationByteOffset"]);
        AssertBind(bytes, empty["bindFrameByteOffset"]!.GetValue<int>(),
            source.Animations[2].MatrixTracks[0].Granny2Srt!.BindFrame);

        var palettes = carrier["palettes"]!.AsArray();
        Assert.Equal(2, palettes.Count);
        Assert.Equal(0, palettes[0]!["sourceSkin"]!.GetValue<int>());
        Assert.Equal(1, palettes[1]!["sourceSkin"]!.GetValue<int>());
        Assert.Equal(0, palettes[1]!["inverseBindCount"]!.GetValue<int>());
        Assert.Equal(SceneSkinBindMode.JointLocalIdentity.ToString(), palettes[1]!["bindMode"]!.GetValue<string>());
        Assert.Equal("{\"unused\":true}", palettes[1]!["extrasJson"]!.GetValue<string>());
        var inverseOffset = palettes[0]!["inverseBindByteOffset"]!.GetValue<int>();
        Assert.Equal(int.MinValue, ReadBits(bytes, inverseOffset + 4 * sizeof(float)));
        var binding = Assert.Single(carrier["skinBindings"]!.AsArray())!;
        Assert.Equal(0, binding["sourceNode"]!.GetValue<int>());
        Assert.Equal(0, binding["sourceSkin"]!.GetValue<int>());
        Assert.Equal(0, binding["outputSkin"]!.GetValue<int>());
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(raw.Translation!.Times[0]));
        Assert.Equal(4, raw.Translation.ControlPointCount);
    }

    /// <summary>An explicit actual map is mandatory, and mismatching source/final counts never publish partial metadata.</summary>
    [Fact]
    public void MissingAndMismatchedMapsLeaveTheGraphUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(SceneGranny2Precision.Pc24);
        var graph = Graph(source);
        var extras = graph.Extras;
        var counts = (graph.LogicalBuffers.Count, graph.LogicalBufferViews.Count, graph.LogicalAccessors.Count);
        var draw = Draw(source);
        var recipes = new Dictionary<int, ModelGltfAffineNode>();
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2StaticMetadata.Apply(graph, source, draw, recipes, token));
        AssertUnchanged(graph, extras, counts);
        var wrongSource = ModelGltfAnimationMap.Create(2, WrongPreparedSources, [], token);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfGranny2StaticMetadata.Apply(graph, source, draw, recipes, token, wrongSource));
        AssertUnchanged(graph, extras, counts);
        var wrongOutput = ModelGltfAnimationMap.Create(3, WrongPreparedSources, [], token);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfGranny2StaticMetadata.Apply(graph, source, draw, recipes, token, wrongOutput));
        AssertUnchanged(graph, extras, counts);
    }

    /// <summary>Text preservation, complete metadata limits, target identity and cancellation refuse before graph mutation.</summary>
    [Fact]
    public void InvalidTextBudgetTargetsAndCancellationAreAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var recipes = new Dictionary<int, ModelGltfAffineNode>();
        foreach (var evidence in new[] { "\ud800", new string('x', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1) })
        {
            var source = Source(SceneGranny2Precision.Pc53, evidence);
            var graph = Graph(source);
            var extras = graph.Extras;
            var counts = (graph.LogicalBuffers.Count, graph.LogicalBufferViews.Count, graph.LogicalAccessors.Count);
            Assert.Throws<NotSupportedException>(() =>
                ModelGltfGranny2StaticMetadata.Apply(graph, source, Draw(source), recipes, token, Map()));
            AssertUnchanged(graph, extras, counts);
        }

        var invalid = Source(SceneGranny2Precision.Pc53, invalidTarget: true);
        var output = Graph(invalid);
        var previous = output.Extras;
        var before = (output.LogicalBuffers.Count, output.LogicalBufferViews.Count, output.LogicalAccessors.Count);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfGranny2StaticMetadata.Apply(output, invalid, Draw(invalid), recipes, token, Map()));
        AssertUnchanged(output, previous, before);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGranny2StaticMetadata.Apply(output, invalid, Draw(invalid), recipes, canceled.Token, Map()));
        Assert.Equal(canceled.Token, error.CancellationToken);
        AssertUnchanged(output, previous, before);
    }

    /// <summary>Creates independent original clips, signed raw values, nested clocks and an unused empty-bind palette.</summary>
    private static ModelDocument Source(SceneGranny2Precision precision, string evidence = " track evidence ",
        bool invalidTarget = false)
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var bind = new SceneGrannySrt(new Vector3(negativeZero, 2, -3), new Quaternion(negativeZero, .25f, -.5f, .75f),
            Matrix4x4.CreateScale(2, 3, -1));
        var translation = new SceneGrannyCurve(0, 3, [negativeZero, 1, 1, 2],
            [negativeZero, 2, 3, 1, 4, 5, 2, 6, 7, 3, 8, 9], knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var rotation = new SceneGrannyCurve(2, 4, [-9], [negativeZero, .25f, -.5f, .75f], 7);
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 2], [1, negativeZero, .25f, 2, 0, -.25f]),
            new(1, 3, [0, 2], [0, 3, 0, 0, 4, 0]), new(1, 3, [0, 2], [0, 0, -1, 0, 0, -2])
        ];
        var sampling = precision == SceneGranny2Precision.Pc24
            ? SceneGranny2Precision.Pc53
            : SceneGranny2Precision.Pc24;
        var raw = new SceneGranny2SrtCurve(bind, translation, rotation, rows, precision, sampling,
            TestContext.Current.CancellationToken);
        var empty = new SceneGranny2SrtCurve(bind, null, null, null, precision, sampling,
            TestContext.Current.CancellationToken);
        var track = new SceneMatrixTrack(invalidTarget ? 9 : 0, raw,
            new SceneAnimationClock(negativeZero, negativeZero, negativeZero, 2, SceneAnimationCycle.Clamp),
            new SceneAnimationTrackSourcePolicy(-7, SceneValueProvenance.Authored, evidence));
        SceneAnimation[] clips =
        [
            new("duplicate", [], durationSeconds: negativeZero,
                timing: new SceneAnimationTiming(30000d / 1001, 29.97, " fps ", SceneValueProvenance.Authored,
                    "timing"),
                events:
                [
                    new SceneAnimationEvent(negativeZero, " first\r\n"),
                    new SceneAnimationEvent(negativeZero, " first\r\n")
                ]),
            new("duplicate", [], "{\"source\":true}", matrixTracks: [track], durationSeconds: 2,
                clock: new SceneAnimationClock(-1, negativeZero, -2, 4, SceneAnimationCycle.Reverse),
                sourcePolicy: new SceneAnimationSourcePolicy(negativeZero,
                    new SceneAnimationAccumulationRoot(1, " unresolved duplicate ", SceneValueProvenance.Authored,
                        "root"),
                    SceneValueProvenance.ReverseEngineered, "clip")),
            new("duplicate", [], matrixTracks: [new SceneMatrixTrack(0, empty)])
        ];
        var inverse = Matrix4x4.Identity;
        inverse.M21 = negativeZero;
        var primitive = new ScenePrimitive("raw",
            [new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero)], [],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse([0, 1, 0, 1], [32, 64, 159, 0]));
        return new ModelDocument("gr2", "metadata", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("raw", new SceneGranny2Frame(bind, raw.Components, precision), [1], 0, skinIndex: 0),
                new SceneNode("joint", Matrix4x4.Identity)
            ], [new SceneMesh("mesh", [primitive])], animations: clips,
            skins:
            [
                new SceneSkin("bound", [0, 1], [inverse, Matrix4x4.Identity], 0),
                new SceneSkin("unused", [1], [], extrasJson: "{\"unused\":true}")
                    { BindMode = SceneSkinBindMode.JointLocalIdentity }
            ]);
    }

    /// <summary>Creates only the actual output identity domains needed by the carrier, with no renderer or file output.</summary>
    private static ModelRoot Graph(ModelDocument source)
    {
        var graph = ModelRoot.CreateModel();
        graph.CreateLogicalNode().CreateNode();
        var mesh = graph.CreateMesh();
        mesh.CreatePrimitive();
        graph.LogicalNodes[0].Mesh = mesh;
        var skin = graph.CreateSkin("written palette");
        skin.BindJoints(source.Skins[0].JointNodeIndices.Select((joint, index) =>
            (graph.LogicalNodes[joint], source.Skins[0].InverseBindMatrices[index])).ToArray());
        graph.LogicalNodes[0].Skin = skin;
        graph.CreateAnimation("duplicate");
        graph.CreateAnimation("duplicate");
        graph.Extras = new JsonObject { ["existing"] = "retained" };
        return graph;
    }

    /// <summary>Uses the existing exact-source selection map without performing export preparation.</summary>
    private static ModelGltfDrawPlan Draw(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        return ModelGltfDrawSelection.Plan(source,
            ModelGltfLayers.Plan(source, new ModelConvertOptions().Layers, token), token);
    }

    /// <summary>Maps both retained raw clips after one source-only metadata clip, independently of duplicate names.</summary>
    private static ModelGltfAnimationMap Map()
    {
        return ModelGltfAnimationMap.Create(3, PreparedSources, [], TestContext.Current.CancellationToken);
    }

    /// <summary>Checks all original curve scalars and generic metadata independently of native sample output.</summary>
    private static void AssertCurve(ReadOnlySpan<byte> bytes, JsonNode encoded, SceneGrannyCurve curve)
    {
        Assert.Equal(curve.Degree, encoded["degree"]!.GetValue<int>());
        Assert.Equal(curve.ComponentCount, encoded["width"]!.GetValue<int>());
        Assert.Equal(curve.ControlPointCount, encoded["controlCount"]!.GetValue<int>());
        Assert.Equal(curve.KnotSelection.ToString(), encoded["knotSelection"]!.GetValue<string>());
        var knots = encoded["knotsByteOffset"]!.GetValue<int>();
        var controls = encoded["controlsByteOffset"]!.GetValue<int>();
        for (var index = 0; index < curve.Times.Count; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(curve.Times[index]),
                ReadBits(bytes, knots + index * sizeof(float)));
        }

        for (var index = 0; index < curve.ControlPoints.Count; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(curve.ControlPoints[index]),
                ReadBits(bytes, controls + index * sizeof(float)));
        }

        Assert.Equal(BitConverter.SingleToInt32Bits(curve.CurveDurationSeconds),
            ReadBits(bytes, encoded["durationByteOffset"]!.GetValue<int>()));
    }

    /// <summary>Checks all sixteen retained bind-frame scalars without invoking a transform constructor or normalizer.</summary>
    private static void AssertBind(ReadOnlySpan<byte> bytes, int offset, SceneGrannySrt bind)
    {
        var scale = bind.ScaleShear;
        ReadOnlySpan<float> expected =
        [
            bind.Translation.X, bind.Translation.Y, bind.Translation.Z,
            bind.Rotation.X, bind.Rotation.Y, bind.Rotation.Z, bind.Rotation.W,
            scale.M11, scale.M12, scale.M13, scale.M21, scale.M22, scale.M23, scale.M31, scale.M32, scale.M33
        ];
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[index]),
                ReadBits(bytes, offset + index * sizeof(float)));
        }
    }

    /// <summary>Checks every original clock operand and its separate traversal declaration.</summary>
    private static void AssertClock(ReadOnlySpan<byte> bytes, JsonNode encoded, SceneAnimationClock clock)
    {
        Assert.Equal(clock.Cycle.ToString(), encoded["cycle"]!.GetValue<string>());
        ReadOnlySpan<float> values = [clock.Frequency, clock.PhaseSeconds, clock.StartSeconds, clock.StopSeconds];
        var offset = encoded["valuesByteOffset"]!.GetValue<int>();
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(values[index]),
                ReadBits(bytes, offset + index * sizeof(float)));
        }
    }

    /// <summary>Reads retained little-endian Float32 bits without decimal conversion.</summary>
    private static int ReadBits(ReadOnlySpan<byte> bytes, int offset)
    {
        return BinaryPrimitives.ReadInt32LittleEndian(bytes[offset..]);
    }

    /// <summary>Requires failure to retain existing extras and every graph binary ownership count.</summary>
    private static void AssertUnchanged(ModelRoot graph, JsonNode extras,
        (int Buffers, int Views, int Accessors) counts)
    {
        Assert.Same(extras, graph.Extras);
        Assert.Equal(counts.Buffers, graph.LogicalBuffers.Count);
        Assert.Equal(counts.Views, graph.LogicalBufferViews.Count);
        Assert.Equal(counts.Accessors, graph.LogicalAccessors.Count);
    }
}
