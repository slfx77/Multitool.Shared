// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks the Gamebryo Squad GLB certificate against the public PC Float32 sampler through actual GLB
///     publication, per accepted leaf, with a failing control beside every claim.
/// </summary>
/// <remarks>
///     The certificate is Core's public <see cref="SceneGamebryoSquadCertificate" />. Its internal rounding-bound check
///     moved with it to Core's <c>SceneGamebryoSquadCertificateTests</c>, the only project that can reach that member.
/// </remarks>
public sealed class ModelGlbGamebryoSquadTests
{
    private const double MaximumDegrees = 0.1;
    private const int RandomClassCount = 500;
    private const int AcceptedClassCount = 24;
    private static readonly double FirstThreshold = 0.9152119755744934f;
    private static readonly double SecondThreshold = 0.6521196961402893f;

    /// <summary>
    ///     Slerp between the published keys follows the sampler's direction within every leaf's own bound and the row's
    ///     bound, and not the textbook Squad.
    /// </summary>
    /// <param name="fixture">The source track shape.</param>
    [Theory]
    [InlineData("receipt")]
    [InlineData("three-key 120")]
    [InlineData("thresholds")]
    [InlineData("tiny segment")]
    [InlineData("segment choice")]
    [InlineData("threshold-adjacent key")]
    public async Task PublishedPlaybackFollowsTheSamplerWithinEveryLeafBound(string fixture)
    {
        var track = Fixture(fixture);
        var source = Document(track);
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.NotNull(row.Bounds);
        var observed = row.Bounds.ObservedError ??
                       throw new InvalidOperationException("The converted row has no observed bound.");
        Assert.InRange(observed, 0, MaximumDegrees);
        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        var directory = Directory.CreateTempSubdirectory("multitool-squad-playback-").FullName;
        try
        {
            var path = Path.Combine(directory, "squad.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            var keys = ReadKeys(path, out var mode);
            Assert.Equal(AnimationInterpolationMode.LINEAR, mode);
            Assert.Equal(leaves.Count + 1, keys.Length);
            foreach (var time in track.Times)
            {
                Assert.Contains(keys, key => key.Time == time);
            }

            var evaluator = new ScenePoseEvaluator(source, token);
            var pose = evaluator.CreateWorkspace(0, token);
            for (var index = 0; index < leaves.Count; index++)
            {
                var (start, stop, errorRadians) = leaves[index];
                Assert.Equal(start, keys[index].Time);
                Assert.Equal(stop, keys[index + 1].Time);
                Assert.InRange(errorRadians, 0, MaximumDegrees * Math.PI / 180);
                foreach (var time in LeafTimes(start, stop))
                {
                    evaluator.EvaluateClip(pose, 0, time, token);
                    var expected = ToDouble(Quaternion.CreateFromRotationMatrix(pose.LocalMatrices.Span[0]));
                    var error = AngularRadians(expected, Playback(keys, time));
                    Assert.True(error <= errorRadians,
                        $"leaf {index} [{start:R}, {stop:R}] at {time:R}: {error} exceeds {errorRadians}");
                }
            }

            foreach (var time in SampleTimes(track))
            {
                if (time < 0)
                {
                    continue;
                }

                evaluator.EvaluateClip(pose, 0, time, token);
                var expected = ToDouble(Quaternion.CreateFromRotationMatrix(pose.LocalMatrices.Span[0]));
                var error = AngularRadians(expected, Playback(keys, time)) * 180 / Math.PI;
                Assert.InRange(error, 0, MaximumDegrees);
                Assert.InRange(error, 0, observed);
            }

            if (fixture == "three-key 120")
            {
                // Control: exact slerp without the counter-warp or FastNormalize is not what was published.
                var textbook = 0d;
                foreach (var time in SampleTimes(track))
                {
                    if (time < 0)
                    {
                        continue;
                    }

                    textbook = Math.Max(textbook,
                        AngularRadians(Textbook(track, time), Playback(keys, time)) * 180 / Math.PI);
                }

                Assert.True(textbook > MaximumDegrees, $"textbook Squad differs by only {textbook} degrees");
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    ///     Random two-key tracks of near-unit quaternions with arbitrary directions are either refused at the Float32
    ///     time resolution or accepted with every leaf holding against the sampler, and both outcomes occur.
    /// </summary>
    /// <remarks>
    ///     Same seeded generator as Core's rounding-bound check (<c>SceneGamebryoSquadCertificateTests</c>), limited to its
    ///     first tracks for run time. Run 4, whose term 2
    ///     charged the previous leaf's whole box, accepted track 16 with 920 keys and refused the rest. Under the
    ///     point-enclosure
    ///     form of term 2 both outcomes occur; the split depends on the seed and is not a fidelity claim, so it is not pinned.
    [Fact]
    public void RandomNearUnitTracksAreRefusedAtFloat32ResolutionOrCertifiedPerLeaf()
    {
        var token = TestContext.Current.CancellationToken;
        var random = new Random(20260926);
        var refused = 0;
        var accepted = 0;
        for (var index = 0; index < RandomClassCount; index++)
        {
            var track = RandomNearUnitTrack(random);
            var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
            if (!analysis.IsSupported)
            {
                Assert.Contains("Float32 time resolution", analysis.Reason, StringComparison.Ordinal);
                refused++;
                continue;
            }

            Assert.InRange(analysis.MaximumErrorDegrees, 0, MaximumDegrees);
            _ = AssertLeavesFollowSampler(track, $"random track {index}", token);
            accepted++;
        }

        Assert.True(refused > 0, "every random near-unit track was accepted; the refused class is empty");
        Assert.True(accepted > 0, "every random near-unit track was refused; the accepted class is empty");
    }

    /// <summary>
    ///     Unit-norm keys turning at most 120 degrees with inner points within 30 degrees are all accepted, with no
    ///     per-leaf violation against the sampler.
    /// </summary>
    [Fact]
    public void UnitKeysWithBoundedTurnsAndNearInnerPointsAreAcceptedWithoutLeafViolations()
    {
        var token = TestContext.Current.CancellationToken;
        var random = new Random(120);
        var leafCount = 0;
        for (var index = 0; index < AcceptedClassCount; index++)
        {
            var track = RandomUnitBoundedTrack(random);
            var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
            Assert.True(analysis.IsSupported, $"bounded track {index}: {analysis.Reason}");
            Assert.InRange(analysis.MaximumErrorDegrees, 0, MaximumDegrees);
            leafCount += AssertLeavesFollowSampler(track, $"bounded track {index}", token);
        }

        Assert.True(leafCount > AcceptedClassCount);
    }

    /// <summary>
    ///     Checks every accepted leaf of an admitted track: the emitted keys are the leaf ends, and the player's slerp
    ///     between them stays within the leaf's bound against the normalized sampler at 64 inside times plus both ends.
    /// </summary>
    /// <returns>The number of leaves checked.</returns>
    private static int AssertLeavesFollowSampler(SceneTransformTrack track, string name, CancellationToken token)
    {
        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        var (interpolation, times, values) = SceneGamebryoSquadCertificate.Emit(track, token);
        Assert.Equal(SceneInterpolation.Linear, interpolation);
        Assert.Equal(leaves.Count + 1, times.Length);
        var keys = new (float Time, Quaternion Value)[times.Length];
        for (var key = 0; key < times.Length; key++)
        {
            keys[key] = (times[key],
                new Quaternion(values[key * 4], values[key * 4 + 1], values[key * 4 + 2], values[key * 4 + 3]));
        }

        for (var leaf = 0; leaf < leaves.Count; leaf++)
        {
            var (start, stop, errorRadians) = leaves[leaf];
            Assert.Equal(start, keys[leaf].Time);
            Assert.Equal(stop, keys[leaf + 1].Time);
            foreach (var time in LeafTimes(start, stop))
            {
                var expected = ToDouble(SceneGamebryoSquad.Sample(track, time, token));
                var error = AngularRadians(expected, Playback(keys, time));
                Assert.True(error <= errorRadians, $"{name} leaf {leaf} at {time:R}: {error} exceeds {errorRadians}");
            }
        }

        return leaves.Count;
    }

    /// <summary>The two Float32 warp branches are one cubic in exact arithmetic; a perturbed cubic is not.</summary>
    [Fact]
    public void CounterWarpBranchesAgreeInExactArithmetic()
    {
        var random = new Random(24);
        var worst = 0d;
        var control = 0d;
        for (var index = 0; index < 10_000; index++)
        {
            var k = random.NextDouble() * 3;
            var x = random.NextDouble();
            worst = Math.Max(worst, Math.Abs(CounterWarp(x, k) + CounterWarp(1 - x, k) - 1));
            control = Math.Max(control, Math.Abs(PerturbedWarp(x, k) + PerturbedWarp(1 - x, k) - 1));
        }

        Assert.InRange(worst, 0, 1e-12);
        Assert.True(control > 1e-12);
    }

    /// <summary>
    ///     The Float32 outer weight never exceeds one half over every Float32 fraction near the middle, and reaches it
    ///     exactly.
    /// </summary>
    [Fact]
    public void OuterWeightNeverExceedsOneHalfInFloat32()
    {
        var count = 0;
        var reachesHalf = false;
        for (var u = 0.25f; u <= 0.75f; u = MathF.BitIncrement(u))
        {
            var weight = 2f * u * (1f - u);
            if (weight > 0.5f)
            {
                Assert.Fail($"u = {u:R} gives {weight:R}");
            }

            reachesHalf |= weight == 0.5f;
            count++;
        }

        Assert.True(count > 8_000_000);
        var random = new Random(7);
        for (var index = 0; index < 10_000; index++)
        {
            var u = (float)(random.NextDouble() * 0.25);
            if (index % 2 == 1)
            {
                u = 1f - u;
            }

            var weight = 2f * u * (1f - u);
            if (weight > 0.5f)
            {
                Assert.Fail($"u = {u:R} gives {weight:R}");
            }
        }

        // Control: the bound is tight, so a strictly smaller bound would fail.
        Assert.True(reachesHalf);
    }

    /// <summary>
    ///     Every published key at a source time is the normalized sampler output there, bit for bit, from the preceding
    ///     segment.
    /// </summary>
    /// <param name="fixture">A multi-key source track.</param>
    [Theory]
    [InlineData("three-key 120")]
    [InlineData("tiny segment")]
    [InlineData("segment choice")]
    public void KeysAtSourceTimesAreTheNormalizedSamplerBitForBit(string fixture)
    {
        var track = Fixture(fixture);
        var token = TestContext.Current.CancellationToken;
        var (interpolation, times, values) = SceneGamebryoSquadCertificate.Emit(track, token);
        Assert.Equal(SceneInterpolation.Linear, interpolation);
        foreach (var time in track.Times)
        {
            var index = Array.IndexOf(times, time);
            Assert.True(index >= 0);
            var expected = RoundNormalized(SceneGamebryoSquad.Sample(track, time, token));
            for (var c = 0; c < 4; c++)
            {
                Assert.Equal(BitConverter.SingleToUInt32Bits(Component(expected, c)),
                    BitConverter.SingleToUInt32Bits(values[index * 4 + c]));
            }
        }

        if (fixture == "segment choice")
        {
            // Control: the following segment's own start differs from the preceding segment's end at the internal key.
            var index = Array.IndexOf(times, 1f);
            Assert.Equal(0u, BitConverter.SingleToUInt32Bits(values[index * 4 + 3]));
            var following = Track([1, 2], [.. track.Values.Skip(12)]);
            Assert.True(RoundNormalized(SceneGamebryoSquad.Sample(following, 1, token)).W > 0);
        }
    }

    /// <summary>
    ///     The Xbox 360 policy, which used to refuse with its own code, converts under the certificate: its row is the
    ///     Xbox certificate's bound, names the largest hardware-estimate term, and its lowered keys are the normalized
    ///     unit-normalization center sampler outputs bit for bit. Control: the identical values under the PC policy certify to
    ///     a
    ///     different bound with the PC wording, so the policy selects both the sampler and the term.
    /// </summary>
    [Fact]
    public void XboxPolicyConvertsUnderTheEstimateTerm()
    {
        var pc = Fixture("receipt");
        var xbox = new SceneTransformTrack(0, SceneTransformProperty.Rotation, pc.Times, pc.Values,
            SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.Xbox360Estimate);
        var token = TestContext.Current.CancellationToken;
        var limitations = new List<string>();
        var row = ModelGltfGamebryoSquadRotation.Plan(xbox, 3, 2, new ModelGltfSplineBudget(), limitations, token);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("animation.gamebryo-squad-converted", row.ReasonCode);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 3), row.Target);
        Assert.Equal("animation/transform-tracks/2/interpolation", row.FeatureId);
        Assert.Empty(limitations);
        Assert.NotNull(row.Bounds);
        Assert.True(row.Bounds.IsWithinLimit);
        var analysis = SceneGamebryoSquadCertificate.Analyze(xbox, token);
        Assert.Equal(analysis.MaximumErrorDegrees, row.Bounds.ObservedError);
        Assert.True(analysis.MaximumEstimateRadians > 0,
            "the receipt's outer-blend inputs are apart, so its estimate term is positive");
        Assert.InRange(analysis.MaximumEstimateRadians, 0, analysis.MaximumErrorRadians);
        Assert.Contains(analysis.MaximumEstimateDegrees.ToString("G3", CultureInfo.InvariantCulture) + " degrees",
            row.Description, StringComparison.Ordinal);
        var lowered = ModelGltfGamebryoSquadRotation.Lower(xbox, token);
        Assert.Equal(SceneInterpolation.Linear, lowered.Interpolation);
        Assert.Equal(analysis.KeyCount, lowered.Times.Count);
        for (var index = 0; index < lowered.Times.Count; index++)
        {
            var expected = RoundNormalized(SceneGamebryoSquad.Sample(xbox, lowered.Times[index], token));
            for (var c = 0; c < 4; c++)
            {
                Assert.Equal(BitConverter.SingleToUInt32Bits(Component(expected, c)),
                    BitConverter.SingleToUInt32Bits(lowered.Values[index * 4 + c]));
            }
        }

        // Control: the identical values under the PC policy certify the Blow sampler, with a different bound and wording.
        var control = ModelGltfGamebryoSquadRotation.Plan(pc, 3, 2, new ModelGltfSplineBudget(), [], token);
        Assert.Equal(ModelFidelityOutcome.Approximated, control.Outcome);
        Assert.Equal("animation.gamebryo-squad-converted", control.ReasonCode);
        Assert.NotEqual(control.Bounds!.ObservedError, row.Bounds.ObservedError);
        Assert.DoesNotContain("Xbox 360", control.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The Xbox 360 SpecialIdle_AreaEffect rotation of <c>effects/nv/secanimfx.nif</c> (sample 0198, from the dump's
    ///     Float32 bits) plans through the GLB writer as the converted row: the certificate's bound, naming a
    ///     hardware-estimate term
    ///     of at most 1e-5 degrees. The writer publishes the certificate's four LINEAR keys with the Xbox 360 policy in
    ///     metadata.
    ///     Control: the same keys with their inner points turned 60 degrees about X either way plan with their own term, above
    ///     1e-3
    ///     degrees, which the SpecialIdle row does not state, so the row reads the track's own term rather than a constant.
    /// </summary>
    [Fact]
    public async Task SecanimfxSpecialIdleConvertsUnderTheEstimateTerm()
    {
        var track = SpecialIdleTrack(0);
        var token = TestContext.Current.CancellationToken;
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        Assert.True(analysis.IsSupported, analysis.Reason);
        Assert.Equal(4, analysis.KeyCount);
        Assert.InRange(analysis.MaximumEstimateDegrees, 0, 1e-5);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, Document(track));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.NotNull(row.Bounds);
        Assert.Equal(analysis.MaximumErrorDegrees, row.Bounds.ObservedError);
        Assert.Contains("Xbox 360 estimate policy", row.Description, StringComparison.Ordinal);
        Assert.Contains(analysis.MaximumEstimateDegrees.ToString("G3", CultureInfo.InvariantCulture) + " degrees",
            row.Description, StringComparison.Ordinal);
        var directory = Directory.CreateTempSubdirectory("multitool-squad-secanimfx-").FullName;
        try
        {
            var path = Path.Combine(directory, "secanimfx.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            var keys = ReadKeys(path, out var mode);
            Assert.Equal(AnimationInterpolationMode.LINEAR, mode);
            Assert.Equal(analysis.KeyCount, keys.Length);
            var metadata =
                JsonNode.Parse(ModelRoot.Load(path).GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!;
            var clip = Assert.Single(metadata["clips"]!.AsArray())!;
            var descriptor = Assert.Single(clip["transformTracks"]!.AsArray())!;
            Assert.Equal("Xbox360Estimate", descriptor["gamebryoSquadPolicy"]!.GetValue<string>());
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        // Control: inner points turned either way about X give the same keys a term above 1e-3 degrees, stated in their own row.
        var turned = SpecialIdleTrack(MathF.PI / 3);
        var turnedAnalysis = SceneGamebryoSquadCertificate.Analyze(turned, token);
        Assert.True(turnedAnalysis.IsSupported, turnedAnalysis.Reason);
        Assert.True(turnedAnalysis.MaximumEstimateDegrees > 1e-3,
            $"the turned control's term {turnedAnalysis.MaximumEstimateDegrees} degrees is not above 1e-3");
        var turnedPlan = await Plan(writer, Document(turned));
        var turnedRow = Assert.Single(turnedPlan.Fidelity.Rows,
            row => row.ReasonCode == "animation.gamebryo-squad-converted");
        var turnedTerm = turnedAnalysis.MaximumEstimateDegrees.ToString("G3", CultureInfo.InvariantCulture) +
                         " degrees";
        Assert.Contains(turnedTerm, turnedRow.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(turnedTerm, row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Two keys one Float32 ulp apart with a quarter turn refuse at the Float32 time resolution; the same turn over a
    ///     second converts.
    /// </summary>
    [Fact]
    public void OneUlpSegmentWithAQuarterTurnRefusesAtFloat32Resolution()
    {
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        float[] values =
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            quarter.X, quarter.Y, quarter.Z, quarter.W, quarter.X, quarter.Y, quarter.Z, quarter.W, quarter.X,
            quarter.Y, quarter.Z, quarter.W
        ];
        var token = TestContext.Current.CancellationToken;
        var limitations = new List<string>();
        var row = ModelGltfGamebryoSquadRotation.Plan(Track([1, MathF.BitIncrement(1)], values), 0, 0,
            new ModelGltfSplineBudget(), limitations, token);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("animation.gamebryo-squad-unrepresentable", row.ReasonCode);
        Assert.Contains("Float32 time resolution", row.Description, StringComparison.Ordinal);
        Assert.Single(limitations);
        // Control: the refusal is about time resolution, not the turn.
        var control =
            ModelGltfGamebryoSquadRotation.Plan(Track([0, 1], values), 0, 0, new ModelGltfSplineBudget(), [], token);
        Assert.Equal(ModelFidelityOutcome.Approximated, control.Outcome);
    }

    /// <summary>The direct graph builder refuses an unlowered Squad track under every intent and accepts the lowered one.</summary>
    /// <param name="intent">The existing graph-builder output policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void DirectBuilderRefusesUnloweredSquad(GltfExportIntent intent)
    {
        var track = Fixture("receipt");
        var token = TestContext.Current.CancellationToken;
        var error = Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(Legacy(Document(track)), intent, token));
        Assert.Contains("Squad", error.Message, StringComparison.Ordinal);
        // Control: the certified lowering is what the direct path accepts.
        var lowered = ModelGltfGamebryoSquadRotation.Lower(track, token);
        Assert.Equal(SceneInterpolation.Linear, lowered.Interpolation);
        _ = SceneGltfBuilder.Build(Legacy(Document(lowered)), intent, token);
    }

    /// <summary>Cancellation during admission propagates as cancellation and never becomes a fidelity row.</summary>
    [Fact]
    public void CancellationDuringAnalysisIsNotAFidelityRow()
    {
        var track = Fixture("three-key 120");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var limitations = new List<string>();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGamebryoSquadRotation.Plan(track, 0, 0, new ModelGltfSplineBudget(), limitations,
                cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGamebryoSquadCertificate.Analyze(track, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGamebryoSquadRotation.Lower(track, cancellation.Token));
        Assert.Empty(limitations);
        // Control: a live token yields the row.
        var row = ModelGltfGamebryoSquadRotation.Plan(track, 0, 0, new ModelGltfSplineBudget(), limitations,
            TestContext.Current.CancellationToken);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
    }

    /// <summary>
    ///     The row is Approximated with a bound below the limit, metadata retains the policy, and lowering leaves the
    ///     source arrays untouched.
    /// </summary>
    [Fact]
    public async Task RowAndMetadataRetainThePolicyWithoutTouchingTheSource()
    {
        var track = Fixture("receipt");
        var source = Document(track);
        var times = track.Times;
        var values = track.Values;
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("animation/transform-tracks/0/interpolation", row.FeatureId);
        Assert.NotNull(row.Bounds);
        Assert.Equal("Gamebryo Squad rotation", row.Bounds.Domain);
        Assert.Equal("degrees", row.Bounds.Unit);
        Assert.Equal(MaximumDegrees, row.Bounds.MaximumError);
        var observed = row.Bounds.ObservedError ??
                       throw new InvalidOperationException("The converted row has no observed bound.");
        Assert.True(observed > 0);
        Assert.True(observed < MaximumDegrees);
        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        var directory = Directory.CreateTempSubdirectory("multitool-squad-metadata-").FullName;
        try
        {
            var path = Path.Combine(directory, "squad.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            var graph = ModelRoot.Load(path);
            var keys = ReadKeys(path, out var mode);
            Assert.Equal(AnimationInterpolationMode.LINEAR, mode);
            Assert.Equal(leaves.Count + 1, keys.Length);
            var metadata = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!;
            var clip = Assert.Single(metadata["clips"]!.AsArray())!;
            var descriptor = Assert.Single(clip["transformTracks"]!.AsArray())!;
            Assert.Equal("GamebryoSquad", descriptor["interpolation"]!.GetValue<string>());
            Assert.Equal("PcFloat32", descriptor["gamebryoSquadPolicy"]!.GetValue<string>());
            Assert.Equal("Rotation", descriptor["property"]!.GetValue<string>());
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        // Control: the published keys are derived; the source keeps its own arrays and declarations by reference.
        Assert.Same(track, source.Animations[0].TransformTracks[0]);
        Assert.Same(times, track.Times);
        Assert.Same(values, track.Values);
        Assert.Equal(SceneInterpolation.GamebryoSquad, track.Interpolation);
        Assert.Equal(SceneGamebryoSquadPolicy.PcFloat32, track.GamebryoSquadPolicy);
    }

    /// <summary>
    ///     A Squad track with a controller clock plans to its Approximated row plus the clock rows, keeps its policy
    ///     through the clock stage, and its retimed playback follows the pose evaluator.
    /// </summary>
    [Fact]
    public async Task ControllerClockedSquadTrackIsRetimedAndFollowsTheSampler()
    {
        var clockFree = Fixture("three-key 120");
        var clock = new SceneAnimationClock(0.5f, 0, 0, clockFree.Times[^1], SceneAnimationCycle.Clamp);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, clockFree.Times, clockFree.Values,
            SceneInterpolation.GamebryoSquad, clock, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);
        var source = Document(track);
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var converted =
            Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.Equal(ModelFidelityOutcome.Approximated, converted.Outcome);
        Assert.Equal("animation/transform-tracks/0/interpolation", converted.FeatureId);
        var retimed = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/transform-tracks/0/clock");
        Assert.Equal("animation.clock-retimed", retimed.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Converted, retimed.Outcome);
        var valueRow = Assert.Single(plan.Fidelity.Rows,
            row => row.FeatureId == "animation/transform-tracks/0/clock/value");
        Assert.Equal("animation.clock-value-bounded", valueRow.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Approximated, valueRow.Outcome);
        Assert.NotNull(valueRow.Bounds);
        Assert.Equal("degrees", valueRow.Bounds.Unit);
        var allowance = valueRow.Bounds.ObservedError ??
                        throw new InvalidOperationException("The clock value row has no observed bound.");
        Assert.InRange(allowance, 0, MaximumDegrees);
        var directory = Directory.CreateTempSubdirectory("multitool-squad-clock-").FullName;
        try
        {
            var path = Path.Combine(directory, "squad.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            var graph = ModelRoot.Load(path);
            var keys = ReadKeys(path, out var mode);
            Assert.Equal(AnimationInterpolationMode.LINEAR, mode);
            // Frequency one half over the whole source interval: the output window is twice the source interval.
            var window = 2 * (double)clockFree.Times[^1];
            Assert.Equal(window, keys[^1].Time, 4);
            var evaluator = new ScenePoseEvaluator(source, token);
            var pose = evaluator.CreateWorkspace(0, token);
            for (var index = 0; index <= 4096; index++)
            {
                var time = (float)((window + 0.5) * index / 4096);
                evaluator.EvaluateClip(pose, 0, time, token);
                var expected = ToDouble(Quaternion.CreateFromRotationMatrix(pose.LocalMatrices.Span[0]));
                var error = AngularRadians(expected, Playback(keys, time)) * 180 / Math.PI;
                Assert.InRange(error, 0, MaximumDegrees);
                Assert.InRange(error, 0, allowance);
            }

            var metadata = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!;
            var clip = Assert.Single(metadata["clips"]!.AsArray())!;
            var descriptor = Assert.Single(clip["transformTracks"]!.AsArray())!;
            Assert.Equal("GamebryoSquad", descriptor["interpolation"]!.GetValue<string>());
            Assert.Equal("PcFloat32", descriptor["gamebryoSquadPolicy"]!.GetValue<string>());
            Assert.NotNull(descriptor["clock"]);
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        // Control: the clock-free copy the certificate sees carries the policy; without it the sampler refuses.
        var stripped = new SceneTransformTrack(0, SceneTransformProperty.Rotation, clockFree.Times, clockFree.Values,
            SceneInterpolation.GamebryoSquad);
        Assert.Throws<NotSupportedException>(() => SceneGamebryoSquad.Sample(stripped, 0.5f, token));
        Assert.Same(clock, track.Clock);
    }

    /// <summary>
    ///     Enumerates 64 Float32 times strictly inside a leaf plus both ends; a tiny leaf collapses onto its few
    ///     representable times.
    /// </summary>
    private static IEnumerable<float> LeafTimes(float start, float stop)
    {
        yield return start;
        for (var index = 1; index <= 64; index++)
        {
            var time = (float)(start + ((double)stop - start) * index / 65);
            if (time > start && time < stop)
            {
                yield return time;
            }
        }

        yield return stop;
    }

    /// <summary>Enumerates 4,097 times per segment plus the Float32 neighbors of every key.</summary>
    private static IEnumerable<float> SampleTimes(SceneTransformTrack track)
    {
        var times = track.Times;
        for (var segment = 0; segment + 1 < times.Count; segment++)
        {
            var start = (double)times[segment];
            var duration = times[segment + 1] - start;
            for (var index = 0; index <= 4096; index++)
            {
                yield return (float)(start + duration * index / 4096);
            }
        }

        foreach (var time in times)
        {
            yield return MathF.BitDecrement(time);
            yield return time;
            yield return MathF.BitIncrement(time);
        }
    }

    /// <summary>Reads the single node's rotation sampler keys back through SharpGLTF.</summary>
    private static (float Time, Quaternion Value)[] ReadKeys(string path, out AnimationInterpolationMode mode)
    {
        var graph = ModelRoot.Load(path);
        var animation = Assert.Single(graph.LogicalAnimations);
        var sampler = animation.FindRotationChannel(graph.LogicalNodes[0]).GetRotationSampler();
        mode = sampler.InterpolationMode;
        var keys = sampler.GetLinearKeys().Select(key => (Time: key.Key, key.Value)).ToArray();
        for (var index = 1; index < keys.Length; index++)
        {
            Assert.True(keys[index].Time > keys[index - 1].Time);
        }

        return keys;
    }

    /// <summary>
    ///     Evaluates the player's shortest-path slerp between the published keys in double precision, holding the end
    ///     keys outside.
    /// </summary>
    private static double[] Playback((float Time, Quaternion Value)[] keys, float time)
    {
        if (time <= keys[0].Time)
        {
            return ToDouble(keys[0].Value);
        }

        if (time >= keys[^1].Time)
        {
            return ToDouble(keys[^1].Value);
        }

        var index = 0;
        while (keys[index + 1].Time < time)
        {
            index++;
        }

        var amount = ((double)time - keys[index].Time) / ((double)keys[index + 1].Time - keys[index].Time);
        return Slerp(ToDouble(keys[index].Value), ToDouble(keys[index + 1].Value), amount, true);
    }

    /// <summary>
    ///     Evaluates a textbook Squad: exact slerp of the normalized keys and inner points with no counter-warp and no
    ///     FastNormalize.
    /// </summary>
    private static double[] Textbook(SceneTransformTrack track, float time)
    {
        var times = track.Times;
        if (time <= times[0])
        {
            return Unit(Read(track.Values, 4));
        }

        if (time >= times[^1])
        {
            return Unit(Read(track.Values, (times.Count - 1) * 12 + 4));
        }

        var segment = 0;
        while (times[segment + 1] < time)
        {
            segment++;
        }

        var u = ((double)time - times[segment]) / ((double)times[segment + 1] - times[segment]);
        var first = Unit(Read(track.Values, segment * 12 + 4));
        var second = Unit(Read(track.Values, segment * 12 + 16));
        var outgoing = Unit(Read(track.Values, segment * 12 + 8));
        var incoming = Unit(Read(track.Values, segment * 12 + 12));
        var endpoints = Slerp(first, second, u, false);
        var controls = Slerp(outgoing, incoming, u, false);
        return Slerp(endpoints, controls, 2 * u * (1 - u), false);
    }

    /// <summary>Evaluates the sampler's first-half counter-warp cubic in double.</summary>
    private static double CounterWarp(double x, double k)
    {
        return x * (k + (1 + k * x * (x + x - 3)));
    }

    /// <summary>Evaluates a deliberately wrong cubic whose two branches do not sum to one.</summary>
    private static double PerturbedWarp(double x, double k)
    {
        return x * (k + (1 + k * x * (x + x - 2.9)));
    }

    /// <summary>Normalizes in double exactly as the certificate's key emission does and rounds to Float32.</summary>
    private static Quaternion RoundNormalized(Quaternion raw)
    {
        double x = raw.X, y = raw.Y, z = raw.Z, w = raw.W;
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        return new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
    }

    /// <summary>Slerps two near-unit quaternions in double, optionally flipping the second onto the shorter arc.</summary>
    private static double[] Slerp(double[] a, double[] b, double amount, bool shortest)
    {
        a = Unit(a);
        b = Unit(b);
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
        if (shortest && dot < 0)
        {
            b = [-b[0], -b[1], -b[2], -b[3]];
            dot = -dot;
        }

        var result = new double[4];
        if (dot > 1 - 1e-12)
        {
            for (var c = 0; c < 4; c++)
            {
                result[c] = a[c] + amount * (b[c] - a[c]);
            }

            return Unit(result);
        }

        var theta = Math.Acos(Math.Clamp(dot, -1, 1));
        var sine = Math.Sin(theta);
        var weightA = Math.Sin((1 - amount) * theta) / sine;
        var weightB = Math.Sin(amount * theta) / sine;
        for (var c = 0; c < 4; c++)
        {
            result[c] = weightA * a[c] + weightB * b[c];
        }

        return Unit(result);
    }

    /// <summary>Measures the sign-independent SO(3) angle between two quaternions in radians.</summary>
    private static double AngularRadians(double[] a, double[] b)
    {
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
        var norms = Math.Sqrt((a[0] * a[0] + a[1] * a[1] + a[2] * a[2] + a[3] * a[3]) *
                              (b[0] * b[0] + b[1] * b[1] + b[2] * b[2] + b[3] * b[3]));
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / norms, 0, 1));
    }

    /// <summary>Normalizes a four-vector in double.</summary>
    private static double[] Unit(double[] value)
    {
        var length = Math.Sqrt(value[0] * value[0] + value[1] * value[1] + value[2] * value[2] + value[3] * value[3]);
        return [value[0] / length, value[1] / length, value[2] / length, value[3] / length];
    }

    /// <summary>Reads one XYZW quaternion from a value array as doubles.</summary>
    private static double[] Read(IReadOnlyList<float> values, int offset)
    {
        return [values[offset], values[offset + 1], values[offset + 2], values[offset + 3]];
    }

    /// <summary>Widens a Float32 quaternion to doubles.</summary>
    private static double[] ToDouble(Quaternion value)
    {
        return [value.X, value.Y, value.Z, value.W];
    }

    /// <summary>Reads one component by ordinal.</summary>
    private static float Component(Quaternion value, int index)
    {
        return index switch { 0 => value.X, 1 => value.Y, 2 => value.Z, _ => value.W };
    }

    /// <summary>Builds a random two-key track of near-unit quaternions with arbitrary directions and norms in [0.9, 1.1].</summary>
    private static SceneTransformTrack RandomNearUnitTrack(Random random)
    {
        var values = new float[24];
        for (var quaternion = 0; quaternion < 6; quaternion++)
        {
            double x = random.NextDouble() * 2 - 1,
                y = random.NextDouble() * 2 - 1,
                z = random.NextDouble() * 2 - 1,
                w = random.NextDouble() * 2 - 1;
            var length = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (length < 0.1)
            {
                w = 1;
                length = Math.Sqrt(x * x + y * y + z * z + 1);
            }

            var norm = 0.9 + random.NextDouble() * 0.2;
            values[quaternion * 4] = (float)(x / length * norm);
            values[quaternion * 4 + 1] = (float)(y / length * norm);
            values[quaternion * 4 + 2] = (float)(z / length * norm);
            values[quaternion * 4 + 3] = (float)(w / length * norm);
        }

        return Track([0, 1], values);
    }

    /// <summary>
    ///     Builds a random two-key track of unit keys turning at most 120 degrees, with inner points turned at most 30
    ///     degrees from their keys.
    /// </summary>
    private static SceneTransformTrack RandomUnitBoundedTrack(Random random)
    {
        var first = Quaternion.Normalize(RandomUnit(random));
        var second = Quaternion.Normalize(Quaternion.Multiply(first, RandomTurn(random, 120)));
        Quaternion[] keys = [first, second];
        var values = new float[24];
        for (var index = 0; index < 2; index++)
        {
            Write(values, index * 12, Quaternion.Normalize(Quaternion.Multiply(keys[index], RandomTurn(random, 30))));
            Write(values, index * 12 + 4, keys[index]);
            Write(values, index * 12 + 8,
                Quaternion.Normalize(Quaternion.Multiply(keys[index], RandomTurn(random, 30))));
        }

        return Track([0, 1], values);
    }

    /// <summary>Draws a uniformly random unit quaternion.</summary>
    private static Quaternion RandomUnit(Random random)
    {
        while (true)
        {
            var candidate = new Quaternion((float)(random.NextDouble() * 2 - 1), (float)(random.NextDouble() * 2 - 1),
                (float)(random.NextDouble() * 2 - 1), (float)(random.NextDouble() * 2 - 1));
            var length = candidate.Length();
            if (length is > 0.1f and <= 1f)
            {
                return Quaternion.Normalize(candidate);
            }
        }
    }

    /// <summary>Draws a rotation about a random axis by at most the given number of degrees.</summary>
    private static Quaternion RandomTurn(Random random, double maximumDegrees)
    {
        var axis = Vector3.Normalize(new Vector3((float)(random.NextDouble() * 2 - 1),
            (float)(random.NextDouble() * 2 - 1), (float)(random.NextDouble() * 2 - 1)));
        if (!float.IsFinite(axis.X))
        {
            axis = Vector3.UnitZ;
        }

        return Quaternion.CreateFromAxisAngle(axis, (float)(random.NextDouble() * maximumDegrees * Math.PI / 180));
    }

    /// <summary>Creates the named source track.</summary>
    private static SceneTransformTrack Fixture(string name)
    {
        switch (name)
        {
            case "receipt":
                return ReceiptTrack();
            case "three-key 120":
            {
                Quaternion[] keys =
                [
                    Quaternion.Identity,
                    new(0, 0, 0.8660254f, 0.5f),
                    new(0, 0, 0.5f, -0.8660254f)
                ];
                return Track([0, 1, 2.5f], Triples(keys, MathF.PI / 6));
            }
            case "thresholds":
            {
                Quaternion[] keys = [Quaternion.Identity, new(0, 0.98480775f, 0, 0.17364818f)];
                var midpoint = (1 + 0.17364818) / 2;
                Assert.True(midpoint * midpoint + 0.98480775 * 0.98480775 / 4 < SecondThreshold);
                return Track([0, 1], Triples(keys, MathF.PI / 18));
            }
            case "tiny segment":
            {
                var second = new Quaternion(0, 0, 0.5f, 0.8660254f);
                Quaternion[] keys =
                [
                    Quaternion.Identity, second,
                    Quaternion.Multiply(second, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.01f * MathF.PI / 180))
                ];
                return Track([0, 1, MathF.BitIncrement(MathF.BitIncrement(1))], Triples(keys, 0));
            }
            case "segment choice":
                return Track([0, 1, 2],
                [
                    0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
                    .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f,
                    .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f
                ]);
            case "threshold-adjacent key":
            {
                // The middle key's squared length 1.30394 puts its one-step FastNormalize output on the first threshold
                // (1.30394 * Step(1.30394)^2 = 0.91525), so the previous segment's Float32 evaluation at amount 1
                // (q_0 + (q_1 - q_0), which rounds) and the next segment's point enclosure at amount 0 can sit on
                // different branches: the internal-key deviation D_a is then the branch jump plus rounding, not 2E.
                var scale = MathF.Sqrt(1.30394f);
                Quaternion[] keys =
                [
                    Quaternion.Identity,
                    new(0, 0, 0.70710678f * scale, 0.70710678f * scale),
                    new(0, 0, 0.9659258f, 0.2588190f)
                ];
                Assert.InRange(keys[1].LengthSquared(), 1.3038f, 1.3041f);
                var oneStep = (keys[1].LengthSquared() - 0.9590659737586975f) * -0.5325155854225159f +
                              1.0214351415634155f;
                Assert.InRange(keys[1].LengthSquared() * oneStep * oneStep, FirstThreshold - 1e-4,
                    FirstThreshold + 1e-4);
                return Track([0, 1, 2], Triples(keys, 0));
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(name));
        }
    }

    /// <summary>
    ///     Forms incoming/key/outgoing triples whose inner points are the keys turned about X by the given angle either
    ///     way.
    /// </summary>
    private static float[] Triples(Quaternion[] keys, float angle)
    {
        var values = new float[keys.Length * 12];
        for (var index = 0; index < keys.Length; index++)
        {
            var incoming = angle == 0
                ? keys[index]
                : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle));
            var outgoing = angle == 0
                ? keys[index]
                : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle));
            Write(values, index * 12, incoming);
            Write(values, index * 12 + 4, keys[index]);
            Write(values, index * 12 + 8, outgoing);
        }

        return values;
    }

    /// <summary>Writes one XYZW quaternion into a value array.</summary>
    private static void Write(float[] values, int offset, Quaternion value)
    {
        values[offset] = value.X;
        values[offset + 1] = value.Y;
        values[offset + 2] = value.Z;
        values[offset + 3] = value.W;
    }

    /// <summary>Creates the first two independently recorded keys and inner points, converting receipt WXYZ to XYZW only.</summary>
    /// <remarks>
    ///     Copied from the Core test suite's ReceiptTrack: RE-24 re24_oracle.json control sneak2hhattackspin.kf block85,
    ///     source SHA256 57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c. The Media test project cannot see
    ///     Core test helpers.
    /// </remarks>
    private static SceneTransformTrack ReceiptTrack()
    {
        return Track([0, F(1040746633u)],
        [
            F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
            F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
            F(3200511766u), 0, 0, F(3211559774u),
            F(1060439283u), F(2147483648u), 0, F(3207922931u),
            F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u),
            F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u)
        ]);
    }

    /// <summary>
    ///     Creates the Xbox 360 SpecialIdle_AreaEffect rotation of <c>effects/nv/secanimfx.nif</c> from the dump's Float32
    ///     bits, three keys whose inner points are the keys turned about X by the given angle either way.
    /// </summary>
    /// <remarks>
    ///     Copied from Core's <c>SceneGamebryoSquadCertificateTests.SecanimfxLiteralsHaveANegligibleEstimateTerm</c>, whose
    ///     source is the gate 1b design receipt b_secanimfx_squad_x360.json; zero repeats each key as the retail file does,
    ///     and
    ///     pi/3 is that test's turned control. The Media test project cannot see Core test helpers.
    /// </remarks>
    private static SceneTransformTrack SpecialIdleTrack(float innerTurn)
    {
        var first = new Quaternion(F(0x3F3504F4u), 0, 0, F(0x3F3504F2u));
        var last = new Quaternion(F(0x3F34F53Au), 0, 0, F(0x3F34F538u));
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, F(0x3D088889u), F(0x41055556u)],
            Triples([first, first, last], innerTurn),
            SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.Xbox360Estimate);
    }

    /// <summary>Constructs an explicit PC track without any reader derivation or input normalization.</summary>
    private static SceneTransformTrack Track(float[] times, float[] values)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoSquad,
            gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);
    }

    /// <summary>Reinterprets an independent receipt's Float32 bits without decimal conversion.</summary>
    private static float F(uint bits)
    {
        return BitConverter.UInt32BitsToSingle(bits);
    }

    /// <summary>Uses actual writer admission without emitting or editing a source document.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var preflight =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, preflight, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Strips units and basis so the direct graph builder path is exercised as the older callers use it.</summary>
    private static ModelDocument Legacy(ModelDocument source)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            animations: source.Animations);
    }

    /// <summary>Provides drawable geometry and explicit units/basis around the exact supplied rotation track.</summary>
    private static ModelDocument Document(SceneTransformTrack track)
    {
        return new ModelDocument("synthetic", "squad rotation", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            animations: [new SceneAnimation("clip", [], transformTracks: [track])],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
