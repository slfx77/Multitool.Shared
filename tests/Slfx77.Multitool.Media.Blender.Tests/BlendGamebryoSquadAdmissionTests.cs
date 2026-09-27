// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks Blender admission, lowering, fidelity and metadata of Gamebryo Squad rotations under the Core certificate,
/// with a failing control beside every claim.</summary>
public sealed class BlendGamebryoSquadAdmissionTests
{
    /// <summary>The smallest emitted key interval Blender admits, in seconds at the importer's 32 FPS: 2e-4 frame.</summary>
    private const double MinimumSpacingSeconds = 2e-4 / BlendAnimationAdmission.FramesPerSecond;

    /// <summary>The Xbox 360 estimate policy refuses the whole export with its own reason; the identical document under the PC policy plans.</summary>
    /// <param name="mixed">Includes an earlier legacy clip and translation beside the Squad rotation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void XboxEstimateRefusesWhileThePcPolicyPlans(bool mixed)
    {
        var source = Source(SceneGamebryoSquadPolicy.Xbox360Estimate, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);

        var error = Assert.Throws<NotSupportedException>(() => BlendAdmission.Plan(source,
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token));

        Assert.Contains("Squad", error.Message, StringComparison.Ordinal);
        Assert.Contains("Xbox 360", error.Message, StringComparison.Ordinal);
        Assert.Equal(SceneGamebryoSquadPolicy.Xbox360Estimate, source.Animations[^1].TransformTracks[^1].GamebryoSquadPolicy);
        Assert.Equal(mixed ? 2 : 1, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
        // Control: the identical values under the PC policy plan, with the Squad row.
        var control = Source(SceneGamebryoSquadPolicy.PcFloat32, mixed);
        SceneValidation.ValidateStructure(control, token);
        var plan = BlendAdmission.Plan(control, BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token);
        Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == BlendReasonCodes.AnimationGamebryoSquad);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>A caller-created package request cannot bypass the Xbox 360 refusal or leave an incomplete archive; the PC policy builds a manifest.</summary>
    [Fact]
    public async Task DirectPackageRequestRefusesTheXboxPolicyBeforeOutput()
    {
        using var tree = new BlendTestTree();
        var source = Source(SceneGamebryoSquadPolicy.Xbox360Estimate, mixed: true);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var request = new BlenderPackageRequest(source, BlendTestDocuments.Options(), new ModelFidelityReport([], token), []);
        var path = Path.Combine(tree.OutputDirectory, "unsupported-squad.zip");

        var manifestError = Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token));

        Assert.Contains("Xbox 360", manifestError.Message, StringComparison.Ordinal);
        Assert.Equal(manifestError.Message, writeError.Message);
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        // Control: the same request path admits the PC policy.
        var control = new BlenderPackageRequest(Source(SceneGamebryoSquadPolicy.PcFloat32, mixed: true), BlendTestDocuments.Options(),
            new ModelFidelityReport([], token), []);
        _ = BlenderPackageWriter.BuildManifest(control, token);
    }

    /// <summary>A PC Float32 Squad track plans and packages as the certificate's own LINEAR keys, reports the certificate's
    /// bound, retains its declaration, and Blender's normalized component interpolation of those keys stays within every
    /// leaf's own bound against the sampler.</summary>
    [Fact]
    public async Task PcSquadPackagesTheCertificateKeysWithItsBound()
    {
        var track = SegmentTrack();
        var source = Document([new("segment", [], transformTracks: [track])]);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        Assert.True(analysis.IsSupported, analysis.Reason);
        var (interpolation, times, values) = SceneGamebryoSquadCertificate.Emit(track, token);
        Assert.Equal(SceneInterpolation.Linear, interpolation);
        Assert.True(times.Length > 2, "a 120-degree segment converts to more than its two source keys");
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == BlendReasonCodes.AnimationGamebryoSquad);
        Assert.Equal("animation/transform-tracks/0/rotation", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.NotNull(row.Bounds);
        Assert.Equal("Gamebryo Squad rotation", row.Bounds.Domain);
        Assert.Equal("degrees", row.Bounds.Unit);
        Assert.Equal(.1, row.Bounds.MaximumError);
        Assert.Equal(analysis.MaximumErrorDegrees, row.Bounds.ObservedError);
        Assert.True(row.Bounds.IsWithinLimit);
        // Control: the row carries this track's own certificate, not a constant; another admitted track certifies differently.
        Assert.NotEqual(SceneGamebryoSquadCertificate.Analyze(ReceiptTrack(4), token).MaximumErrorDegrees, row.Bounds.ObservedError);

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("Rotation", channel.GetProperty("property").GetString());
        Assert.Equal("Linear", channel.GetProperty("interpolation").GetString());
        Assert.False(channel.TryGetProperty("rotationCurve", out _));
        var packagedTimes = Read(package, channel, "times");
        var packagedValues = Read(package, channel, "values");
        Assert.Equal(times, packagedTimes);
        Assert.Equal(values, packagedValues);
        var declaration = Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        AssertDeclaration(track, declaration);

        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        Assert.Equal(leaves.Count + 1, packagedTimes.Length);
        var shiftedExceeds = false;
        for (var leaf = 0; leaf < leaves.Count; leaf++)
        {
            var (start, stop, errorRadians) = leaves[leaf];
            Assert.Equal(start, packagedTimes[leaf]);
            Assert.Equal(stop, packagedTimes[leaf + 1]);
            for (var step = 1; step < 8; step++)
            {
                var time = (float)(start + ((double)stop - start) * step / 8);
                if (!(time > start && time < stop)) continue;
                var played = Nlerp(packagedTimes, packagedValues, time);
                var error = AngularRadians(Unit(SceneGamebryoSquad.Sample(track, time, token)), played);
                Assert.True(error <= errorRadians, $"leaf {leaf} [{start:R}, {stop:R}] at {time:R}: nlerp error {error} exceeds {errorRadians}");
                // Control: the same comparison one leaf width later is not within the leaf's bound somewhere.
                var shifted = (float)Math.Min(1, time + ((double)stop - start));
                shiftedExceeds |= AngularRadians(Unit(SceneGamebryoSquad.Sample(track, shifted, token)), played) > errorRadians;
            }
        }
        Assert.True(shiftedExceeds, "a one-leaf time shift never exceeded a leaf bound, so the playback check cannot discriminate");
        Assert.Equal(SceneInterpolation.GamebryoSquad, track.Interpolation);
        Assert.Equal(SceneGamebryoSquadPolicy.PcFloat32, track.GamebryoSquadPolicy);
        Assert.Same(track, source.Animations[0].TransformTracks[0]);

        // Control: the identical values under the Xbox 360 estimate policy refuse.
        var xbox = Document([new("segment", [], transformTracks: [SegmentTrack(SceneGamebryoSquadPolicy.Xbox360Estimate)])]);
        var refusal = await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, xbox));
        Assert.Contains("Xbox 360", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>A single Squad key stays one held STEP key, the certificate's normalized key.</summary>
    [Fact]
    public async Task SingleSquadKeyIsAHeldStepKey()
    {
        var segment = SegmentTrack();
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [.375f], segment.Values.Take(12),
            SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);
        var source = Document([new("held", [], transformTracks: [track], durationSeconds: 2)]);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var (interpolation, times, values) = SceneGamebryoSquadCertificate.Emit(track, token);
        Assert.Equal(SceneInterpolation.Step, interpolation);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        Assert.Equal(times, Read(package, channel, "times"));
        Assert.Equal(values, Read(package, channel, "values"));
        Assert.Equal([.375f], times);
    }

    /// <summary>Emitted keys closer than twice Blender's F-curve search threshold refuse the export although the certificate
    /// admits the track; the same track on a longer timeline admits.</summary>
    /// <param name="fixture">A synthetic track with a two-ulp final segment, or the RE-24 receipt at its authored timing, whose
    /// threshold-straddling box leaves are 2^-15 of its 0.1333-second segment (about 1.3e-4 frame).</param>
    [Theory]
    [InlineData("very short segment")]
    [InlineData("receipt")]
    public async Task KeysCloserThanTwiceTheSearchThresholdRefuse(string fixture)
    {
        var track = fixture == "receipt" ? ReceiptTrack(1) : ShortSegmentTrack(longer: false);
        var control = fixture == "receipt" ? ReceiptTrack(4) : ShortSegmentTrack(longer: true);
        var token = TestContext.Current.CancellationToken;
        var source = Document([new("close", [], transformTracks: [track])]);
        SceneValidation.ValidateStructure(source, token);
        // The certificate admits the track: the refusal is Blender's key spacing, not the angular proof.
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        Assert.True(analysis.IsSupported, analysis.Reason);
        Assert.Contains(SceneGamebryoSquadCertificate.Leaves(track, token), leaf => (double)leaf.Stop - leaf.Start < MinimumSpacingSeconds);
        using var tree = new BlendTestTree();

        var error = await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, source));
        Assert.Contains("closer than", error.Message, StringComparison.Ordinal);
        Assert.Contains("frame", error.Message, StringComparison.Ordinal);
        var request = new BlenderPackageRequest(source, BlendTestDocuments.Options(), new ModelFidelityReport([], token), []);
        Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "close.zip"), cancellationToken: token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));

        // Control: the same keys and inner points on a longer timeline keep every interval at least 2e-4 frame and admit.
        Assert.DoesNotContain(SceneGamebryoSquadCertificate.Leaves(control, token), leaf => (double)leaf.Stop - leaf.Start < MinimumSpacingSeconds);
        var admitted = Document([new("close", [], transformTracks: [control])]);
        var plan = await BlendTestWriter.PlanAsync(tree, admitted);
        Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == BlendReasonCodes.AnimationGamebryoSquad);
    }

    /// <summary>A controller-clocked Squad track admits: its certificate keys are retimed as a LINEAR quaternion source, its
    /// policy and inner points remain in metadata, and retimed playback stays within the clock row's combined bound.</summary>
    [Fact]
    public async Task ClockedSquadAdmitsWithItsPolicyRetained()
    {
        var clock = new SceneAnimationClock(.5f, 0, 0, 1, SceneAnimationCycle.Clamp);
        var track = SegmentTrack(clock: clock);
        var source = Document([new("clocked", [], transformTracks: [track], durationSeconds: 2)]);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var squad = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == BlendReasonCodes.AnimationGamebryoSquad);
        Assert.Equal(ModelFidelityOutcome.Approximated, squad.Outcome);
        var retiming = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/transform-tracks/0/0/clock-retiming");
        Assert.Equal(BlendReasonCodes.AnimationClockCurves, retiming.ReasonCode);
        Assert.NotNull(retiming.Bounds);
        Assert.Equal("degrees", retiming.Bounds.Unit);
        var combined = retiming.Bounds.ObservedError ?? throw new InvalidOperationException("The clock row has no observed bound.");
        Assert.InRange(combined, squad.Bounds!.ObservedError!.Value, .1);

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("Linear", channel.GetProperty("interpolation").GetString());
        Assert.False(channel.TryGetProperty("rotationCurve", out _));
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal(0, times[0]);
        Assert.Equal(2, times[^1]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var maximum = 0d;
        for (var index = 0; index <= 256; index++)
        {
            var time = (float)(2d * index / 256);
            evaluator.EvaluateClip(pose, 0, time, token);
            Assert.True(Matrix4x4.Decompose(pose.LocalMatrices.Span[0], out _, out var expected, out _));
            var played = Nlerp(times, values, time);
            var degrees = BlendQuaternionPolynomialTests.AngleDegrees(expected, new((float)played[0], (float)played[1], (float)played[2], (float)played[3]));
            maximum = Math.Max(maximum, degrees);
            Assert.InRange(degrees, 0, combined);
        }
        // Control: without the clock the same output times sample the source twice as fast and leave the bound.
        var unclocked = 0d;
        for (var index = 0; index <= 128; index++)
        {
            var time = (float)(1d * index / 128);
            var played = Nlerp(times, values, time);
            unclocked = Math.Max(unclocked, AngularRadians(Unit(SceneGamebryoSquad.Sample(SegmentTrack(), time, token)), played) * 180 / Math.PI);
        }
        Assert.True(unclocked > combined, $"ignoring the clock stays within {combined} degrees ({unclocked}), so the check cannot discriminate");
        TestContext.Current.TestOutputHelper?.WriteLine($"Clocked Squad measured maximum {maximum:G9} degrees against the combined bound {combined:G9}.");

        var declaration = Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        AssertDeclaration(track, declaration);
        BlendClockAnimationTests.AssertClock(clock, declaration.GetProperty("clock"));
        Assert.Same(clock, track.Clock);
        Assert.Equal(SceneGamebryoSquadPolicy.PcFloat32, track.GamebryoSquadPolicy);
    }

    /// <summary>Checks the retained source declaration: interpolation, policy and the original inner points in key order.</summary>
    /// <param name="track">The original Squad track.</param>
    /// <param name="declaration">The persisted channel declaration.</param>
    internal static void AssertDeclaration(SceneTransformTrack track, JsonElement declaration)
    {
        Assert.Equal("GamebryoSquad", declaration.GetProperty("interpolation").GetString());
        Assert.Equal("transform-tracks", declaration.GetProperty("sourceDomain").GetString());
        Assert.Equal("Rotation", declaration.GetProperty("property").GetString());
        Assert.Equal(track.GamebryoSquadPolicy.ToString(), declaration.GetProperty("gamebryoSquadPolicy").GetString());
        var inner = declaration.GetProperty("gamebryoSquadInnerPoints").EnumerateArray().Select(static value => value.GetSingle()).ToArray();
        Assert.Equal(InnerPoints(track), inner);
    }

    /// <summary>Creates a 120-degree segment about Z over one second whose inner points turn 30 degrees about X either way.</summary>
    /// <param name="policy">The declared nested normalization policy.</param>
    /// <param name="clock">An optional controller clock.</param>
    /// <returns>A structurally valid two-key Squad track, the first segment of Media's "three-key 120" fixture.</returns>
    internal static SceneTransformTrack SegmentTrack(SceneGamebryoSquadPolicy policy = SceneGamebryoSquadPolicy.PcFloat32,
        SceneAnimationClock? clock = null) =>
        new(0, SceneTransformProperty.Rotation, [0, 1], Triples([Quaternion.Identity, new(0, 0, 0.8660254f, 0.5f)], MathF.PI / 6),
            SceneInterpolation.GamebryoSquad, clock, gamebryoSquadPolicy: policy);

    /// <summary>Creates the first two RE-24 receipt keys and inner points, converting receipt WXYZ to XYZW only, on a timeline
    /// scaled by an exact power of two.</summary>
    /// <param name="timeScale">One for the authored timing; a power of two keeps the scaled time exact.</param>
    /// <returns>The receipt track.</returns>
    /// <remarks>RE-24 re24_oracle.json control sneak2hhattackspin.kf block85, source SHA256
    /// 57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c, as Media's <c>ModelGlbGamebryoSquadTests</c> copies it.</remarks>
    internal static SceneTransformTrack ReceiptTrack(float timeScale) => new(0, SceneTransformProperty.Rotation, [0, F(1040746633u) * timeScale],
    [
        F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
        F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
        F(3200511766u), 0, 0, F(3211559774u),
        F(1060439283u), F(2147483648u), 0, F(3207922931u),
        F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u),
        F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u)
    ], SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);

    /// <summary>Retains each key's incoming then outgoing inner point, as the metadata writes them.</summary>
    /// <param name="track">The Squad track.</param>
    /// <returns>Eight components per key.</returns>
    internal static float[] InnerPoints(SceneTransformTrack track)
    {
        var result = new List<float>();
        for (var offset = 0; offset + 12 <= track.Values.Count; offset += 12)
        {
            for (var component = 0; component < 4; component++) result.Add(track.Values[offset + component]);
            for (var component = 8; component < 12; component++) result.Add(track.Values[offset + component]);
        }
        return [.. result];
    }

    /// <summary>Plays LINEAR quaternion keys as Blender does: component interpolation, then normalization, in double.</summary>
    /// <param name="times">Strictly increasing key seconds.</param>
    /// <param name="values">Four XYZW components per key.</param>
    /// <param name="time">The sample time; outside the keys the end key is held.</param>
    /// <returns>The normalized interpolated quaternion.</returns>
    internal static double[] Nlerp(IReadOnlyList<float> times, IReadOnlyList<float> values, float time)
    {
        if (time <= times[0]) return Unit([values[0], values[1], values[2], values[3]]);
        var last = times.Count - 1;
        if (time >= times[last]) return Unit([values[last * 4], values[last * 4 + 1], values[last * 4 + 2], values[last * 4 + 3]]);
        var index = 0;
        while (times[index + 1] < time) index++;
        var amount = ((double)time - times[index]) / ((double)times[index + 1] - times[index]);
        var result = new double[4];
        for (var component = 0; component < 4; component++)
            result[component] = values[index * 4 + component] + amount * ((double)values[(index + 1) * 4 + component] - values[index * 4 + component]);
        return Unit(result);
    }

    /// <summary>Measures the sign-independent SO(3) angle between two quaternions in radians.</summary>
    /// <param name="a">The first quaternion.</param>
    /// <param name="b">The second quaternion.</param>
    /// <returns>The rotation angle between them.</returns>
    internal static double AngularRadians(double[] a, double[] b)
    {
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
        var norms = Math.Sqrt((a[0] * a[0] + a[1] * a[1] + a[2] * a[2] + a[3] * a[3]) * (b[0] * b[0] + b[1] * b[1] + b[2] * b[2] + b[3] * b[3]));
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / norms, 0, 1));
    }

    /// <summary>Normalizes a Float32 quaternion in double.</summary>
    /// <param name="value">The quaternion.</param>
    /// <returns>Its unit XYZW components.</returns>
    private static double[] Unit(Quaternion value) => Unit([value.X, value.Y, value.Z, value.W]);

    /// <summary>Normalizes a four-vector in double.</summary>
    /// <param name="value">The vector.</param>
    /// <returns>The unit vector.</returns>
    private static double[] Unit(double[] value)
    {
        var length = Math.Sqrt(value[0] * value[0] + value[1] * value[1] + value[2] * value[2] + value[3] * value[3]);
        return [value[0] / length, value[1] / length, value[2] / length, value[3] / length];
    }

    /// <summary>Creates a three-key track whose last segment is two Float32 steps long, or a quarter second for the control.</summary>
    /// <param name="longer">Whether the final segment is the admitted quarter-second control.</param>
    /// <returns>A Squad track whose inner points equal its keys, as Media's "tiny segment" fixture.</returns>
    private static SceneTransformTrack ShortSegmentTrack(bool longer)
    {
        var second = new Quaternion(0, 0, 0.5f, 0.8660254f);
        Quaternion[] keys = [Quaternion.Identity, second, Quaternion.Multiply(second, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.01f * MathF.PI / 180))];
        return new(0, SceneTransformProperty.Rotation, [0, 1, longer ? 1.25f : MathF.BitIncrement(MathF.BitIncrement(1))],
            Triples(keys, 0), SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);
    }

    /// <summary>Forms incoming/key/outgoing triples whose inner points are the keys turned about X by the given angle either way.</summary>
    /// <param name="keys">The keys.</param>
    /// <param name="angle">The inner-point turn in radians; zero repeats the key.</param>
    /// <returns>Twelve components per key.</returns>
    private static float[] Triples(Quaternion[] keys, float angle)
    {
        var values = new float[keys.Length * 12];
        for (var index = 0; index < keys.Length; index++)
        {
            var incoming = angle == 0 ? keys[index] : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle));
            var outgoing = angle == 0 ? keys[index] : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle));
            Write(values, index * 12, incoming);
            Write(values, index * 12 + 4, keys[index]);
            Write(values, index * 12 + 8, outgoing);
        }
        return values;
    }

    /// <summary>Writes one XYZW quaternion into a value array.</summary>
    /// <param name="values">The value array.</param>
    /// <param name="offset">The first component's index.</param>
    /// <param name="value">The quaternion.</param>
    private static void Write(float[] values, int offset, Quaternion value)
    {
        values[offset] = value.X; values[offset + 1] = value.Y; values[offset + 2] = value.Z; values[offset + 3] = value.W;
    }

    /// <summary>Creates a triangle with identity Squad inner/key triples under an explicit source policy.</summary>
    /// <param name="policy">The unchanged original arithmetic policy.</param>
    /// <param name="mixed">Whether an ordinary channel precedes and accompanies the Squad rotation.</param>
    /// <returns>A structurally valid source independent of Blender animation capabilities.</returns>
    private static ModelDocument Source(SceneGamebryoSquadPolicy policy, bool mixed)
    {
        float[] triples =
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1
        ];
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], triples,
            SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: policy);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("same", [], transformTracks: mixed ? [translation, rotation] : [rotation]);
        SceneAnimation[] clips = mixed
            ? [new("same", [], transformTracks: [translation]), clip] : [clip];
        return BlendTestDocuments.Single(animations: clips,
            nodes: [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)]);
    }

    /// <summary>Builds a unit-scale source with one mesh owner, so the pose evaluator's local rotation is the channel's orientation.</summary>
    /// <param name="clips">The clips.</param>
    /// <returns>A document with explicit units and basis.</returns>
    private static ModelDocument Document(SceneAnimation[] clips) => BlendTestDocuments.Single(animations: clips,
        nodes: [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
        units: new(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);

    /// <summary>Reads a serialized Float32 stream independently of conversion.</summary>
    /// <param name="package">The written package.</param>
    /// <param name="channel">The channel manifest.</param>
    /// <param name="property">The stream property name.</param>
    /// <returns>The stream values.</returns>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property) =>
        package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);

    /// <summary>Reinterprets an independent receipt's Float32 bits without decimal conversion.</summary>
    /// <param name="bits">The IEEE 754 bits.</param>
    /// <returns>The Float32 value.</returns>
    private static float F(uint bits) => BitConverter.UInt32BitsToSingle(bits);
}
