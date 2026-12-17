// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that the GLB writer rereads and densely samples its own staged file before publishing it.</summary>
public sealed class ModelGlbSavedPoseAcceptanceTests : IDisposable
{
    private const string DirectoryPrefix = "mt-saved-pose-";
    private const int GlbMagic = 0x46546C67;
    private const int JsonChunk = 0x4E4F534A;
    private const int BinaryChunk = 0x004E4942;
    private const int FloatComponent = 5126;
    private const int OrdinaryNode = 5;
    private const int SkinnedNode = 6;
    private const int CheckedClip = 1;
    private const float CarrierTranslation = .25f;

    private static readonly byte[] ExistingBytes = [71, 76, 66, 32, 107, 101, 112, 116];

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), DirectoryPrefix + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this test instance's resolved direct child of the system temporary directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_directory));
        var temporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(DirectoryPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing to remove a directory outside this saved-pose test's ownership.");
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>A small skinned animated model passes and measures a worst distance far below the limit.</summary>
    [Fact]
    public async Task AnimatedSkinPassesWithAWorstDistanceFarBelowTheLimit()
    {
        var token = TestContext.Current.CancellationToken;
        var (acceptance, saved) = await WriteAndPrepareAsync(token);

        var scan = acceptance.Acceptance.Sample(saved, token);
        var row = acceptance.Acceptance.MeasuredRow(saved, token);

        Assert.False(scan.Failed);
        Assert.False(scan.ExceedsLimit);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(ModelGlbSavedPoseFidelity.MeasuredReason, row.ReasonCode);
        Assert.True(scan.PairCount > 0);
        Assert.Equal(.0005, scan.Limit);
        // A fifth of the limit: the fixture's lowered channels reproduce the source almost exactly.
        Assert.InRange(scan.WorstDistance, 0, .0001);
        Assert.InRange(scan.WorstClipIndex, 1, 2);
        Assert.True(scan.WorstInstanceIndex >= 0);
        Assert.True(scan.WorstVertexIndex >= 0);
    }

    /// <summary>
    ///     The shared registry accepts the checked file with the planned feature census, so a skinned animated model
    ///     converts through the same path as the GUI and CLI. The saved-pose row planned at admission is measured in
    ///     the result, at the same scaled limit, while the file's own carrier keeps the planned row.
    /// </summary>
    [Fact]
    public async Task RegistryConversionKeepsThePlannedFeatureCensus()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ModelGlbGranny2AnimationTests.CreateSource(token);
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions(scale: 2);
        var environment = await registry.PreflightAsync(options, token);
        var plan = registry.Plan(source, environment, options, token);
        var path = Path.Combine(_directory, "registry.glb");
        var planned = Assert.Single(plan.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.Target, planned.Target);
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, planned.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Approximated, planned.Outcome);
        Assert.Equal(.001, planned.Bounds!.MaximumError);
        Assert.Equal(.001, planned.Bounds.ObservedError);
        Assert.Contains("measured in the saved file at write time", planned.Description, StringComparison.Ordinal);
        var resolved = registry.ResolveFidelity(plan, token);

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, path), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.True(File.Exists(path));
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        Assert.Equal(planned, Assert.Single(resolved.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId));
        var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity);
        Assert.NotNull(measured);
        Assert.Equal(.001, measured.Bounds!.MaximumError);
        Assert.InRange(measured.Bounds.ObservedError!.Value, 0, .0002);
        Assert.Contains("clip ", measured.Description, StringComparison.Ordinal);
        Assert.Contains(", vertex ", measured.Description, StringComparison.Ordinal);

        var carrier = ModelRoot.Load(path).Extras["multitoolFidelity"]!["rows"]!.AsArray();
        var written = Assert.Single(carrier,
            static row => row!["featureId"]!.GetValue<string>() == ModelGlbSavedPoseFidelity.FeatureId)!;
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, written["reasonCode"]!.GetValue<string>());
    }

    /// <summary>
    ///     A clip whose clock is not an identity clamp is no longer refused at planning. Its key times are not clip
    ///     times, so it is written without being sampled, and the planned saved-pose row names it beside the clip that
    ///     is sampled. This replaces ClockedClipIsRefusedAtPlanning, which pinned the former refusal; the write of a
    ///     clip like this is covered with ordinary fixtures in ModelGlbSavedPoseCoverageTests.
    /// </summary>
    [Fact]
    public async Task ClockedClipIsNamedUnsampledInsteadOfRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var clocked = new SceneAnimation("same name", [], transformTracks:
            [
                new SceneTransformTrack(OrdinaryNode, SceneTransformProperty.Translation, [0, 1],
                    [0, 0, 0, 0, .002f, 0])
            ],
            clock: new SceneAnimationClock(2, 0, 0, 1, SceneAnimationCycle.Clamp));
        var source = ModelGlbGranny2AnimationTests.CreateSource(token, clocked);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));

        Assert.DoesNotContain(plan.Limitations, static limitation => limitation.Contains(
            "has a clip or track clock", StringComparison.Ordinal));
        var planned = Assert.Single(plan.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, planned.ReasonCode);
        Assert.Contains("Not sampled: clip 1 'same name', because each maps clip time through a clip or track clock",
            planned.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("clip 2 'same name'", planned.Description, StringComparison.Ordinal);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>
    ///     A translation key changed in the saved channel data after writing gives a Degraded row that names the
    ///     vertex, clip and time and states the distance above the limit, while the untouched file stays within it.
    /// </summary>
    [Fact]
    public async Task AlteredSavedTranslationKeyGivesADegradedRowWithVertexClipAndTime()
    {
        var token = TestContext.Current.CancellationToken;
        var (acceptance, saved) = await WriteAndPrepareAsync(token);
        float lastKey = 0;
        var altered = Rewrite(saved, (root, binary) =>
        {
            lastKey = AlterLastTranslationKey(root, binary, OutputAnimation(acceptance));
            return binary;
        });

        var untouched = acceptance.Acceptance.MeasuredRow(saved, token);
        var row = acceptance.Acceptance.MeasuredRow(altered, token);
        var scan = acceptance.Acceptance.Sample(altered, token);

        Assert.Equal(ModelFidelityOutcome.Approximated, untouched.Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(ModelGlbSavedPoseFidelity.ExceededReason, row.ReasonCode);
        Assert.Equal(ModelGlbSavedPoseFidelity.Target, row.Target);
        Assert.Equal(.0005, row.Bounds!.MaximumError);
        // The key moved one centimetre, so the worst vertex is far beyond the half-millimetre limit.
        Assert.InRange(row.Bounds.ObservedError!.Value, .005, .02);
        Assert.Equal(scan.WorstDistance, row.Bounds.ObservedError.Value);
        Assert.True(scan.ExceedsLimit);
        Assert.False(scan.HasNonFinite);
        Assert.Equal(0, scan.WorstInstanceIndex);
        Assert.Contains("beyond the limit of 0.5 mm, in clip 1 'same name'", row.Description,
            StringComparison.Ordinal);
        Assert.Contains(string.Format(CultureInfo.InvariantCulture, "t = {0} s", lastKey), row.Description,
            StringComparison.Ordinal);
        Assert.Contains(string.Format(CultureInfo.InvariantCulture, "instance 0 (node {0}, ", OrdinaryNode),
            row.Description, StringComparison.Ordinal);
        Assert.Contains(string.Format(CultureInfo.InvariantCulture, "), vertex {0}.", scan.WorstVertexIndex),
            row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A NaN written into a saved translation key is refused rather than published: either the reread refuses the
    ///     non-finite channel value, or the sampled position is not finite and the check refuses the saved file as
    ///     unmeasured. Neither is a distance a row could report.
    /// </summary>
    [Fact]
    public async Task NonFiniteSavedKeyIsRefusedNotDegraded()
    {
        var token = TestContext.Current.CancellationToken;
        var (acceptance, saved) = await WriteAndPrepareAsync(token);
        var altered = Rewrite(saved, (root, binary) =>
        {
            _ = AlterLastTranslationKey(root, binary, OutputAnimation(acceptance), float.NaN);
            return binary;
        });

        var error = Record.Exception(() => acceptance.Acceptance.MeasuredRow(altered, token));

        Assert.NotNull(error);
        if (error is InvalidOperationException unmeasured)
        {
            Assert.StartsWith("The saved file has a non-finite position at instance ", unmeasured.Message,
                StringComparison.Ordinal);
            Assert.Contains("clip 1 'same name'", unmeasured.Message, StringComparison.Ordinal);
        }
        else
        {
            Assert.IsType<InvalidDataException>(error);
        }
    }

    /// <summary>
    ///     A native matrix carrier added to the altered file is read by the ordinary import but ignored by the
    ///     check's standard-channels reread, which still measures the altered glTF key beyond the limit.
    /// </summary>
    [Fact]
    public async Task NativeCarrierIsIgnoredByTheStandardChannelsReread()
    {
        var token = TestContext.Current.CancellationToken;
        var (acceptance, saved) = await WriteAndPrepareAsync(token);
        var animation = OutputAnimation(acceptance);
        var carried = Rewrite(saved, (root, binary) =>
        {
            _ = AlterLastTranslationKey(root, binary, animation);
            return AddMatrixCarrier(root, binary, animation, SkinnedNode);
        });

        var ordinary = SceneGlbImporter.Read(carried, "ordinary import", cancellationToken: token);
        var standard = SceneGlbImporter.Read(carried, "standard channels", null, null, true, token);

        var native = Assert.Single(ordinary.Animations[animation].MatrixTracks);
        Assert.Equal(SkinnedNode, native.NodeIndex);
        Assert.Equal(new Vector3(CarrierTranslation, 0, 0), Assert.Single(native.Matrices).Translation);
        Assert.Empty(standard.Animations[animation].MatrixTracks);
        var row = acceptance.Acceptance.MeasuredRow(carried, token);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        // Read through the carrier, the skinned node would move a quarter metre; the distance is the altered key's.
        Assert.InRange(row.Bounds!.ObservedError!.Value, .005, .02);
        Assert.Contains("beyond the limit of 0.5 mm", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A wrong interpolation mode agrees at every key and is caught only between keys, where the Degraded row
    ///     places the worst vertex.
    /// </summary>
    [Fact]
    public async Task InterpolationFaultBetweenKeysIsCaughtBetweenKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var (acceptance, saved) = await WriteAndPrepareAsync(token);
        var altered = Rewrite(saved, (root, binary) =>
        {
            var sampler = Sampler(root, OutputAnimation(acceptance), OrdinaryNode, "rotation");
            Assert.Equal("LINEAR", Interpolation(sampler));
            sampler["interpolation"] = "STEP";
            return binary;
        });

        var row = acceptance.Acceptance.MeasuredRow(altered, token);

        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Contains("in clip 1 'same name' at t = 0.", row.Description, StringComparison.Ordinal);
        // The fixture's ordinary rotation has keys at 0 and 1 only; STEP and LINEAR agree there.
        Assert.DoesNotContain("at t = 0 s,", row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("at t = 1 s,", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A saved clip with 32 equal LINEAR pieces inside one source span, right at its keys and wrong between them,
    ///     is measured at its true size. The source translation is one CUBICSPLINE span that bulges by c (u - u^2),
    ///     with c = 40.96. The saved channel holds the source at 33 equal times, exactly the times of the source
    ///     schedule, where it is right; only the saved keys taken into the schedule put samples between them, where
    ///     each piece sags by c / (4 x 32^2) = 0.01.
    /// </summary>
    [Fact]
    public async Task SavedKeysInsideASourceSpanAreMeasuredBetweenThem()
    {
        var token = TestContext.Current.CancellationToken;
        const float bulge = 40.96f;
        var clip = new SceneAnimation("same name", [], transformTracks:
            [
                new SceneTransformTrack(OrdinaryNode, SceneTransformProperty.Translation, [0, 1],
                    [0, 0, 0, 0, 0, 0, 0, 0, bulge, 0, 0, -bulge, 0, 0, 0, 0, 0, 0], SceneInterpolation.CubicSpline)
            ],
            durationSeconds: 1);
        var (acceptance, saved) =
            await WriteAndPrepareAsync(ModelGlbGranny2AnimationTests.CreateSource(token, clip), token);
        var times = Enumerable.Range(0, 33).Select(static key => key / 32f).ToArray();
        var values = times.SelectMany(static seconds =>
            new[] { 0f, 0f, (float)(bulge * ((double)seconds - (double)seconds * seconds)) }).ToArray();
        var altered = Rewrite(saved, (root, binary) => ReplaceSampler(root, binary,
            Sampler(root, OutputAnimation(acceptance), OrdinaryNode, "translation"), times, values));

        var untouched = acceptance.Acceptance.MeasuredRow(saved, token);
        var scan = acceptance.Acceptance.Sample(altered, token);
        var row = acceptance.Acceptance.MeasuredRow(altered, token);

        // The source key times alone schedule exactly the saved keys, where the saved channel is right.
        var alone = new SceneDenseSampleSchedule(ModelGlbSavedPoseSelection.KeyTimes(clip), 1);
        Assert.Equal(times, alone.Times.ToArray());
        Assert.Equal(ModelFidelityOutcome.Approximated, untouched.Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.InRange(scan.WorstDistance, .0099, .0101);
        Assert.Equal(CheckedClip, scan.WorstClipIndex);
        // The worst sample lies midway between two saved keys, at an odd multiple of 1/64 s.
        Assert.Equal(1, (int)Math.Round(scan.WorstTimeSeconds * 64) % 2);
        Assert.Contains("beyond the limit of 0.5 mm, in clip 1 'same name'", row.Description,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     A clip whose Granny 2 track is written as exact knot spans, beside ordinary tracks that keep their keys, has
    ///     saved keys at its source key times only, so taking them into the schedule adds no time: each sampled clip
    ///     keeps the 33 times of its one-second span, and the scan compares the six emitted vertices at each.
    /// </summary>
    [Fact]
    public async Task SavedKeysOfAnExactClipAddNoScheduledTime()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ModelGlbGranny2AnimationTests.CreateSource(token);
        var (prepared, saved) = await WriteAndPrepareAsync(source, token);
        var document = SceneGlbImporter.Read(saved, "standard channels", null, null, true, token);
        var total = 0;
        foreach (var clip in new[] { 1, 2 })
        {
            var animation = source.Animations[clip];
            var alone = new SceneDenseSampleSchedule(ModelGlbSavedPoseSelection.KeyTimes(animation),
                animation.DurationSeconds);
            var (schedule, note) = prepared.Acceptance.Schedule(animation,
                document.Animations[prepared.Map.OutputIndex(clip)!.Value], clip);
            Assert.Null(note);
            Assert.Equal(alone.Times.ToArray(), schedule.Times.ToArray());
            Assert.Equal(33, schedule.Count);
            total += schedule.Count;
        }

        var vertices = source.Meshes.Sum(static mesh =>
            mesh.Primitives.Sum(static primitive => primitive.Vertices.Count));
        Assert.Equal(6, vertices);
        Assert.Equal((long)vertices * total, prepared.Acceptance.Sample(saved, token).PairCount);
    }

    /// <summary>
    ///     A saved file that lost an emitted skinned draw is refused as a correspondence failure, not measured on its
    ///     other draws and not published as degraded.
    /// </summary>
    [Fact]
    public async Task MissingEmittedDrawIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (acceptance, saved) = await WriteAndPrepareAsync(token);
        var altered = Rewrite(saved, (root, binary) =>
        {
            var node = root["nodes"]![SkinnedNode]!.AsObject();
            Assert.True(node.Remove("mesh"));
            Assert.True(node.Remove("skin"));
            return binary;
        });

        var error = Assert.Throws<InvalidDataException>(() => acceptance.Acceptance.MeasuredRow(altered, token));

        Assert.Contains("no draw for node 6, primitive 0", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A skinned model without clips needs no reread.</summary>
    [Fact]
    public async Task StaticModelSkipsTheCheck()
    {
        var token = TestContext.Current.CancellationToken;
        var animated = ModelGlbGranny2AnimationTests.CreateSource(token);
        var source = new ModelDocument(animated.SourceFormat, animated.Name, animated.Scenes, animated.Nodes,
            animated.Meshes, animations: [], skins: animated.Skins, units: animated.Units,
            sourceBasis: animated.SourceBasis);
        var (writer, plan) = await PlanAsync(source, false, token);
        var map = ModelGltfLowering.Apply(plan, 512L * 1024 * 1024, token).AnimationMap;

        Assert.Null(ModelGlbSavedPoseAcceptance.Create(plan, map, token));
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(_directory, "static.glb")),
            token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
    }

    /// <summary>A refused staged file is deleted and the existing output keeps its exact bytes.</summary>
    [Fact]
    public async Task RefusedStageLeavesTheExistingOutputUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ModelGlbGranny2AnimationTests.CreateSource(token);
        var (_, plan) = await PlanAsync(source, true, token);
        var prepared = ModelGltfLowering.Apply(plan, 512L * 1024 * 1024, token);
        var graph = SceneGltfBuilder.BuildForModelWriter(prepared.Document, GltfExportIntent.Interchange, token);
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "existing.glb");
        await File.WriteAllBytesAsync(path, ExistingBytes, token);
        string? staged = null;

        var error = Assert.Throws<InvalidOperationException>(() => GltfExporter.SaveToPathWithLength(graph, path,
            true, (stage, _) =>
            {
                staged = stage;
                Assert.True(new FileInfo(stage).Length > 0);
                throw new InvalidOperationException("refused by the staged check");
            }, token));

        Assert.Equal("refused by the staged check", error.Message);
        Assert.NotNull(staged);
        Assert.False(File.Exists(staged));
        Assert.Equal(ExistingBytes, await File.ReadAllBytesAsync(path, token));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>Preflights the GLB writer and plans one source with the given overwrite policy.</summary>
    private static async Task<(ModelGlbWriter Writer, ModelGlbPlan Plan)> PlanAsync(ModelDocument source,
        bool overwrite, CancellationToken token)
    {
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(overwrite: overwrite);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        return (writer, plan);
    }

    /// <summary>Writes the fixture through the public writer and prepares the same check for its bytes.</summary>
    private Task<(Prepared Acceptance, byte[] Saved)> WriteAndPrepareAsync(CancellationToken token)
    {
        return WriteAndPrepareAsync(ModelGlbGranny2AnimationTests.CreateSource(token), token);
    }

    /// <summary>Writes one source through the public writer and prepares the same check for its bytes.</summary>
    private async Task<(Prepared Acceptance, byte[] Saved)> WriteAndPrepareAsync(ModelDocument source,
        CancellationToken token)
    {
        var (writer, plan) = await PlanAsync(source, false, token);
        var path = Path.Combine(_directory, "written.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var map = ModelGltfLowering.Apply(plan, 512L * 1024 * 1024, token).AnimationMap;
        var acceptance = ModelGlbSavedPoseAcceptance.Create(plan, map, token);
        Assert.NotNull(acceptance);
        return (new Prepared(acceptance, map), await File.ReadAllBytesAsync(path, token));
    }

    /// <summary>The glTF animation index the writer emitted for the checked source clip.</summary>
    private static int OutputAnimation(Prepared prepared)
    {
        return prepared.Map.OutputIndex(CheckedClip)!.Value;
    }

    /// <summary>
    ///     Moves the last translation key of the ordinary node along Y, by one centimetre unless told otherwise.
    /// </summary>
    /// <param name="root">The saved JSON.</param>
    /// <param name="binary">The saved binary chunk.</param>
    /// <param name="animation">The glTF animation index.</param>
    /// <param name="delta">The value added to the key's Y component; NaN makes it non-finite.</param>
    /// <returns>The time of the changed key.</returns>
    private static float AlterLastTranslationKey(JsonObject root, byte[] binary, int animation, float delta = .01f)
    {
        var sampler = Sampler(root, animation, OrdinaryNode, "translation");
        var input = Accessor(root, sampler["input"]!.GetValue<int>());
        var last = input["count"]!.GetValue<int>() - 1;
        var cubic = Interpolation(sampler) == "CUBICSPLINE";
        AddToFloat(root, binary, sampler["output"]!.GetValue<int>(), (cubic ? 3 * last + 1 : last) * 3 + 1, delta);
        return input["max"]![0]!.GetValue<float>();
    }

    /// <summary>
    ///     Adds a version-one native matrix clip associated with one glTF animation, holding one translation matrix
    ///     for one node, and the binary data it reads.
    /// </summary>
    /// <returns>The binary chunk with the carrier's time and matrix appended.</returns>
    private static byte[] AddMatrixCarrier(JsonObject root, byte[] binary, int animation, int node)
    {
        var standard = root["animations"]![animation]!.AsObject();
        var extras = standard["extras"] as JsonObject;
        JsonNode duration;
        if (extras?["multitoolDurationSeconds"] is { } authored)
        {
            duration = authored.DeepClone();
        }
        else
        {
            float end = 0;
            foreach (var sampler in standard["samplers"]!.AsArray())
            {
                var keys = Accessor(root, sampler!["input"]!.GetValue<int>());
                end = Math.Max(end, keys["max"]![0]!.GetValue<float>());
            }

            duration = JsonValue.Create(end);
        }

        var clip = new JsonObject
        {
            ["clip"] = animation,
            ["name"] = standard["name"]?.GetValue<string>() ?? "",
            ["duration"] = duration,
            ["animation"] = animation
        };
        var sidecar = new JsonObject();
        if (extras is not null)
        {
            foreach (var (name, value) in extras)
            {
                if (name != "multitoolDurationSeconds")
                {
                    sidecar[name] = value?.DeepClone();
                }
            }
        }

        if (sidecar.Count != 0)
        {
            clip["extras"] = sidecar;
        }

        // One key at time zero followed by one column-major matrix, which is Matrix4x4's own memory order.
        var offset = binary.Length;
        var grown = new byte[offset + sizeof(float) * 17];
        binary.CopyTo(grown, 0);
        var matrix = Matrix4x4.CreateTranslation(CarrierTranslation, 0, 0);
        for (var lane = 0; lane < 16; lane++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(grown.AsSpan(offset + sizeof(float) * (lane + 1)),
                matrix[lane / 4, lane % 4]);
        }

        var views = root["bufferViews"]!.AsArray();
        var view = views.Count;
        views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = offset, ["byteLength"] = sizeof(float) * 17 });
        root["buffers"]![0]!["byteLength"] = grown.Length;
        var accessors = root["accessors"]!.AsArray();
        var input = accessors.Count;
        accessors.Add(new JsonObject
        {
            ["bufferView"] = view, ["componentType"] = FloatComponent, ["count"] = 1, ["type"] = "SCALAR",
            ["min"] = new JsonArray(0f), ["max"] = new JsonArray(0f)
        });
        accessors.Add(new JsonObject
        {
            ["bufferView"] = view, ["byteOffset"] = sizeof(float), ["componentType"] = FloatComponent, ["count"] = 1,
            ["type"] = "MAT4"
        });
        clip["tracks"] = new JsonArray(new JsonObject
        {
            ["node"] = node, ["input"] = input, ["output"] = input + 1, ["interpolation"] = "STEP_PREVIOUS"
        });

        if (root["extras"] is not JsonObject rootExtras)
        {
            rootExtras = new JsonObject();
            root["extras"] = rootExtras;
        }

        Assert.False(rootExtras.ContainsKey("multitoolMatrixAnimations"));
        rootExtras["multitoolMatrixAnimations"] = new JsonObject { ["version"] = 1, ["clips"] = new JsonArray(clip) };
        return grown;
    }

    /// <summary>
    ///     Points a sampler at new LINEAR keys, stored in one new buffer view at the end of the binary chunk; the old
    ///     accessors, which other samplers may share, are left as they are.
    /// </summary>
    /// <param name="root">The saved JSON.</param>
    /// <param name="binary">The saved binary chunk.</param>
    /// <param name="sampler">The sampler to repoint.</param>
    /// <param name="times">The new key times.</param>
    /// <param name="values">The new key values, three per key.</param>
    /// <returns>The binary chunk with the new times and values appended.</returns>
    private static byte[] ReplaceSampler(JsonObject root, byte[] binary, JsonObject sampler, float[] times,
        float[] values)
    {
        Assert.Equal(times.Length * 3, values.Length);
        var offset = binary.Length;
        var length = sizeof(float) * (times.Length + values.Length);
        var grown = new byte[offset + length];
        binary.CopyTo(grown, 0);
        for (var index = 0; index < times.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(grown.AsSpan(offset + sizeof(float) * index), times[index]);
        }

        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(
                grown.AsSpan(offset + sizeof(float) * (times.Length + index)), values[index]);
        }

        var views = root["bufferViews"]!.AsArray();
        var view = views.Count;
        views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = offset, ["byteLength"] = length });
        root["buffers"]![0]!["byteLength"] = grown.Length;
        var accessors = root["accessors"]!.AsArray();
        var input = accessors.Count;
        accessors.Add(new JsonObject
        {
            ["bufferView"] = view, ["componentType"] = FloatComponent, ["count"] = times.Length, ["type"] = "SCALAR",
            ["min"] = new JsonArray(times[0]), ["max"] = new JsonArray(times[^1])
        });
        accessors.Add(new JsonObject
        {
            ["bufferView"] = view, ["byteOffset"] = sizeof(float) * times.Length, ["componentType"] = FloatComponent,
            ["count"] = times.Length, ["type"] = "VEC3"
        });
        sampler["input"] = input;
        sampler["output"] = input + 1;
        sampler["interpolation"] = "LINEAR";
        return grown;
    }

    /// <summary>Finds the sampler of the one channel that drives a node property in one animation.</summary>
    private static JsonObject Sampler(JsonObject root, int animation, int node, string path)
    {
        var clip = root["animations"]![animation]!.AsObject();
        var channel = Assert.Single(clip["channels"]!.AsArray(), item =>
            item!["target"]!["node"]?.GetValue<int>() == node &&
            item!["target"]!["path"]!.GetValue<string>() == path)!;
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!.AsObject();
    }

    /// <summary>Reads a sampler's interpolation, LINEAR when the field is omitted.</summary>
    private static string Interpolation(JsonObject sampler)
    {
        return sampler["interpolation"]?.GetValue<string>() ?? "LINEAR";
    }

    /// <summary>Returns one accessor object of the saved JSON.</summary>
    private static JsonObject Accessor(JsonObject root, int index)
    {
        return root["accessors"]![index]!.AsObject();
    }

    /// <summary>Adds to one tightly packed Float32 element of an accessor in the binary chunk.</summary>
    /// <remarks>The accessor's optional bounds are removed, since the changed value may fall outside them.</remarks>
    private static void AddToFloat(JsonObject root, byte[] binary, int accessorIndex, int element, float delta)
    {
        var accessor = Accessor(root, accessorIndex);
        Assert.Equal(FloatComponent, accessor["componentType"]!.GetValue<int>());
        var view = root["bufferViews"]![accessor["bufferView"]!.GetValue<int>()]!.AsObject();
        Assert.Null(view["byteStride"]);
        var offset = (view["byteOffset"]?.GetValue<int>() ?? 0) + (accessor["byteOffset"]?.GetValue<int>() ?? 0) +
                     element * sizeof(float);
        var span = binary.AsSpan(offset, sizeof(float));
        BinaryPrimitives.WriteSingleLittleEndian(span, BinaryPrimitives.ReadSingleLittleEndian(span) + delta);
        accessor.Remove("min");
        accessor.Remove("max");
    }

    /// <summary>Rebuilds a GLB container after changing its JSON and its single binary chunk.</summary>
    /// <param name="glb">The saved GLB.</param>
    /// <param name="change">Edits the JSON and returns the binary chunk to write, padded to four bytes.</param>
    private static byte[] Rewrite(byte[] glb, Func<JsonObject, byte[], byte[]> change)
    {
        Assert.Equal(GlbMagic, BinaryPrimitives.ReadInt32LittleEndian(glb));
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        Assert.Equal(JsonChunk, BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(16)));
        var root = JsonNode.Parse(glb.AsSpan(20, jsonLength))!.AsObject();
        var binaryStart = 20 + jsonLength;
        var binaryLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(binaryStart));
        Assert.Equal(BinaryChunk, BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(binaryStart + 4)));
        var binary = change(root, glb.AsSpan(binaryStart + 8, binaryLength).ToArray());
        Assert.Equal(0, binary.Length % 4);

        var text = Encoding.UTF8.GetBytes(root.ToJsonString());
        var padded = (text.Length + 3) & ~3;
        var result = new byte[12 + 8 + padded + 8 + binary.Length];
        BinaryPrimitives.WriteInt32LittleEndian(result, GlbMagic);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8), result.Length);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12), padded);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(16), JsonChunk);
        text.CopyTo(result.AsSpan(20));
        result.AsSpan(20 + text.Length, padded - text.Length).Fill((byte)' ');
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(20 + padded), binary.Length);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(24 + padded), BinaryChunk);
        binary.CopyTo(result.AsSpan(28 + padded));
        return result;
    }

    /// <summary>The check under test together with the clip correspondence it was created from.</summary>
    private sealed record Prepared(ModelGlbSavedPoseAcceptance Acceptance, ModelGltfAnimationMap Map);
}
