// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks native animation package streams, independent channel identities and atomic unsupported admission.</summary>
public sealed class BlendNativeAnimationPackageTests
{
    /// <summary>
    ///     Ordinary numeric channels retain their exact source time and value buffers, including cubic derivative
    ///     triples.
    /// </summary>
    /// <param name="interpolation">The already standard source interpolation policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public async Task OrdinaryTransformChannelsRetainExactNumericStreams(SceneInterpolation interpolation)
    {
        float[] times = [0, .125f, 1.25f];
        float[] values = interpolation == SceneInterpolation.CubicSpline
            ? [0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, -1, -2, -3, -4, -5, -6, 1, 2, 3, 7, 8, 9, 0, 0, 0]
            : [1, 2, 3, -1, -2, -3, 7, 8, 9];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, times, values, interpolation);
        var source = Document([new SceneAnimation("ordinary", [], transformTracks: [track])]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal(0, clip.GetProperty("sourceIndex").GetInt32());
        Assert.Equal("Translation", channel.GetProperty("property").GetString());
        Assert.Equal(0, channel.GetProperty("node").GetInt32());
        Assert.Equal(0, channel.GetProperty("sourceTrack").GetInt32());
        Assert.Equal(0, channel.GetProperty("componentOffset").GetInt32());
        Assert.Equal(3, channel.GetProperty("width").GetInt32());
        Assert.Equal(interpolation.ToString(), channel.GetProperty("interpolation").GetString());
        Assert.Equal(times, Stream(package, channel, "times"));
        Assert.Equal(values, Stream(package, channel, "values"));
        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
    }

    /// <summary>
    ///     Independent Euler axes retain their own keys and interpolation, with constants carried separately rather than
    ///     sampled onto a shared grid.
    /// </summary>
    [Fact]
    public async Task EulerAxesRetainIndependentNumericTimelines()
    {
        var x = new SceneCurve(1, [0, .5f, 2], [0, 1, 5 * MathF.PI]);
        var y = new SceneCurve(1, [0, 1, 2], [.25f, -.5f, .75f], SceneInterpolation.Step);
        var z = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [.375f]);
        var track = new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, x, y, z);
        var source = Document([new SceneAnimation("Euler", [], eulerRotationTracks: [track])]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channels = package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(3, channels.Length);
        Assert.All(channels, channel =>
        {
            Assert.Equal("EulerRotation", channel.GetProperty("property").GetString());
            Assert.Equal(1, channel.GetProperty("node").GetInt32());
            Assert.Equal(1, channel.GetProperty("width").GetInt32());
        });
        var xChannel = Assert.Single(channels, channel => channel.GetProperty("componentOffset").GetInt32() == 0);
        var yChannel = Assert.Single(channels, channel => channel.GetProperty("componentOffset").GetInt32() == 1);
        var zChannel = Assert.Single(channels, channel => channel.GetProperty("componentOffset").GetInt32() == 2);
        Assert.Equal(x.Times, Stream(package, xChannel, "times"));
        Assert.Equal(x.Values, Stream(package, xChannel, "values"));
        Assert.Equal(y.Times, Stream(package, yChannel, "times"));
        Assert.Equal(y.Values, Stream(package, yChannel, "values"));
        Assert.Equal("Step", yChannel.GetProperty("interpolation").GetString());
        Assert.All(Stream(package, zChannel, "values"), value => Assert.Equal(.375f, value));
        Assert.Empty(z.Times);
        Assert.Empty(z.Values);
        Assert.Equal(5 * MathF.PI, x.Values[2]);
    }

    /// <summary>
    ///     Normalized Hermite or TBC endpoint tangents become per-second cubic derivatives without changing source
    ///     arrays.
    /// </summary>
    /// <param name="interpolation">The original normalized-segment policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public async Task SourceTangentsPreserveTheirPolynomial(SceneInterpolation interpolation)
    {
        float[] values = interpolation == SceneInterpolation.Hermite ? [0, 0, 2, 3, 4, 0] : [0, 4];
        var curve = new SceneCurve(1, [0, 2], values, interpolation,
            tbcParameters: interpolation == SceneInterpolation.Tbc
                ? [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(.2f, -.25f, .5f)]
                : null,
            tbcEndpoints: interpolation == SceneInterpolation.Tbc ? new SceneTbcEndpointTangents([2], [3]) : null);
        var source = Document([
            new SceneAnimation("source tangents", [], morphTargetTracks: [new SceneMorphTargetTrack(0, 1, curve)])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal("CubicSpline", channel.GetProperty("interpolation").GetString());
        Assert.Equal([0f, 2], Stream(package, channel, "times"));
        var output = Stream(package, channel, "values");
        Assert.Equal([0f, 0, 1, 1.5f, 4, 0], output);
        for (var index = 0; index <= 32; index++)
        {
            var u = index / 32d;
            var expected = Hermite(0, 4, 2, 3, u);
            var actual = Hermite(output[1], output[4], 2 * output[2], 2 * output[3], u);
            Assert.InRange(Math.Abs(expected - actual), 0, .000001);
        }

        Assert.Equal(values, curve.Values);
        Assert.Equal(interpolation, curve.Interpolation);
        var metadata = package.Root.GetProperty("animations")[0].GetProperty("metadata").GetProperty("channels");
        var declaration = Assert.Single(metadata.EnumerateArray());
        Assert.Equal(interpolation.ToString(), declaration.GetProperty("interpolation").GetString());
    }

    /// <summary>
    ///     Full and scalar morph drivers preserve separate placements and leave unanimated rest weights explicitly
    ///     available.
    /// </summary>
    [Fact]
    public async Task MorphDomainsRetainIndependentNodeAndTargetIdentities()
    {
        var scalar = new SceneCurve(1, [0, .5f, 2], [-1, 2, .25f]);
        var source = Document([
            new SceneAnimation("morphs", [new SceneMorphTrack(0, 3, [0, 2], [0, .5f, 1, 1, -.5f, 2])],
                morphTargetTracks: [new SceneMorphTargetTrack(1, 2, scalar)])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channels = package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray().ToArray();
        var complete = Assert.Single(channels, channel => channel.GetProperty("node").GetInt32() == 0);
        var individual = Assert.Single(channels, channel => channel.GetProperty("node").GetInt32() == 1);
        Assert.Equal("MorphWeights", complete.GetProperty("property").GetString());
        Assert.Equal(3, complete.GetProperty("width").GetInt32());
        Assert.Equal(0, complete.GetProperty("componentOffset").GetInt32());
        Assert.Equal([0f, .5f, 1, 1, -.5f, 2], Stream(package, complete, "values"));
        Assert.Equal("MorphWeights", individual.GetProperty("property").GetString());
        Assert.Equal(1, individual.GetProperty("width").GetInt32());
        Assert.Equal(2, individual.GetProperty("componentOffset").GetInt32());
        Assert.Equal(scalar.Times, Stream(package, individual, "times"));
        Assert.Equal(scalar.Values, Stream(package, individual, "values"));
        Assert.Equal([.625f, .75f, .875f],
            package.Root.GetProperty("nodes")[1].GetProperty("morphWeights").EnumerateArray()
                .Select(value => value.GetSingle()));
        Assert.Equal([.125f, .25f, .375f],
            package.Root.GetProperty("meshes")[0].GetProperty("morphWeights").EnumerateArray()
                .Select(value => value.GetSingle()));
        Assert.NotEqual(complete.GetProperty("sourceDomain").GetString(),
            individual.GetProperty("sourceDomain").GetString());
    }

    /// <summary>Constant and undriven transform declarations preserve rest TRS while only actual drivers become channels.</summary>
    [Fact]
    public async Task ConstantAndNotDrivenChannelsRetainRestAndDuration()
    {
        var constant = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [4, 5, 6]);
        var undriven = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.NotDriven);
        var source = Document([
            new SceneAnimation("constant", [], durationSeconds: 3, transformTracks: [constant, undriven])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = package.Root.GetProperty("animations")[0];
        Assert.Equal(3, clip.GetProperty("durationSeconds").GetSingle());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("Translation", channel.GetProperty("property").GetString());
        Assert.Equal([4f, 5, 6], Stream(package, channel, "values").Take(3));
        Assert.Contains("NotDriven", clip.GetProperty("metadata").GetRawText(), StringComparison.Ordinal);
        Assert.Equal([2f, 3, 4],
            package.Root.GetProperty("nodes")[0].GetProperty("trs").GetProperty("scale").EnumerateArray()
                .Select(value => value.GetSingle()));
        Assert.Empty(constant.Times);
        Assert.Empty(undriven.Values);
    }

    /// <summary>Dropping unsupported legacy clips never renumbers the source indices of supported clips with duplicate names.</summary>
    [Fact]
    public async Task ClipOmissionPreservesOriginalIndicesAndMetadata()
    {
        var timing = new SceneAnimationTiming(24, 4800, "source ticks", SceneValueProvenance.Authored, "authored rate");
        var source = Document([
            new SceneAnimation("same", [], transformTracks: [ClockedRotation()]),
            new SceneAnimation("same", [], "{\"marker\":7}", [Translation()], timing: timing,
                events: [new SceneAnimationEvent(.5f, "voice"), new SceneAnimationEvent(.5f, "voice")]),
            new SceneAnimation("same", [], transformTracks: [Translation()],
                clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp)),
            new SceneAnimation("same", [],
                eulerRotationTracks:
                [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, Scalar(), Scalar(), Scalar())])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        // Clip 0's rotation clock has no Float32 window; clip 2's clip clock plays over its own one-second Clamp window.
        Assert.Equal([1, 2, 3], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Equal(1, clips[1].GetProperty("durationSeconds").GetSingle());
        Assert.All(clips, clip => Assert.Equal("same", clip.GetProperty("name").GetString()));
        Assert.Equal(7, clips[0].GetProperty("extras").GetProperty("marker").GetInt32());
        Assert.Contains("authored rate", clips[0].GetProperty("metadata").GetRawText(), StringComparison.Ordinal);
        Assert.Contains("voice", clips[0].GetProperty("metadata").GetRawText(), StringComparison.Ordinal);
        Assert.Equal(4, source.Animations.Count);
        Assert.Equal(timing, source.Animations[1].Timing);
    }

    /// <summary>One unsupported legacy channel drops its complete clip instead of publishing only its supported translation.</summary>
    [Fact]
    public async Task UnsupportedLegacyChannelDropsWholeClip()
    {
        var source = Document([
            new SceneAnimation("mixed legacy", [], transformTracks: [Translation(), ClockedRotation()])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.CurrentPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        Assert.True(!package.Root.TryGetProperty("animations", out var clips) || clips.GetArrayLength() == 0);
        Assert.DoesNotContain(package.Names, name => name.Contains("animation", StringComparison.Ordinal));
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()).ToArray();
        Assert.All(rows,
            row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b));
        var clip = Assert.Single(rows, row => row.FeatureId == "clip");
        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
    }

    /// <summary>Typed clocks without an authored duration play over their own one-second Clamp window beside a supported clip.</summary>
    /// <param name="kind">The clocked typed declaration.</param>
    [Theory]
    [InlineData("Euler clock")]
    [InlineData("morph spline clock")]
    [InlineData("property clock")]
    public async Task TypedClocksWithoutDurationPlayOverTheirWindow(string kind)
    {
        var source = Document([
            new SceneAnimation("supported", [], transformTracks: [Translation()]),
            TypedClockClip(kind, new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
        ]);
        using var tree = new BlendTestTree();
        var manifest = BlenderPackageWriter.BuildManifest(Request(source), TestContext.Current.CancellationToken);
        Assert.NotNull(manifest);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Equal(1, clips[1].GetProperty("durationSeconds").GetSingle());
    }

    /// <summary>
    ///     Unsupported typed source behavior, here a clock window beyond Float32 time, rejects the whole package even when
    ///     another clip and channel are supported.
    /// </summary>
    /// <param name="failure">The unsupported typed declaration.</param>
    [Theory]
    [InlineData("Euler clock")]
    [InlineData("morph spline clock")]
    [InlineData("property clock")]
    public async Task UnsupportedTypedBehaviorRefusesAtomically(string failure)
    {
        var clip = TypedClockClip(failure, BlendClockAnimationTests.UnrepresentableClock());
        var source = Document([new SceneAnimation("supported", [], transformTracks: [Translation()]), clip]);
        using var tree = new BlendTestTree();
        var request = Request(source);
        var path = Path.Combine(tree.OutputDirectory, "refused.zip");
        var error = Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        Assert.Contains(SceneClockConversion.UnrepresentableWindowMessage, error.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request, path,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Same(clip, source.Animations[1]);
    }

    /// <summary>Builds one clip whose only typed declaration carries the supplied controller clock and no authored duration.</summary>
    /// <param name="kind">Euler clock, morph spline clock or property clock.</param>
    /// <param name="clock">The typed track's clock.</param>
    /// <returns>A clip beside an ordinary translation.</returns>
    private static SceneAnimation TypedClockClip(string kind, SceneAnimationClock clock)
    {
        return new SceneAnimation("mixed typed", [], transformTracks: [Translation()],
            eulerRotationTracks: kind == "Euler clock"
                ? [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, Scalar(), Scalar(), Scalar(), clock)]
                : [],
            morphTargetTracks: kind == "morph spline clock"
                ?
                [
                    new SceneMorphTargetTrack(1, 1, new SceneCurve(1, [], [], SceneInterpolation.BSpline,
                        spline: new SceneBSplineCurve(3, 1, 0, 1, [0f, .25f, .5f, 1])), clock)
                ]
                : [],
            propertyTracks: kind == "property clock"
                ?
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                        new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step),
                        clock)
                ]
                : []);
    }

    /// <summary>Identical native animation packages have identical bytes independent of output path.</summary>
    [Fact]
    public async Task NativeAnimationPackagesRemainDeterministic()
    {
        var source = Document([
            new SceneAnimation("deterministic", [], eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, Scalar(),
                    new SceneCurve(1, [0, .5f, 1], [1, -.5f, .25f], SceneInterpolation.Step), Scalar())
            ])
        ]);
        using var tree = new BlendTestTree();
        using var first = await BlendTestPackage.WriteAsync(tree, source, name: "first.zip");
        using var second = await BlendTestPackage.WriteAsync(tree, source, name: "second.zip");
        Assert.Equal(first.Bytes, second.Bytes);
        Assert.Equal(first.Names, second.Names);
        Assert.All(first.Entries,
            entry => Assert.Equal(BlenderPackageWriter.EntryTimestamp.DateTime, entry.LastWriteTime.DateTime));
        var manifest = JsonSerializer.Deserialize(first.Read("manifest.json"),
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        Assert.NotNull(manifest);
        Assert.Equal(first.Read("manifest.json"),
            JsonSerializer.SerializeToUtf8Bytes(manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest));
    }

    /// <summary>
    ///     Invalid Unicode and oversized source metadata reject publication rather than replacing or truncating original
    ///     events.
    /// </summary>
    /// <param name="oversized">Whether the event exceeds the carrier budget rather than containing malformed UTF-16.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnrepresentableEventMetadataRefusesBeforeOutput(bool oversized)
    {
        var text = oversized ? new string('x', 700_000) : "voice\uD800";
        var source = Document([
            new SceneAnimation("metadata", [], transformTracks: [Translation()],
                events: [new SceneAnimationEvent(.5f, text)])
        ]);
        using var tree = new BlendTestTree();
        var request = Request(source);
        var path = Path.Combine(tree.OutputDirectory, "metadata.zip");
        var error = Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        Assert.Contains(oversized ? "budget" : "Unicode", error.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request, path,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(text, source.Animations[0].Events[0].Text);
    }

    /// <summary>
    ///     Two individually bounded clips cannot evade the package-wide payload budget by splitting their numeric and
    ///     native-key storage.
    /// </summary>
    [Fact]
    public async Task NumericBudgetIsAggregatedAcrossClips()
    {
        const int count = 400_000;
        var times = new float[count];
        var values = new float[count * 3];
        for (var index = 0; index < count; index++)
        {
            times[index] = index / 32f;
        }

        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, times, values);
        var clip = new SceneAnimation("bounded individually", [], transformTracks: [track]);
        var single =
            BlenderPackageWriter.BuildManifest(Request(Document([clip])), TestContext.Current.CancellationToken);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion, single.PackageVersion);
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion, single.EvaluationVersion);
        var source = Document([clip, clip]);
        using var tree = new BlendTestTree();
        var request = Request(source);
        var path = Path.Combine(tree.OutputDirectory, "aggregate.zip");
        var error = Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        Assert.Contains("aggregate", error.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request, path,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(count, track.Times.Count);
        Assert.Equal((count - 1) / 32f, track.Times[^1]);
    }

    /// <summary>
    ///     Adjacent large Float32 key times cannot hold a cubic handle, so that span packages LINEAR inside the cubic buffer
    ///     (<see cref="BlendAnimationCubicBridges" />) with both keys exact. A handle whose time survives but whose nonzero
    ///     value displacement vanishes in Float32 (value 1e7, tangent 0.1 over a third of a second: 0.0333 of the key's
    ///     spacing of 1) is written with a zero derivative and one Approximated <c>native-ordinates</c> row
    ///     (<see cref="BlendAnimationNativeOrdinates" />) instead of refusing. Control: tangent 3.1 (1.033 spacings) survives
    ///     Float32 rounding, so its derivative is packaged unchanged and no row is added.
    /// </summary>
    [Fact]
    public async Task CollapsedNativeCubicHandleTimeBridgesLinearButAnErasedValueIsZeroedAndReported()
    {
        float[] times = [16384, MathF.BitIncrement(16384)];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, times,
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 0], SceneInterpolation.CubicSpline);
        var source = Document([new SceneAnimation("collapsed handle", [], transformTracks: [track])]);
        using (var tree = new BlendTestTree())
        using (var package = await BlendTestPackage.WriteAsync(tree, source))
        {
            var channel =
                Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
            Assert.Equal(["Linear"],
                channel.GetProperty("segmentInterpolations").EnumerateArray().Select(static mode => mode.GetString()));
        }

        Assert.Equal(times, track.Times);

        float[] authored = [0, 0, 0, 1e7f, 0, 0, .1f, 0, 0, 0, 0, 0, 1e7f, 0, 0, 0, 0, 0];
        var erased = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], authored,
            SceneInterpolation.CubicSpline);
        var zeroed = (float[])authored.Clone();
        zeroed[6] = 0;
        var row = await PackageDerivatives(
            Document([new SceneAnimation("erased handle value", [], transformTracks: [erased])]), zeroed);
        Assert.NotNull(row);
        Assert.Equal("animation/transform-tracks/0/0/native-ordinates", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates);
        Assert.InRange(row.Bounds!.ObservedError!.Value, .0333333, .0333334);
        Assert.Equal(.1f, erased.Values[6]);

        float[] surviving = [0, 0, 0, 1e7f, 0, 0, 3.1f, 0, 0, 0, 0, 0, 1e7f, 0, 0, 0, 0, 0];
        var kept = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], surviving,
            SceneInterpolation.CubicSpline);
        Assert.Null(await PackageDerivatives(
            Document([new SceneAnimation("surviving handle value", [], transformTracks: [kept])]), surviving));
    }

    /// <summary>In-range morph key values do not permit a cubic control outside Blender's complete shape-key domain.</summary>
    [Fact]
    public async Task MorphCubicControlOutsideHardDomainRefusesBeforeOutput()
    {
        var curve = new SceneCurve(1, [0, 1], [0, 0, 60, 0, 1, 0], SceneInterpolation.CubicSpline);
        var source = Document([
            new SceneAnimation("overshoot", [], morphTargetTracks: [new SceneMorphTargetTrack(0, 1, curve)])
        ]);
        await RequireRefusalBeforeOutput(source, "shape-key hard domain");
        Assert.Equal([0f, 0, 60, 0, 1, 0], curve.Values);
    }

    /// <summary>Unanimated instance defaults and animated mesh fallback weights must both fit native shape-key bounds.</summary>
    /// <param name="perInstance">Checks the other placement's default instead of the driven placement's mesh defaults.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MorphRestDefaultsOutsideHardDomainRefuseBeforeOutput(bool perInstance)
    {
        var clip = new SceneAnimation("rest weights", [],
            morphTargetTracks: [new SceneMorphTargetTrack(0, 1, Scalar())]);
        var source = Document([clip], perInstance ? [11, 0, 0] : null,
            perInstance ? null : [-11, 0, 0]);
        await RequireRefusalBeforeOutput(source, "shape-key hard domain");
    }

    /// <summary>Cancellation before native animation packaging leaves no archive and preserves the source numeric buffers.</summary>
    [Fact]
    public async Task CancellationPreservesSourceAndNoPartialPackage()
    {
        var track = Translation();
        var source = Document([new SceneAnimation("cancel", [], transformTracks: [track])]);
        using var tree = new BlendTestTree();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var path = Path.Combine(tree.OutputDirectory, "cancel.zip");
        Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageWriter.BuildManifest(Request(source), cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BlenderPackageWriter.WriteAsync(Request(source), path, cancellationToken: cancellation.Token));
        Assert.False(File.Exists(path));
        Assert.Equal([0f, 1], track.Times);
        Assert.Equal([0f, 0, 0, 1, 2, 3], track.Values);
    }

    /// <summary>Reads the exact scalar stream described by the manifest and verifies its binary dimensions.</summary>
    private static float[] Stream(BlendTestPackage package, JsonElement channel, string name)
    {
        var stream = channel.GetProperty(name);
        Assert.Equal("Float32", stream.GetProperty("componentType").GetString());
        Assert.Equal(1, stream.GetProperty("components").GetInt32());
        Assert.Equal(4, stream.GetProperty("byteStride").GetInt32());
        var values = package.Floats(stream.GetProperty("path").GetString()!);
        Assert.Equal(values.Length, stream.GetProperty("count").GetInt32());
        Assert.Equal(values.Length * 4L, stream.GetProperty("byteLength").GetInt64());
        return values;
    }

    /// <summary>
    ///     Plans and packages one clip, checks its single channel's value stream bit for bit and returns its
    ///     <c>native-ordinates</c> row, or null when the plan has none.
    /// </summary>
    /// <param name="source">A document with one single-channel clip.</param>
    /// <param name="expected">The exact value stream the package must hold.</param>
    private static async Task<ModelFidelityRow?> PackageDerivatives(ModelDocument source, float[] expected)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        using var package =
            await BlendTestPackage.WriteAsync(plan, Path.Combine(tree.OutputDirectory, "ordinates.zip"));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal(expected.Select(BitConverter.SingleToUInt32Bits),
            Stream(package, channel, "values").Select(BitConverter.SingleToUInt32Bits));
        return BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "native-ordinates").SingleOrDefault();
    }

    /// <summary>
    ///     Creates two duplicate-named rigid placements retaining distinct rest factors over one complete shared morph
    ///     mesh.
    /// </summary>
    /// <param name="animations">The original ordered clip collection.</param>
    /// <param name="nodeWeights">Optional rest-weight override for the second placement.</param>
    /// <param name="meshWeights">Optional shared rest weights used by the first placement.</param>
    /// <returns>A rigid source fixture with three shape targets.</returns>
    private static ModelDocument Document(SceneAnimation[] animations, float[]? nodeWeights = null,
        float[]? meshWeights = null)
    {
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets:
            [
                new SceneMorphTarget("same", [Vector3.UnitX, Vector3.Zero, Vector3.Zero]),
                new SceneMorphTarget("same", [Vector3.Zero, Vector3.UnitY, Vector3.Zero]),
                new SceneMorphTarget("same", [Vector3.Zero, Vector3.Zero, Vector3.UnitZ])
            ]);
        return new ModelDocument("fixture", "native animations", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    morphWeights: nodeWeights ?? [.625f, .75f, .875f])
            ],
            [new SceneMesh("same", [primitive], morphWeights: meshWeights ?? [.125f, .25f, .375f])],
            animations: animations,
            units: BlendTestScenes.NifUnits, sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Builds a direct package request so required runtime admission cannot be skipped by bypassing the writer plan.</summary>
    private static BlenderPackageRequest Request(ModelDocument source)
    {
        return new BlenderPackageRequest(source, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
    }

    /// <summary>Checks that both direct package routes reject a native representability failure before creating an archive.</summary>
    /// <param name="source">The valid source whose destination representation is unsupported.</param>
    /// <param name="message">The expected specific refusal diagnostic.</param>
    private static async Task RequireRefusalBeforeOutput(ModelDocument source, string message)
    {
        using var tree = new BlendTestTree();
        var request = Request(source);
        var path = Path.Combine(tree.OutputDirectory, "native-refusal.zip");
        var error = Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            path,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(error.Message, writeError.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Creates a supported translation channel on the first placement.</summary>
    private static SceneTransformTrack Translation()
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3]);
    }

    /// <summary>Creates a rotation whose controller clock window cannot be written as Float32 time.</summary>
    private static SceneTransformTrack ClockedRotation()
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [0, 0, 0, 1, 0, 0, 1, 0], clock: BlendClockAnimationTests.UnrepresentableClock());
    }

    /// <summary>Creates one independently owned ordinary scalar axis.</summary>
    private static SceneCurve Scalar()
    {
        return new SceneCurve(1, [0, 1], [0, 1]);
    }

    /// <summary>Evaluates an independent normalized-segment cubic rather than reusing tangent conversion code.</summary>
    private static double Hermite(double a, double b, double outgoing, double incoming, double u)
    {
        return (2 * u * u * u - 3 * u * u + 1) * a + (u * u * u - 2 * u * u + u) * outgoing +
               (-2 * u * u * u + 3 * u * u) * b + (u * u * u - u * u) * incoming;
    }
}
