// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks actual packaged sixteen-lane SRT curves, raw source retention and separately bounded selector losses.</summary>
public sealed class BlendGrannySrtTests
{
    /// <summary>Independent same-name clips preserve all matrix lanes and raw nonunit quaternion and shear declarations.</summary>
    [Fact]
    public async Task UnclockedPackageRetainsFullMatricesAndRawSourceBits()
    {
        var token = TestContext.Current.CancellationToken;
        var source = RichSource();
        var document = Document(source, duration: .75f, copies: 2);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal(2, clips.Length);
        for (var index = 0; index < clips.Length; index++)
        {
            Assert.Equal(index, clips[index].GetProperty("sourceIndex").GetInt32());
            Assert.Equal("same", clips[index].GetProperty("name").GetString());
            var channel = Assert.Single(clips[index].GetProperty("channels").EnumerateArray());
            Assert.Equal("LocalMatrix", channel.GetProperty("property").GetString());
            Assert.Equal(16, channel.GetProperty("width").GetInt32());
            Assert.Equal("matrix-tracks", channel.GetProperty("sourceDomain").GetString());
            Assert.Equal(0, channel.GetProperty("sourceTrack").GetInt32());
            var view = Assert.Single(BlendAnimationCurves.Enumerate(document.Animations[index]));
            var bound = BlendAnimationGrannySrtCurves.Source(view, token);
            foreach (var time in new[] { .125f, .25f, .375f, .5f, .625f, .75f })
            {
                Compare(source.Sample(time, token), package, channel, time, bound.MaximumAbsoluteComponentError);
            }

            var metadata = Assert.Single(clips[index].GetProperty("metadata").GetProperty("channels").EnumerateArray());
            Assert.Equal("Granny1Srt", metadata.GetProperty("interpolation").GetString());
            AssertSource(source, metadata.GetProperty("grannySrt"));
            Assert.Equal(7, metadata.GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
        }

        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.Outcome == ModelFidelityOutcome.Dropped);
        var rows = plan.Fidelity.Rows
            .Where(static row => row.ReasonCode == BlendReasonCodes.AnimationGrannySrtComponents).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, static row => Assert.True(row.Bounds!.IsWithinLimit));
        Assert.All(document.Animations, clip => Assert.Same(source, clip.MatrixTracks[0].GrannySrt));
        Assert.Equal(.5f, source.Rotation!.ControlPoints[3]);
    }

    /// <summary>Composed clocks preserve signed reached windows and charge source conversion before native retiming.</summary>
    /// <param name="phase">The signed phase of the controller inside the outer clock.</param>
    [Theory]
    [InlineData(-.75f)]
    [InlineData(.25f)]
    public async Task ClockedPackageUsesReachedHullAndRetainsBothClocks(float phase)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [-2, -1], [1, 0, 0, 3, 0, 0]), null, cancellationToken: token);
        var inner = new SceneAnimationClock(-1, phase + .5f, -3, 3, SceneAnimationCycle.Clamp);
        var outer = new SceneAnimationClock(1, 0, 0, .5f, SceneAnimationCycle.Clamp);
        var document = Document(source, inner, .5f, outer);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        var view = Assert.Single(BlendAnimationCurves.Enumerate(document.Animations[0]));
        var sourceKeys = BlendAnimationGrannySrtCurves.Source(view, token);
        var output = BlendAnimationClockCurves.Lower(view, token);
        Assert.Equal(phase, sourceKeys.Times[0]);
        Assert.Equal(phase + .5f, sourceKeys.Times[^1]);
        Assert.True(output.Precision.Combined(0) >= sourceKeys.MaximumAbsoluteComponentError / sourceKeys.Magnitude);
        var clockError = output.TimeTier.Used
            ? Math.Max(output.ValueError, output.TimeTier.ValueError)
            : output.ValueError;
        var bound = sourceKeys.MaximumAbsoluteComponentError + clockError / output.Precision.Factor;
        foreach (var time in new[] { 0f, .125f, .25f, .375f, .5f })
        {
            Compare(source.Sample(inner.Map(outer.Map(time)), token), package, channel, time, Math.BitIncrement(bound));
        }

        var metadata = clip.GetProperty("metadata");
        Assert.Equal(outer.Frequency, metadata.GetProperty("clock").GetProperty("frequency").GetSingle());
        var sourceMetadata = Assert.Single(metadata.GetProperty("channels").EnumerateArray());
        Assert.Equal(inner.PhaseSeconds, sourceMetadata.GetProperty("clock").GetProperty("phaseSeconds").GetSingle());
        AssertSource(source, sourceMetadata.GetProperty("grannySrt"));
        Assert.Contains(plan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.AnimationClockCurves && row.Bounds!.IsWithinLimit);
    }

    /// <summary>
    ///     A repeated inclusive selector jump remains STEP and reports its complete value loss separately from ordinary
    ///     spans.
    /// </summary>
    [Fact]
    public async Task SelectorBridgeRetainsPolicyAndSeparateTimeAndValueBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, 1, 1, 2], [1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0]), null,
            cancellationToken: token);
        var document = Document(source, duration: 1.5f);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var channel = package.Root.GetProperty("animations")[0].GetProperty("channels")[0];
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        var boundary = Array.IndexOf(times, 1f);
        Assert.True(boundary >= 0);
        Assert.Equal(MathF.BitIncrement(1), times[boundary + 1]);
        Assert.Equal("Step", channel.GetProperty("segmentInterpolations")[boundary].GetString());
        Assert.Equal(2, values[boundary * 16 + 12]);
        Assert.Equal(4, values[(boundary + 1) * 16 + 12]);
        var time = Assert.Single(plan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.AnimationGrannySrtBoundaryTime);
        var value = Assert.Single(plan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.AnimationGrannySrtBoundaryValue);
        Assert.True(time.Bounds!.IsWithinLimit);
        Assert.True(value.Bounds!.IsWithinLimit);
        Assert.True(value.Bounds.ObservedError >= 2);
        Assert.Contains("may exceed", value.Description, StringComparison.Ordinal);
    }

    /// <summary>Typed sources infer duration from their original stop even though the ordinary matrix-key arrays are empty.</summary>
    [Fact]
    public async Task MissingClipDurationUsesTypedSourceStop()
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 2], [0, 0, 0, 2, 0, 0]), null,
            cancellationToken: TestContext.Current.CancellationToken);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document(source, duration: null));
        Assert.Equal(2, package.Root.GetProperty("animations")[0].GetProperty("durationSeconds").GetSingle());
    }

    /// <summary>Certified direct-matrix rest retains nonidentity authored TRS without dropping the original typed clip.</summary>
    [Fact]
    public async Task NativeHierarchyRetainsAuthoredTrsWithoutDroppingTheClip()
    {
        var source = RichSource();
        var document = Document(source, duration: .75f, nativeHierarchy: true, nonidentityRest: true);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.NodeWorldCompositionUnsupported);
        Assert.True(BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "transform/world-composition").Bounds!
            .IsWithinLimit);
        var path = Path.Combine(tree.OutputDirectory, "retained.zip");
        await ModelBlendWriter.WritePackageAsync(plan, path, TestContext.Current.CancellationToken);
        Assert.True(File.Exists(path));
        Assert.Equal(Vector3.UnitX, document.Nodes[0].LocalTrs!.Value.Translation);
        Assert.Same(source, document.Animations[0].MatrixTracks[0].GrannySrt);
    }

    /// <summary>Oversized and canceled typed input refuses atomically instead of publishing a partial clip set.</summary>
    [Fact]
    public async Task BoundedAndCanceledAdmissionPreservesRawSources()
    {
        var token = TestContext.Current.CancellationToken;
        var count = SceneGranny1SrtComponentConversion.MaximumKeys + 1;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, Enumerable.Repeat(0f, count), Enumerable.Repeat(1f, count * 3)), null,
            cancellationToken: token);
        using var tree = new BlendTestTree();
        await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, Document(source)));
        var rich = RichSource();
        var view = Assert.Single(BlendAnimationCurves.Enumerate(Document(rich).Animations[0]));
        Assert.Throws<OperationCanceledException>(() => BlendAnimationCurves.Lower(view, new CancellationToken(true)));
        Assert.Equal(count, source.Translation!.ControlPointCount);
        Assert.Equal(.5f, rich.Rotation!.ControlPoints[3]);
    }

    /// <summary>Builds a nonunit rotation with asymmetric signed shear and independent position and scale domains.</summary>
    /// <returns>The immutable complete source, including explicit signed-zero scalars.</returns>
    private static SceneGranny1SrtCurve RichSource()
    {
        return new SceneGranny1SrtCurve(
            new SceneGrannySrt(new Vector3(-0f, 0, 0), Quaternion.Identity, Matrix4x4.Identity),
            new SceneGrannyCurve(2, 3, [0, 1, 2], [0, -0f, 0, 2, 0, 0, 6, 0, 0], 2),
            new SceneGrannyCurve(0, 4, [-1], [.015625f, 0, 0, .5f]),
            [
                new SceneGrannyCurve(1, 3, [0, 1], [1, .125f, 0, 2, .25f, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 1, 0, 0, 1, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 0, -1, 0, 0, -1])
            ], TestContext.Current.CancellationToken);
    }

    /// <summary>Creates source-owned matrix clips; same-name copies retain their original clip indices.</summary>
    /// <param name="source">The unchanged typed source.</param>
    /// <param name="clock">Optional controller clock.</param>
    /// <param name="duration">Explicit playback duration, or null for source extent inference.</param>
    /// <param name="outer">Optional clip clock.</param>
    /// <param name="copies">Number of same-name clips.</param>
    /// <param name="nativeHierarchy">Whether the independent qualified hierarchy policy remains declared.</param>
    /// <param name="nonidentityRest">Whether the fixture retains richer authored TRS alongside its exact native rest matrix.</param>
    /// <returns>A prepared document suitable for real package generation.</returns>
    private static ModelDocument Document(SceneGranny1SrtCurve source, SceneAnimationClock? clock = null,
        float? duration = 1, SceneAnimationClock? outer = null, int copies = 1, bool nativeHierarchy = false,
        bool nonidentityRest = false)
    {
        var track = new SceneMatrixTrack(0, source, clock,
            new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored, "raw typed source"));
        var clips = Enumerable.Range(0, copies).Select(_ => new SceneAnimation("same", [], matrixTracks: [track],
            durationSeconds: duration, clock: outer));
        var policy = nativeHierarchy ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard;
        var node = nonidentityRest
            ? new SceneNode("actor", new SceneTrs(Vector3.UnitX, Quaternion.Identity, Vector3.One), meshIndex: 0)
                { WorldComposition = policy }
            : new SceneNode("actor", Matrix4x4.Identity, meshIndex: 0) { WorldComposition = policy };
        return BlendTestDocuments.Single(animations: clips, nodes: [node],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Checks the complete raw source descriptor independently of its derived native keys.</summary>
    /// <param name="source">The immutable original.</param>
    /// <param name="metadata">Its serialized action descriptor.</param>
    private static void AssertSource(SceneGranny1SrtCurve source, JsonElement metadata)
    {
        Assert.Equal(1, metadata.GetProperty("version").GetInt32());
        Assert.Equal("GRANNY1_1_2B_PC53_DEFAULT", metadata.GetProperty("policy").GetString());
        Assert.Equal("RowVector", metadata.GetProperty("matrixConvention").GetString());
        Assert.Equal("Float32Int32Bits", metadata.GetProperty("scalarEncoding").GetString());
        var p = source.BindFrame.Translation;
        var q = source.BindFrame.Rotation;
        var s = source.BindFrame.ScaleShear;
        AssertBits([p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W, s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33],
            metadata.GetProperty("bindFrameBits"));
        AssertNumeric(source.Translation, metadata.GetProperty("translation"));
        AssertNumeric(source.Rotation, metadata.GetProperty("rotation"));
        var rows = metadata.GetProperty("scaleRows");
        Assert.Equal(source.ScaleRows.Count, rows.GetArrayLength());
        for (var row = 0; row < source.ScaleRows.Count; row++)
        {
            AssertNumeric(source.ScaleRows[row], rows[row]);
        }
    }

    /// <summary>Checks optional numeric domain identity, independent selection metadata and every original scalar bit.</summary>
    /// <param name="source">The original optional channel.</param>
    /// <param name="metadata">Its exact serialized value.</param>
    private static void AssertNumeric(SceneGrannyCurve? source, JsonElement metadata)
    {
        if (source is null)
        {
            Assert.Equal(JsonValueKind.Null, metadata.ValueKind);
            return;
        }

        Assert.Equal(source.Degree, metadata.GetProperty("degree").GetInt32());
        Assert.Equal(source.ComponentCount, metadata.GetProperty("componentCount").GetInt32());
        Assert.Equal(source.KnotSelection.ToString(), metadata.GetProperty("knotSelection").GetString());
        Assert.Equal(BitConverter.SingleToInt32Bits(source.CurveDurationSeconds),
            metadata.GetProperty("curveDurationBits").GetInt32());
        AssertBits(source.Times, metadata.GetProperty("timeBits"));
        AssertBits(source.ControlPoints, metadata.GetProperty("controlBits"));
    }

    /// <summary>Checks signed-zero-safe integer encodings against the retained Float32 data.</summary>
    /// <param name="source">The original scalars.</param>
    /// <param name="values">Serialized signed integer bits.</param>
    private static void AssertBits(IReadOnlyList<float> source, JsonElement values)
    {
        Assert.Equal(source.Select(BitConverter.SingleToInt32Bits),
            values.EnumerateArray().Select(static item => item.GetInt32()));
    }

    /// <summary>Reads one complete little-endian numeric stream through its actual manifest reference.</summary>
    /// <param name="package">The written ZIP.</param>
    /// <param name="channel">The independent native channel.</param>
    /// <param name="field">The stream field.</param>
    /// <returns>Values decoded independently from the writer.</returns>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string field)
    {
        return package.Floats(channel.GetProperty(field).GetProperty("path").GetString()!);
    }

    /// <summary>Samples actual LINEAR/STEP package keys independently and compares every local matrix component.</summary>
    /// <param name="expected">The qualified source sample.</param>
    /// <param name="package">The written ZIP.</param>
    /// <param name="channel">The exact target channel.</param>
    /// <param name="time">The playback instant.</param>
    /// <param name="bound">The separately certified absolute component bound for this instant.</param>
    private static void Compare(Matrix4x4 expected, BlendTestPackage package, JsonElement channel, float time,
        double bound)
    {
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal("Linear", channel.GetProperty("interpolation").GetString());
        var key = 0;
        while (key + 1 < times.Length && time >= times[key + 1])
        {
            key++;
        }

        var amount = key + 1 == times.Length || time <= times[key]
            ? 0
            : ((double)time - times[key]) / ((double)times[key + 1] - times[key]);
        if (channel.TryGetProperty("segmentInterpolations", out var policies) && key < policies.GetArrayLength() &&
            policies[key].GetString() == "Step")
        {
            amount = 0;
        }

        float[] lanes =
        [
            expected.M11, expected.M12, expected.M13, expected.M14,
            expected.M21, expected.M22, expected.M23, expected.M24, expected.M31, expected.M32, expected.M33,
            expected.M34,
            expected.M41, expected.M42, expected.M43, expected.M44
        ];
        for (var lane = 0; lane < 16; lane++)
        {
            var actual = (double)values[key * 16 + lane];
            if (amount > 0)
            {
                actual += (values[(key + 1) * 16 + lane] - actual) * amount;
            }

            Assert.InRange(Math.Abs(actual - lanes[lane]), 0, bound);
        }
    }
}
