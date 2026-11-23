// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises actual native GLB preservation of independent raw Granny SRT sources and playback metadata.</summary>
public sealed class SceneGlbGrannySrtTests
{
    /// <summary>Binary source bits, duplicate clip identities and composed clocks survive two owned import/export cycles.</summary>
    /// <param name="intent">The explicit export policy allowing native matrix metadata.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void RawSourcesAndClocksSurviveTwoNativeRoundTrips(GltfExportIntent intent)
    {
        var source = Fixture();
        var bytes = Encode(source, intent);
        using (var json = JsonDocument.Parse(GlbSourceAdmission.JsonChunk(bytes, new SceneGlbImportLimits())))
        {
            var protocol = json.RootElement.GetProperty("extras").GetProperty("multitoolMatrixAnimations");
            Assert.Equal(2, protocol.GetProperty("version").GetInt32());
            var typed = protocol.GetProperty("clips")[0].GetProperty("tracks")[0];
            Assert.Equal("GRANNY1_SRT", typed.GetProperty("kind").GetString());
            Assert.False(typed.TryGetProperty("input", out _));
            Assert.False(typed.TryGetProperty("output", out _));
            Assert.Equal(JsonValueKind.Number,
                typed.GetProperty("source").GetProperty("rotation").GetProperty("output").ValueKind);
        }

        var imported = SceneGlbImporter.Read(bytes, "first", cancellationToken: TestContext.Current.CancellationToken);
        Array.Fill(bytes, (byte)0);
        AssertSource(source, imported);
        AssertPoses(source, imported);
        var second = SceneGlbImporter.Read(Encode(imported, intent), "second",
            cancellationToken: TestContext.Current.CancellationToken);
        AssertSource(source, second);
        AssertPoses(source, second);
    }

    /// <summary>Unchanged ordinary matrix documents still emit the original protocol and remain importable.</summary>
    [Fact]
    public void OrdinaryMatrixSourcesKeepVersionOne()
    {
        var source = Scene([
            new SceneAnimation("same", [], matrixTracks:
            [
                new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateScale(2)],
                    SceneMatrixInterpolation.PreviousKey)
            ])
        ]);
        var bytes = Encode(source);
        using var json = JsonDocument.Parse(GlbSourceAdmission.JsonChunk(bytes, new SceneGlbImportLimits()));
        var protocol = json.RootElement.GetProperty("extras").GetProperty("multitoolMatrixAnimations");
        Assert.Equal(1, protocol.GetProperty("version").GetInt32());
        Assert.False(protocol.GetProperty("clips")[0].GetProperty("tracks")[0].TryGetProperty("kind", out _));
        var imported =
            SceneGlbImporter.Read(bytes, "ordinary", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(source.Animations[0].MatrixTracks[0].Matrices, imported.Animations[0].MatrixTracks[0].Matrices);
    }

    /// <summary>Native payload preservation does not invent a standard glTF approximation for full affine animation.</summary>
    [Fact]
    public void StrictInterchangeStillRefusesFullMatrixSources()
    {
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Fixture(), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>A native clip clock cannot silently change an associated standard animation's unchanged key timeline.</summary>
    [Fact]
    public void AssociatedStandardClipClockRequiresExplicitLowering()
    {
        var bytes = GlbImportFixture.Edit(Encode(Fixture()), root =>
        {
            var clips = root["extras"]!["multitoolMatrixAnimations"]!["clips"]!;
            clips[1]!["clock"] = clips[0]!["clock"]!.DeepClone();
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, "unlowered clock",
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Shape, count and source-domain inconsistencies fail before a partial scene is published.</summary>
    /// <param name="fault">The one invalid protocol mutation under test.</param>
    [Theory]
    [InlineData("bind-count")]
    [InlineData("missing-controls")]
    [InlineData("wrong-width")]
    [InlineData("wrong-row-count")]
    [InlineData("different-row-domain")]
    [InlineData("wrong-control-count")]
    [InlineData("null-channel")]
    [InlineData("clock-count")]
    [InlineData("bad-root")]
    [InlineData("all-absent")]
    public void MalformedRawSourcesAreRejected(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Fixture()), root =>
        {
            var clip = root["extras"]!["multitoolMatrixAnimations"]!["clips"]![0]!;
            var track = clip["tracks"]![0]!;
            var source = track["source"]!;
            switch (fault)
            {
                case "bind-count": source["bind"] = source["translation"]!["input"]!.DeepClone(); break;
                case "missing-controls": source["rotation"]!.AsObject().Remove("output"); break;
                case "wrong-width": source["rotation"]!["width"] = 3; break;
                case "wrong-row-count": source["scaleRows"]!.AsArray().RemoveAt(2); break;
                case "different-row-domain":
                    source["scaleRows"]![1]!["input"] = source["translation"]!["input"]!.DeepClone(); break;
                case "wrong-control-count":
                    source["rotation"]!["output"] = source["rotation"]!["input"]!.DeepClone(); break;
                case "null-channel": source["rotation"] = null; break;
                case "clock-count": track["clock"]!["values"] = source["bind"]!.DeepClone(); break;
                case "bad-root": clip["sourcePolicy"]!["root"]!["node"] = 999; break;
                case "all-absent":
                    source.AsObject().Remove("translation");
                    source.AsObject().Remove("rotation");
                    source.AsObject().Remove("scaleRows");
                    break;
                default: throw new InvalidOperationException("Unknown malformed fixture mutation: " + fault);
            }
        });
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown revisions and policies are explicit unsupported semantics, never interpreted as ordinary keys.</summary>
    /// <param name="fault">The one unsupported declaration under test.</param>
    [Theory]
    [InlineData("version")]
    [InlineData("kind")]
    [InlineData("policy")]
    [InlineData("degree")]
    [InlineData("cycle")]
    [InlineData("provenance")]
    [InlineData("version-one-source")]
    public void UnknownRawPoliciesAreRejected(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Fixture()), root =>
        {
            var protocol = root["extras"]!["multitoolMatrixAnimations"]!;
            var track = protocol["clips"]![0]!["tracks"]![0]!;
            switch (fault)
            {
                case "version": protocol["version"] = 3; break;
                case "kind": track["kind"] = "UNQUALIFIED_SRT"; break;
                case "policy": track["source"]!["policy"] = "ANOTHER_RUNTIME"; break;
                case "degree": track["source"]!["rotation"]!["degree"] = 3; break;
                case "cycle": track["clock"]!["cycle"] = "0"; break;
                case "provenance": track["sourcePolicy"]!["provenance"] = "UnverifiedRuntime"; break;
                case "version-one-source": protocol["version"] = 1; break;
                default: throw new InvalidOperationException("Unknown unsupported fixture mutation: " + fault);
            }
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Raw source reconstruction charges both temporary arrays and the immutable Core copies.</summary>
    [Fact]
    public void SourceBudgetIncludesConstructionCopiesAndCancellation()
    {
        const int count = 4096;
        var translation = new SceneGrannyCurve(1, 3, Enumerable.Range(0, count).Select(static value => (float)value),
            Enumerable.Range(0, count).SelectMany(static value => new[] { value, 0f, 0f }));
        var source = Scene([
            new SceneAnimation("bounded", [], matrixTracks:
            [
                new SceneMatrixTrack(0, new SceneGranny1SrtCurve(SceneGrannySrt.Identity, translation, null,
                    cancellationToken: TestContext.Current.CancellationToken))
            ])
        ]);
        var bytes = Encode(source);
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "bounded",
            limits: new SceneGlbImportLimits { MaximumDecodedBytes = count * 16L + 20_000 },
            cancellationToken: TestContext.Current.CancellationToken));
        var imported = SceneGlbImporter.Read(bytes, "admitted",
            limits: new SceneGlbImportLimits { MaximumDecodedBytes = 2_000_000 },
            cancellationToken: TestContext.Current.CancellationToken);
        var restored = Assert.Single(Assert.Single(imported.Animations).MatrixTracks).GrannySrt!;
        Assert.Equal(count, restored.Translation!.ControlPointCount);
        Assert.Null(restored.Rotation);
        Assert.Empty(restored.ScaleRows);
        Assert.Equal(
            source.Animations[0].MatrixTracks[0].GrannySrt!.Sample(1.25, TestContext.Current.CancellationToken),
            restored.Sample(1.25, TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGlbImporter.Read(bytes, "canceled", cancellationToken: canceled.Token));
    }

    /// <summary>Builds repeated labels with matrix-only, mixed standard/native and ordinary matrix clip identities.</summary>
    /// <returns>A complete source document with independent component domains and exact metadata.</returns>
    private static ModelDocument Fixture()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var bindScale = Matrix4x4.Identity;
        bindScale.M12 = .125f;
        var bind = new SceneGrannySrt(new Vector3(.25f, negativeZero, 2), new Quaternion(negativeZero, 0, .3f, .8f),
            bindScale);
        var translation = new SceneGrannyCurve(1, 3, [-.25f, .25f, 1.5f], [negativeZero, 2, 3, 1, 4, 2, -2, 1, 5]);
        var rotation = new SceneGrannyCurve(2, 4, [0, .4f, 1],
            [0, negativeZero, 0, 1, 0, 0, .5f, .5f, .25f, 0, 0, .75f], 1);
        float[] scaleTimes = [-.5f, .3f, 2];
        var rows = new[]
        {
            new SceneGrannyCurve(2, 3, scaleTimes, [1, negativeZero, 0, 1.2f, .1f, 0, 1.4f, .2f, .1f], 2.5f),
            new SceneGrannyCurve(2, 3, scaleTimes, [0, 1, 0, .1f, .9f, 0, .2f, .8f, .1f], 2.5f),
            new SceneGrannyCurve(2, 3, scaleTimes, [0, 0, 1, 0, .1f, 1.1f, .1f, .2f, 1.2f], 2.5f)
        };
        var curve = new SceneGranny1SrtCurve(bind, translation, rotation, rows, TestContext.Current.CancellationToken);
        var trackClock = new SceneAnimationClock(-1, 1.1f, 0, 1, SceneAnimationCycle.Reverse);
        var policy = new SceneAnimationTrackSourcePolicy(-4, SceneValueProvenance.ReverseEngineered, "native source");
        var ordinary = new SceneMatrixTrack(1, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3)],
            SceneMatrixInterpolation.LinearClamped);
        var portable = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 2, 1, 0]);
        return Scene([
            new SceneAnimation("same", [], "{\"ordinal\":0}", [portable]),
            new SceneAnimation("same", [], "{\"ordinal\":1}", matrixTracks:
                [new SceneMatrixTrack(0, curve, trackClock, policy), ordinary], durationSeconds: 3,
                clock: new SceneAnimationClock(.5f, negativeZero, 0, 1, SceneAnimationCycle.Loop),
                sourcePolicy: new SceneAnimationSourcePolicy(-.25f,
                    new SceneAnimationAccumulationRoot(0, "root source", SceneValueProvenance.Authored,
                        "root evidence"),
                    SceneValueProvenance.Authored, "clip evidence")),
            new SceneAnimation("same", [], "{\"ordinal\":2}", [portable],
                [new SceneMatrixTrack(0, curve)]),
            new SceneAnimation("same", [], "{\"ordinal\":3}", matrixTracks: [ordinary])
        ]);
    }

    /// <summary>Supplies two exact-index mesh nodes with a standard-compatible rest pose.</summary>
    /// <param name="animations">The original ordered clip collection.</param>
    /// <returns>The source scene used by actual graph building and import.</returns>
    private static ModelDocument Scene(IEnumerable<SceneAnimation> animations)
    {
        return new ModelDocument("fixture", "Granny SRT",
            [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
            ],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)], animations: animations);
    }

    /// <summary>Uses the production graph and binary exporter with explicit native-sidecar intent.</summary>
    /// <param name="source">The exact immutable scene.</param>
    /// <param name="intent">The supported output representation.</param>
    /// <returns>The complete self-contained GLB.</returns>
    private static byte[] Encode(ModelDocument source, GltfExportIntent intent = GltfExportIntent.Viewer)
    {
        return GltfExporter.Encode(SceneGltfBuilder.Build(source, intent, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Compares identities, optional metadata and every raw scalar bit without tolerances.</summary>
    /// <param name="expected">The original source document.</param>
    /// <param name="actual">The independently owned imported scene.</param>
    private static void AssertSource(ModelDocument expected, ModelDocument actual)
    {
        Assert.Equal(expected.Animations.Count, actual.Animations.Count);
        for (var index = 0; index < expected.Animations.Count; index++)
        {
            var first = expected.Animations[index];
            var second = actual.Animations[index];
            Assert.Equal(first.Name, second.Name);
            Assert.Equal(first.DurationSeconds ?? (index == 2 ? 2 : 1), second.DurationSeconds);
            Assert.Equal(first.TransformTracks.Count, second.TransformTracks.Count);
            AssertClock(first.Clock, second.Clock);
            AssertClipPolicy(first.SourcePolicy, second.SourcePolicy);
            Assert.Equal(first.MatrixTracks.Count, second.MatrixTracks.Count);
            for (var track = 0; track < first.MatrixTracks.Count; track++)
            {
                var left = first.MatrixTracks[track];
                var right = second.MatrixTracks[track];
                Assert.Equal(left.NodeIndex, right.NodeIndex);
                Assert.Equal(left.Interpolation, right.Interpolation);
                AssertClock(left.Clock, right.Clock);
                AssertTrackPolicy(left.SourcePolicy, right.SourcePolicy);
                Assert.Equal(left.Times, right.Times);
                Assert.Equal(left.Matrices, right.Matrices);
                if (left.GrannySrt is not { } source)
                {
                    Assert.Null(right.GrannySrt);
                    continue;
                }

                var restored = Assert.IsType<SceneGranny1SrtCurve>(right.GrannySrt);
                Assert.Equal(FrameBits(source.BindFrame), FrameBits(restored.BindFrame));
                Assert.Equal(source.Mapping, restored.Mapping);
                AssertCurve(source.Translation, restored.Translation);
                AssertCurve(source.Rotation, restored.Rotation);
                Assert.Equal(source.ScaleRows.Count, restored.ScaleRows.Count);
                for (var row = 0; row < source.ScaleRows.Count; row++)
                {
                    AssertCurve(source.ScaleRows[row], restored.ScaleRows[row]);
                }

                foreach (var time in new[] { 0, .15, .35, .7, 1 })
                {
                    Assert.Equal(source.Sample(time, TestContext.Current.CancellationToken),
                        restored.Sample(time, TestContext.Current.CancellationToken));
                }
            }
        }
    }

    /// <summary>Compares every optional clip declaration without reflection or source-weight normalization.</summary>
    /// <param name="expected">The original optional source policy.</param>
    /// <param name="actual">The imported optional source policy.</param>
    private static void AssertClipPolicy(SceneAnimationSourcePolicy? expected, SceneAnimationSourcePolicy? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Provenance, actual.Provenance);
        Assert.Equal(expected.Evidence, actual.Evidence);
        if (expected.Weight is { } weight)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(weight),
                BitConverter.SingleToInt32Bits(Assert.IsType<float>(actual.Weight)));
        }
        else
        {
            Assert.Null(actual.Weight);
        }

        if (expected.AccumulationRoot is not { } root)
        {
            Assert.Null(actual.AccumulationRoot);
            return;
        }

        var restoredRoot = Assert.IsType<SceneAnimationAccumulationRoot>(actual.AccumulationRoot);
        Assert.Equal(root.NodeIndex, restoredRoot.NodeIndex);
        Assert.Equal(root.SourceName, restoredRoot.SourceName);
        Assert.Equal(root.Provenance, restoredRoot.Provenance);
        Assert.Equal(root.Evidence, restoredRoot.Evidence);
    }

    /// <summary>Compares exact track priority and supplied evidence without serialization.</summary>
    /// <param name="expected">The original optional source policy.</param>
    /// <param name="actual">The imported optional source policy.</param>
    private static void AssertTrackPolicy(SceneAnimationTrackSourcePolicy? expected,
        SceneAnimationTrackSourcePolicy? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Priority, actual.Priority);
        Assert.Equal(expected.Provenance, actual.Provenance);
        Assert.Equal(expected.Evidence, actual.Evidence);
    }

    /// <summary>Checks restored source clocks before they can affect pose comparison.</summary>
    /// <param name="expected">The original optional clock.</param>
    /// <param name="actual">The imported optional clock.</param>
    private static void AssertClock(SceneAnimationClock? expected, SceneAnimationClock? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Cycle, actual.Cycle);
        Assert.Equal(
            new[] { expected.Frequency, expected.PhaseSeconds, expected.StartSeconds, expected.StopSeconds }.Select(
                BitConverter.SingleToInt32Bits),
            new[] { actual.Frequency, actual.PhaseSeconds, actual.StartSeconds, actual.StopSeconds }.Select(BitConverter
                .SingleToInt32Bits));
    }

    /// <summary>Checks the complete independent source domain, including signed zero and generic duration metadata.</summary>
    /// <param name="expected">The original optional curve.</param>
    /// <param name="actual">The imported optional curve.</param>
    private static void AssertCurve(SceneGrannyCurve? expected, SceneGrannyCurve? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Degree, actual.Degree);
        Assert.Equal(expected.ComponentCount, actual.ComponentCount);
        Assert.Equal(expected.KnotSelection, actual.KnotSelection);
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.CurveDurationSeconds),
            BitConverter.SingleToInt32Bits(actual.CurveDurationSeconds));
        Assert.Equal(expected.Times.Select(BitConverter.SingleToInt32Bits),
            actual.Times.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(expected.ControlPoints.Select(BitConverter.SingleToInt32Bits),
            actual.ControlPoints.Select(BitConverter.SingleToInt32Bits));
    }

    /// <summary>Extracts the original bind's sixteen scalar bit patterns without matrix decomposition.</summary>
    /// <param name="frame">The complete raw bind frame.</param>
    /// <returns>Position, quaternion and row-packed scale/shear bits.</returns>
    private static IEnumerable<int> FrameBits(SceneGrannySrt frame)
    {
        return new[]
        {
            frame.Translation.X, frame.Translation.Y, frame.Translation.Z,
            frame.Rotation.X, frame.Rotation.Y, frame.Rotation.Z, frame.Rotation.W,
            frame.ScaleShear.M11, frame.ScaleShear.M12, frame.ScaleShear.M13,
            frame.ScaleShear.M21, frame.ScaleShear.M22, frame.ScaleShear.M23,
            frame.ScaleShear.M31, frame.ScaleShear.M32, frame.ScaleShear.M33
        }.Select(BitConverter.SingleToInt32Bits);
    }

    /// <summary>Exercises actual clip/track clock composition and matrix sampling through the shared pose evaluator.</summary>
    /// <param name="expected">The original source scene.</param>
    /// <param name="actual">The independently imported scene.</param>
    private static void AssertPoses(ModelDocument expected, ModelDocument actual)
    {
        var left = new ScenePoseEvaluator(expected, TestContext.Current.CancellationToken);
        var right = new ScenePoseEvaluator(actual, TestContext.Current.CancellationToken);
        var leftPose = left.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var rightPose = right.CreateWorkspace(0, TestContext.Current.CancellationToken);
        for (var clip = 0; clip < expected.Animations.Count; clip++)
        {
            foreach (var time in new[] { 0f, .2f, .9f })
            {
                left.EvaluateClip(leftPose, clip, time, TestContext.Current.CancellationToken);
                right.EvaluateClip(rightPose, clip, time, TestContext.Current.CancellationToken);
                Assert.Equal(leftPose.WorldMatrices.ToArray(), rightPose.WorldMatrices.ToArray());
            }
        }
    }
}
