// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete original clip retention separately from executable Blender actions.</summary>
public sealed class BlendAnimationSourceMetadataTests
{
    private static readonly int?[] ExpectedOutputs = [null, 0, null];

    /// <summary>Actual package serialization retains duplicate names, metadata-only clips and exact action correspondence.</summary>
    [Fact]
    public async Task PackageRetainsEveryOriginalClipWithoutInventingActions()
    {
        var source = Document([
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "before")]),
            new SceneAnimation("same", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation,
                    [0, 1], [0, 0, 0, 1, 0, 0])
            ], extrasJson: "{\"original\":1}"),
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "after")])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var root = package.Root;
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(4, root.GetProperty("evaluationVersion").GetInt32());
        var action = Assert.Single(root.GetProperty("animations").EnumerateArray());
        Assert.Equal(1, action.GetProperty("sourceIndex").GetInt32());
        var originals = root.GetProperty("animationSources").EnumerateArray().ToArray();
        Assert.Equal(source.Animations.Count, originals.Length);
        for (var index = 0; index < originals.Length; index++)
        {
            Assert.Equal(index, originals[index].GetProperty("sourceIndex").GetInt32());
            Assert.Equal("same", originals[index].GetProperty("name").GetString());
            var output = originals[index].GetProperty("outputAnimationIndex");
            Assert.Equal(ExpectedOutputs[index], output.ValueKind == JsonValueKind.Null ? null : output.GetInt32());
        }

        Assert.Equal(action.GetProperty("metadata").GetRawText(), originals[1].GetProperty("metadata").GetRawText());
        Assert.Equal(action.GetProperty("extras").GetRawText(), originals[1].GetProperty("extras").GetRawText());
        Assert.Equal("before",
            originals[0].GetProperty("metadata").GetProperty("events")[0].GetProperty("text").GetString());
        Assert.Equal("after",
            originals[2].GetProperty("metadata").GetProperty("events")[0].GetProperty("text").GetString());
    }

    /// <summary>Source-only metadata does not need a playable clock window or sampleable quaternion controls.</summary>
    [Fact]
    public void OriginalRawSourceIsRetainedWithoutSamplingOrDurationDerivation()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 0]), null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        var track = new SceneMatrixTrack(0, raw, BlendClockAnimationTests.UnrepresentableClock());
        var source = new SceneAnimation("unplayable original", [], matrixTracks: [track]);
        var rows = BlenderPackageAnimationSourceMapper.Map([source], [], token);
        var retained = Assert.Single(rows);
        Assert.Null(retained.OutputAnimationIndex);
        using var json = JsonDocument.Parse(retained.Metadata);
        var native = json.RootElement.GetProperty("channels")[0].GetProperty("granny2Srt");
        Assert.Equal("sourceMetadataOnly", native.GetProperty("execution").GetString());
        Assert.All(native.GetProperty("rotation").GetProperty("controlBits").EnumerateArray(),
            static value => Assert.Equal(0, value.GetInt32()));
        Assert.Same(raw, track.Granny2Srt);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<BlenderPackageAnimationSourceManifest>>(rows)[0] = retained);
    }

    /// <summary>
    ///     Exact output indices and shared strings survive; duplicate/missing identities and budget overflow fail
    ///     atomically.
    /// </summary>
    [Fact]
    public void MappingAndAggregateLimitsCannotDropOriginals()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "owned")]);
        var metadata = BlendAnimationMetadata.CreateSource(source, token);
        var written = new BlenderPackageAnimationManifest(0, source.Name, 0, [], metadata, null);
        var bytes = 2L * (Encoding.UTF8.GetByteCount(metadata) + Encoding.UTF8.GetByteCount(source.Name));
        var row = Assert.Single(BlenderPackageAnimationSourceMapper.Map([source], [written], token, bytes));
        Assert.Equal(0, row.OutputAnimationIndex);
        Assert.Same(metadata, row.Metadata);
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageAnimationSourceMapper.Map([source], [written], token, bytes - 1));
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageAnimationSourceMapper.Map([source], [], token, maximumVisits: 1));
        Assert.Throws<InvalidDataException>(() =>
            BlenderPackageAnimationSourceMapper.Map([source], [written, written], token));
        Assert.Throws<InvalidDataException>(() =>
            BlenderPackageAnimationSourceMapper.Map([source], [written with { SourceIndex = 1 }], token));
        Assert.Throws<InvalidDataException>(() =>
            BlenderPackageAnimationSourceMapper.Map([source], [written with { Name = "different" }], token));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageAnimationSourceMapper.Map([source], [written], canceled.Token));
    }

    /// <summary>
    ///     Metadata-only packages use static evaluation while genuinely empty animation sources keep the earlier static
    ///     schema.
    /// </summary>
    [Fact]
    public void StaticEvaluationDoesNotLoseSourceClips()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([new SceneAnimation("metadata", [], events: [new SceneAnimationEvent(0, "event")])]);
        var request =
            new BlenderPackageRequest(source, BlendTestDocuments.Options(), new ModelFidelityReport([], token), []);
        var manifest = BlenderPackageWriter.BuildManifest(request, token);
        Assert.Equal(12, manifest.PackageVersion);
        Assert.Equal(2, manifest.EvaluationVersion);
        Assert.Null(manifest.Animations);
        Assert.Null(Assert.Single(manifest.AnimationSources!).OutputAnimationIndex);
        var empty = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(Document([]), BlendTestDocuments.Options(), new ModelFidelityReport([], token),
                []), token);
        Assert.Equal(2, empty.PackageVersion);
        Assert.Null(empty.EvaluationVersion);
        Assert.Null(empty.AnimationSources);
    }

    /// <summary>Creates ordinary drawable geometry with no native hierarchy requirement or optional material feature.</summary>
    /// <param name="clips">Original ordered clips.</param>
    /// <returns>A structurally valid minimal package source.</returns>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        return new ModelDocument("fixture", "metadata carrier",
            [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations: clips, units: BlendTestScenes.NifUnits, sourceBasis: BlendTestScenes.ZUp);
    }
}
