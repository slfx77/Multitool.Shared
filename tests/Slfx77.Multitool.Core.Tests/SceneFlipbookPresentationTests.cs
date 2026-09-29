using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Absolute-clock flipbook tests through real pose publication, hierarchy masks and triangle picking.</summary>
public sealed class SceneFlipbookPresentationTests
{
    /// <summary>Rest, boundary, repeated cycles and reverse seeking select the authored frame without another clock.</summary>
    [Fact]
    public void AbsoluteSeekAndReseekUseHalfOpenFrameIntervals()
    {
        var document = Document(Enumerable.Range(0, 4).Select(index => FrameNode("group", index, 4, 4)));
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0], Visible(presentation, 4));
        (float Time, int Frame)[] samples =
        [
            (MathF.BitDecrement(1), 0), (1, 1), (2, 2), (3, 3),
            (MathF.BitDecrement(4), 3), (4, 0), (5, 1), (101, 1), (0, 0), (3, 3), (1, 1)
        ];
        foreach (var (time, frame) in samples)
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
            Assert.Equal([frame], Visible(presentation, 4));
            Assert.Equal(time, pose.SampleTimeSeconds);
        }

        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0], Visible(presentation, 4));
    }

    /// <summary>The native Float32 period endpoint wraps exactly while the double source period remains unchanged.</summary>
    [Fact]
    public void FloatClockEndpointDoesNotLeaveTheLastFrameVisible()
    {
        const double originalPeriod = 819 / 1000d;
        var period = (float)originalPeriod;
        var document = Document(Enumerable.Range(0, 3).Select(index => FrameNode("atoms", index, 3, originalPeriod)));
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, MathF.BitDecrement(period), TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([2], Visible(presentation, 3));
        evaluator.EvaluateClip(pose, 0, period, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0], Visible(presentation, 3));
        evaluator.EvaluateClip(pose, 0, MathF.BitIncrement(period), TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0], Visible(presentation, 3));
        Assert.Equal(originalPeriod, document.Nodes[0].Presentation!.Flipbook!.PeriodSeconds);
        Assert.NotEqual(originalPeriod, period);
    }

    /// <summary>
    ///     Frame visibility applies to descendants, while framing and collision policy remain independent of the sampled
    ///     frame.
    /// </summary>
    [Fact]
    public void VisibilityAndExclusionAreInheritedWithoutChangingSourcePositions()
    {
        SceneNode[] nodes =
        [
            new("frame0", Matrix4x4.Identity, [1],
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("group", 0, 2, 2))),
            new("child0", Matrix4x4.CreateTranslation(0, 0, -1), meshIndex: 0),
            new("frame1", Matrix4x4.Identity, [3],
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("group", 1, 2, 2))),
            new("child1", Matrix4x4.CreateTranslation(0, 0, -2), meshIndex: 0),
            new("solid", Matrix4x4.CreateTranslation(0, 0, -5), meshIndex: 0)
        ];
        var document = Document(nodes, [0, 2, 4]);
        var (evaluator, pose) = Rest(document);
        var positions = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0, 1, 4], Visible(presentation, 5));
        Assert.True(presentation.IsFlipbook(1));
        Assert.True(presentation.IsFlipbook(3));
        Assert.False(presentation.IsFlipbook(4));
        Assert.True(presentation.HasFrameableGeometry);
        Assert.Equal(-5, presentation.MeasureBounds(pose, TestContext.Current.CancellationToken)!.Maximum.Z);
        Assert.Equal(-1, ScenePoseBounds.Measure(pose, TestContext.Current.CancellationToken)!.Maximum.Z);
        var collision = new SceneSurfaceQuery(pose, 3, node => !presentation.IsFlipbook(node),
            TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(0, 0, -5),
            collision.Nearest(pose, Vector3.Zero, -Vector3.UnitZ, 10, TestContext.Current.CancellationToken));
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([2, 3, 4], Visible(presentation, 5));
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(-5, presentation.MeasureBounds(pose, TestContext.Current.CancellationToken)!.Maximum.Z);
    }

    /// <summary>Different nested groups combine visibility through ancestry instead of overwriting a parent's inactive state.</summary>
    [Fact]
    public void IndependentNestedGroupsUseConjunctiveVisibility()
    {
        var document = Document([
            new SceneNode("outer0", Matrix4x4.Identity, [1, 2],
                presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("outer", 0, 2, 4))),
            FrameNode("inner", 0, 2, 2), FrameNode("inner", 1, 2, 2), FrameNode("outer", 1, 2, 4)
        ], [0, 3]);
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0, 1], Visible(presentation, 4));
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0, 2], Visible(presentation, 4));
        evaluator.EvaluateClip(pose, 0, 2, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([3], Visible(presentation, 4));
    }

    /// <summary>A canceled camera update preserves the visible frame; a later pose invalidates old picking until republished.</summary>
    [Fact]
    public async Task CancellationAndStalePickingRetainExactFrameAuthority()
    {
        var document = Document([FrameNode("group", 0, 2, 2), FrameNode("group", 1, 2, 2)]);
        var (evaluator, pose) = Rest(document);
        var camera = Camera();
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var provider = Provider(pose);
        var ray = camera.CreateRay(new Vector2(.5f, .5f));
        var request = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, ray,
            InspectionTriangleFaces.Both, presentation);
        Assert.Equal(0,
            provider.GetNodeIndex(Assert.Single(provider.Query(request, TestContext.Current.CancellationToken))
                .Target));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => presentation.Update(pose, camera, cancellation.Token));
        Assert.Equal(1, presentation.Version);
        Assert.True(presentation.IsVisible(0));
        Assert.Equal(0,
            provider.GetNodeIndex(Assert.Single(provider.Query(request, TestContext.Current.CancellationToken))
                .Target));
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => presentation.IsVisible(0));
        Assert.Throws<InvalidOperationException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var current = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, ray,
            InspectionTriangleFaces.Both, presentation);
        Assert.Equal(1,
            provider.GetNodeIndex(Assert.Single(provider.Query(current, TestContext.Current.CancellationToken))
                .Target));
        Assert.False(presentation.HasFrameableGeometry);
        Assert.Null(presentation.MeasureBounds(pose, TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid selected groups fail before a frame count can cause an unbounded allocation or ambiguous visibility.</summary>
    /// <param name="kind">The malformed group relationship.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void MalformedGroupsAreExplicitlyRejected(int kind)
    {
        SceneNode[] nodes = kind switch
        {
            0 => [FrameNode("group", 0, 2, 2)],
            1 => [FrameNode("group", 0, 2, 2), FrameNode("group", 0, 2, 2)],
            2 => [FrameNode("group", 0, 2, 2), FrameNode("group", 1, 3, 2)],
            3 => [FrameNode("group", 0, 2, 2), FrameNode("group", 1, 2, Math.BitIncrement(2))],
            4 =>
            [
                new SceneNode("parent", Matrix4x4.Identity, [1],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("group", 0, 2, 2))),
                FrameNode("group", 1, 2, 2)
            ],
            5 => [FrameNode("group", 0, 1, double.Epsilon)],
            _ => [FrameNode("group", 0, int.MaxValue, 2)]
        };
        var document = Document(nodes, kind == 4 ? [0] : null);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Only selected members form a group, and ordinal source identities remain distinct without trimming.</summary>
    [Fact]
    public void UnselectedMembersAndDifferentCaseDoNotMergeGroups()
    {
        var document = Document([
            FrameNode("group", 0, 1, 1), FrameNode("Group", 0, 1, 1),
            FrameNode("group ", 0, 1, 1), FrameNode("group", 0, 100, double.Epsilon)
        ], [0, 1, 2]);
        var (_, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Camera(), TestContext.Current.CancellationToken);
        Assert.Equal([0, 1, 2], Visible(presentation, 4));
        Assert.False(presentation.IsFlipbook(3));
        Assert.Equal("group ", document.Nodes[2].Presentation!.Flipbook!.GroupIdentity);
    }

    /// <summary>Scalar descriptors reject invalid frame ordinals and periods while retaining valid source metadata exactly.</summary>
    [Fact]
    public void DescriptorValidatesItsScalarDomain()
    {
        Assert.Throws<ArgumentException>(() => new SceneFlipbookFrame(" ", 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFlipbookFrame("g", 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFlipbookFrame("g", -1, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFlipbookFrame("g", 2, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFlipbookFrame("g", 0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFlipbookFrame("g", 0, 1, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFlipbookFrame("g", 0, 1, double.PositiveInfinity));
    }

    /// <summary>
    ///     Channel-free clips require explicit positive timing and typed presentation content; ordinary empty clips
    ///     remain invalid.
    /// </summary>
    [Fact]
    public void EmptyClipsRequireAnExplicitFlipbookClock()
    {
        var ordinary = Document([new SceneNode("ordinary", Matrix4x4.Identity, meshIndex: 0)]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(ordinary, TestContext.Current.CancellationToken));
        var valid = Document([FrameNode("single", 0, 1, 1)]);
        foreach (var duration in new float?[] { null, 0 })
        {
            var invalid = new ModelDocument("fixture", "invalid", valid.Scenes, valid.Nodes, valid.Meshes,
                animations: [new SceneAnimation("empty", [], durationSeconds: duration)]);
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.Validate(invalid, TestContext.Current.CancellationToken));
        }

        SceneValidation.Validate(valid, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Creates one frame with unchanged geometry, so only presentation visibility can distinguish overlapping
    ///     members.
    /// </summary>
    /// <param name="group">Exact group identity.</param>
    /// <param name="frame">Original frame ordinal.</param>
    /// <param name="count">Expected complete count.</param>
    /// <param name="period">Authored double cycle duration.</param>
    /// <returns>A root-ready source node carrying a visible triangle when selected.</returns>
    private static SceneNode FrameNode(string group, int frame, int count, double period)
    {
        return new SceneNode("frame", Matrix4x4.CreateTranslation(0, 0, -2), meshIndex: 0,
            presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame(group, frame, count, period)));
    }

    /// <summary>
    ///     Builds an exact source hierarchy with an empty-channel clip, allowing the existing evaluator to carry absolute
    ///     time.
    /// </summary>
    /// <param name="nodes">Authored nodes.</param>
    /// <param name="roots">Explicit roots, or every supplied node.</param>
    /// <returns>A valid source document whose unchanged geometry uses one reusable mesh.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<int>? roots = null)
    {
        var owned = nodes.ToArray();
        return new ModelDocument("fixture", "flipbook",
            [new SceneDefinition("scene", roots ?? Enumerable.Range(0, owned.Length))],
            owned, [new SceneMesh("triangle", [Triangle(0)])],
            animations: [new SceneAnimation("clock", [], durationSeconds: 4)]);
    }

    /// <summary>Creates the actual portable camera supplying both rendering pose and inspection rays.</summary>
    /// <returns>An immutable origin camera facing the literal negative-Z test triangles.</returns>
    private static CameraFrame Camera()
    {
        return new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, .1f, 10), 1);
    }

    /// <summary>Reads the public inherited visibility in original node order without computing expected animation state.</summary>
    /// <param name="presentation">A current complete presentation.</param>
    /// <param name="count">Original node count.</param>
    /// <returns>Owned identities of visible source nodes.</returns>
    private static int[] Visible(ScenePresentationWorkspace presentation, int count)
    {
        return Enumerable.Range(0, count).Where(presentation.IsVisible).ToArray();
    }
}
