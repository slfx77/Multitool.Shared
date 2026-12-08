// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>A still scene shows no animation strip; a clip or a flipbook keeps it.</summary>
public sealed class NativeSceneAnimationPresenceTests
{
    /// <summary>A level whose timeline holds no clip and which pages no flipbook has nothing for the strip to control.</summary>
    [Fact]
    public void EmptyTimelineOverAStillSceneOffersNoControls()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(withClip: false, withFlipbook: false);
        var timeline = new SceneAnimationTimeline(document, [], token);

        Assert.False(NativeSceneAnimationPresence.OffersControls(document, timeline));
    }

    /// <summary>A timeline that samples one clip keeps the strip.</summary>
    [Fact]
    public void TimelineWithAClipOffersControls()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(withClip: true, withFlipbook: false);
        var timeline = new SceneAnimationTimeline(document, [new SceneAnimationTimelineClip(0, 1)], token);

        Assert.True(NativeSceneAnimationPresence.OffersControls(document, timeline));
    }

    /// <summary>
    ///     The presentation clock pages flipbook frames without any clip, so a flipbook scene keeps the strip; the same
    ///     timeline over the same nodes without frames does not (near miss).
    /// </summary>
    [Fact]
    public void EmptyTimelineKeepsControlsForAFlipbook()
    {
        var token = TestContext.Current.CancellationToken;
        var flipbook = Document(withClip: false, withFlipbook: true);
        var still = Document(withClip: false, withFlipbook: false);

        Assert.True(NativeSceneAnimationPresence.OffersControls(flipbook,
            new SceneAnimationTimeline(flipbook, [], token)));
        Assert.False(NativeSceneAnimationPresence.OffersControls(still,
            new SceneAnimationTimeline(still, [], token)));
    }

    /// <summary>A timeline that selects none of the document's clips controls nothing, although the document has one.</summary>
    [Fact]
    public void TimelineThatSelectsNoClipOffersNoControlsOverAClipDocument()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(withClip: true, withFlipbook: false);

        Assert.False(NativeSceneAnimationPresence.OffersControls(document,
            new SceneAnimationTimeline(document, [], token)));
    }

    /// <summary>Hosts that offer single clips keep their rule: the strip follows the document's clips only.</summary>
    [Fact]
    public void SingleClipHostsFollowTheDocumentClips()
    {
        Assert.True(NativeSceneAnimationPresence.OffersControls(Document(withClip: true, withFlipbook: false), null));
        Assert.False(NativeSceneAnimationPresence.OffersControls(Document(withClip: false, withFlipbook: false), null));
        Assert.False(NativeSceneAnimationPresence.OffersControls(Document(withClip: false, withFlipbook: true), null));
    }

    /// <summary>Creates two root nodes, optionally the two frames of one flipbook, and optionally one translation clip.</summary>
    private static ModelDocument Document(bool withClip, bool withFlipbook)
    {
        var nodes = new[]
        {
            new SceneNode("first", Matrix4x4.Identity,
                presentation: withFlipbook ? new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 0, 2, 2)) : null),
            new SceneNode("second", Matrix4x4.Identity,
                presentation: withFlipbook ? new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 1, 2, 2)) : null)
        };
        SceneAnimation[] animations = withClip
            ?
            [
                new SceneAnimation("move", [],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])],
                    durationSeconds: 1)
            ]
            : [];
        return new ModelDocument("fixture", "presence", [new SceneDefinition("scene", [0, 1])], nodes, [],
            animations: animations);
    }
}
