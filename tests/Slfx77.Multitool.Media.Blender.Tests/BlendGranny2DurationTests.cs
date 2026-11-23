// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Retains raw Granny 2 candidate playback extents without admitting raw Blender animation export.</summary>
public sealed class BlendGranny2DurationTests
{
    /// <summary>All varying raw channels contribute their terminal knots while generic duration metadata remains unused.</summary>
    [Fact]
    public void UnclockedRawChannelsContributeTheirOriginalExtents()
    {
        var source = Source();
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("raw", [], matrixTracks: [track]);

        Assert.Equal(4f, BlendAnimationAdmission.Duration(clip, TestContext.Current.CancellationToken));
        Assert.Empty(track.Times);
        Assert.Equal(0f, track.CurveDurationSeconds);
        Assert.Same(source, track.Granny2Srt);
        Assert.Equal(20f, source.Translation!.CurveDurationSeconds);
        Assert.Equal(30f, source.Rotation!.CurveDurationSeconds);
        Assert.All(source.ScaleRows, row => Assert.Equal(40f, row.CurveDurationSeconds));
        // The inferred maximum is not permission to hold shorter channels past their original terminal knots.
        Assert.Throws<ArgumentOutOfRangeException>(() => source.SampleFrame(4, TestContext.Current.CancellationToken));
    }

    /// <summary>An explicit duration, including zero, takes precedence over raw source extents and clock periods.</summary>
    /// <param name="clocked">Whether the track has its own repeating controller clock.</param>
    /// <param name="duration">The exact authored playback endpoint.</param>
    [Theory]
    [InlineData(false, 0f)]
    [InlineData(false, 1f)]
    [InlineData(true, 0f)]
    [InlineData(true, 8f)]
    public void AuthoredDurationKeepsItsExistingPrecedence(bool clocked, float duration)
    {
        var source = Source();
        var track = new SceneMatrixTrack(0, source, clocked ? Clock() : null);
        var clip = new SceneAnimation("authored", [], matrixTracks: [track], durationSeconds: duration);

        Assert.Equal(duration, BlendAnimationAdmission.Duration(clip, TestContext.Current.CancellationToken));
        Assert.Same(source, track.Granny2Srt);
        Assert.Equal(4f, source.ScaleRows[0].Times[^1]);
    }

    /// <summary>A raw track clock supplies its declared period independently of the original knot extents.</summary>
    [Fact]
    public void RawTrackClockRetainsItsDeclaredPeriod()
    {
        var clip = new SceneAnimation("clock", [], matrixTracks: [new SceneMatrixTrack(0, Source(), Clock())]);

        // A unit source interval at frequency two repeats every half second.
        Assert.Equal(.5f, BlendAnimationAdmission.Duration(clip, TestContext.Current.CancellationToken));
    }

    /// <summary>Resolving the missing duration still refuses the whole raw request and preserves neighboring clip identities.</summary>
    [Fact]
    public void ResolvedDurationDoesNotAdmitRawWriterOrDropNeighborClip()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = Source();
        var ordinary = new SceneAnimation("ordinary", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])]);
        var clip = new SceneAnimation("raw", [], matrixTracks: [new SceneMatrixTrack(0, raw)]);
        var rest = new SceneGranny2Frame(raw.BindFrame, raw.Components, raw.SamplingPrecision);
        var document = new ModelDocument("granny2", "duration admission", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("raw", rest),
                new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            ], [],
            animations: [ordinary, clip]);
        SceneValidation.ValidateStructure(document, token);
        Assert.Equal(4f, BlendAnimationAdmission.Duration(clip, token));
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var options = BlendTestDocuments.Options();

        var planError = Assert.Throws<NotSupportedException>(() => writer.Plan(document,
            BlendTestDocuments.UnlocatedEnvironment(), options, token));
        Assert.Equal("The complete output window reaches outside a native Granny 2 source domain; " +
                     "candidate sampling cannot shorten or hold the clip.", planError.Message);
        Assert.IsType<ArgumentOutOfRangeException>(planError.InnerException);
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        var request = new BlenderPackageRequest(document, options, new ModelFidelityReport([], token), []);
        var packageError =
            Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        Assert.Equal("Animation 1 declares raw Granny 2 SRT without a Blender lowering. " +
                     "The complete output is refused; no channels are dropped or routed through Granny 1 conversion.",
            packageError.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(2, document.Animations.Count);
        Assert.Same(ordinary, document.Animations[0]);
        Assert.Same(clip, document.Animations[1]);
        Assert.Same(raw, document.Animations[1].MatrixTracks[0].Granny2Srt);
    }

    /// <summary>Cancellation reaches the shared unclocked matrix extent traversal without changing the raw source.</summary>
    [Fact]
    public void CanceledExtentTraversalPreservesTheSource()
    {
        var source = Source();
        var clip = new SceneAnimation("canceled", [], matrixTracks: [new SceneMatrixTrack(0, source)]);

        Assert.Throws<OperationCanceledException>(() =>
            BlendAnimationAdmission.Duration(clip, new CancellationToken(true)));
        Assert.Same(source, clip.MatrixTracks[0].Granny2Srt);
        Assert.Equal(4f, BlendAnimationAdmission.Duration(clip, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates original independently knotted channels whose generic curve durations deliberately differ.</summary>
    private static SceneGranny2SrtCurve Source()
    {
        var bind = new SceneGrannySrt(Vector3.Zero, Quaternion.Identity, Matrix4x4.Identity);
        return new SceneGranny2SrtCurve(bind,
            new SceneGrannyCurve(2, 3, [0, 2], [0, 0, 0, 2, 3, 5], 20),
            new SceneGrannyCurve(2, 4, [0, 3], [0, 0, 0, 1, 0, 0, .5f, .75f], 30),
            [
                new SceneGrannyCurve(2, 3, [0, 4], [1, 0, 0, 2, .1f, .2f], 40),
                new SceneGrannyCurve(2, 3, [0, 4], [0, 1, 0, .3f, 3, .4f], 40),
                new SceneGrannyCurve(2, 3, [0, 4], [0, 0, 1, .5f, .6f, 4], 40)
            ],
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken);
    }

    /// <summary>Returns a repeating track clock whose source interval is inside every varying test channel.</summary>
    private static SceneAnimationClock Clock()
    {
        return new SceneAnimationClock(2, 0, .5f, 1.5f, SceneAnimationCycle.Loop);
    }
}
