// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the one layer visibility rule, its selection state and versions, and how the presentation publishes it
///     beside authored visibility.
/// </summary>
public sealed class SceneLayerVisibilityTests
{
    private static readonly bool[] DefaultShown = [true, true, true, false, true];
    private static readonly bool[] SecondShown = [true, false, false, true, true];
    private static readonly bool[] NoneShown = [true, false, false, false, false];

    /// <summary>
    ///     Listed nodes follow any selected set that lists them, unlisted nodes follow their parent, and a shown
    ///     descendant under a hidden listed ancestor stays shown.
    /// </summary>
    [Fact]
    public void ListedNodesFollowTheirSetsAndUnlistedNodesTheirParent()
    {
        var document = Hierarchy();
        Assert.Equal(DefaultShown, SceneLayerVisibility.ResolveLocal(document));
        var states = new Dictionary<string, bool> { ["first"] = false, ["second"] = true };
        Assert.Equal(SecondShown, SceneLayerVisibility.ResolveLocal(document, states));
        states["second"] = false;
        Assert.Equal(NoneShown, SceneLayerVisibility.ResolveLocal(document, states));
        Assert.All(SceneLayerVisibility.ResolveLocal(Hierarchy([])), static shown => Assert.True(shown));
    }

    /// <summary>
    ///     The array form needs no document and refuses mismatched, out-of-range and cyclic input, including a bad
    ///     parent or a cycle made only of listed nodes, whose flags would not need their parents.
    /// </summary>
    [Fact]
    public void ArrayRuleRefusesMalformedInput()
    {
        int[] parents = [-1, 0, 1];
        IReadOnlyList<IReadOnlyList<int>> members = [[1], [2, 2]];
        Assert.Equal([true, false, true], SceneLayerVisibility.ResolveLocal(parents, members, [false, true]));
        Assert.Equal([true, true, true], SceneLayerVisibility.ResolveLocal(parents, members, [true, true]));
        Assert.Throws<ArgumentException>(() => SceneLayerVisibility.ResolveLocal(parents, members, [true]));
        Assert.Throws<ArgumentException>(() =>
            SceneLayerVisibility.ResolveLocal(parents, [[3]], [true]));
        Assert.Throws<ArgumentException>(() =>
            SceneLayerVisibility.ResolveLocal([-1, 5], [], []));
        Assert.Throws<ArgumentException>(() =>
            SceneLayerVisibility.ResolveLocal([1, 0], [], []));
        Assert.Throws<ArgumentException>(() =>
            SceneLayerVisibility.ResolveLocal([-1, 9], [[1]], [true]));
        Assert.Throws<ArgumentException>(() =>
            SceneLayerVisibility.ResolveLocal([-1, 2, 1], [[1, 2]], [true]));
    }

    /// <summary>Showing an exclusive set hides its group siblings; hiding never shows another; versions count changes.</summary>
    [Fact]
    public void ExclusiveGroupsDefaultsAndVersions()
    {
        var layers = new SceneLayerVisibility(Hierarchy(Exclusive()));
        var initial = layers.States;
        Assert.True(initial["lod:0"]);
        Assert.False(initial["lod:1"]);
        Assert.Equal(0, layers.Version);

        Assert.True(layers.SetShown("lod:1", true));
        Assert.False(layers.States["lod:0"]);
        Assert.True(layers.States["lod:1"]);
        Assert.True(initial["lod:0"]);
        Assert.False(layers.IsNodeShown(1));
        Assert.True(layers.IsNodeShown(3));
        var changed = layers.Version;
        Assert.NotEqual(0, changed);

        Assert.False(layers.SetShown("lod:1", true));
        Assert.Equal(changed, layers.Version);
        Assert.True(layers.SetShown("lod:1", false));
        Assert.All(layers.States.Values, static shown => Assert.False(shown));
        Assert.True(layers.Reset());
        Assert.True(layers.States["lod:0"]);
        Assert.False(layers.Reset());
        Assert.Throws<ArgumentException>(() => layers.SetShown("missing", true));
        Assert.Throws<ArgumentOutOfRangeException>(() => layers.IsNodeShown(5));
    }

    /// <summary>A state table applies as one change, ignores undeclared identities and refuses two shown alternatives.</summary>
    [Fact]
    public void StateTablesApplyOverDefaults()
    {
        var document = Hierarchy(Exclusive());
        var layers = new SceneLayerVisibility(document, new Dictionary<string, bool> { ["lod:1"] = true });
        Assert.False(layers.States["lod:0"]);
        Assert.Equal(0, layers.Version);
        Assert.False(layers.Apply(new Dictionary<string, bool> { ["unknown"] = false }));
        Assert.True(layers.Apply(new Dictionary<string, bool> { ["lod:0"] = true }));
        Assert.False(layers.States["lod:1"]);
        var both = new Dictionary<string, bool> { ["lod:0"] = true, ["lod:1"] = true };
        Assert.Throws<ArgumentException>(() => layers.Apply(both));
        Assert.Throws<ArgumentException>(() => new SceneLayerVisibility(document, both));
        Assert.True(layers.States["lod:0"]);
    }

    /// <summary>
    ///     The presentation ANDs the layer answer into published visibility without passing it to children, notices a
    ///     toggle as stale, and leaves the pose untouched.
    /// </summary>
    [Fact]
    public void PresentationPublishesTheLayerTermWithoutInheritingIt()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Hierarchy();
        var pose = Posed(document);
        var layers = new SceneLayerVisibility(document);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, layers, token);
        Assert.True(ScenePresentationWorkspace.HasEffects(document));
        Assert.Same(layers, presentation.Layers);
        Assert.False(presentation.IsCurrentFor(pose));
        presentation.Update(pose, null, token);
        Assert.True(presentation.IsCurrentFor(pose));
        Assert.Equal(DefaultShown, Visible(presentation, document));

        var poseVersion = pose.Version;
        Assert.True(layers.Apply(new Dictionary<string, bool> { ["first"] = false, ["second"] = true }));
        Assert.False(presentation.IsCurrentFor(pose));
        presentation.Update(pose, null, token);
        Assert.True(presentation.IsCurrentFor(pose));
        Assert.Equal(layers.Version, presentation.LayersVersion);
        Assert.Equal(SecondShown, Visible(presentation, document));
        Assert.Equal(poseVersion, pose.Version);
    }

    /// <summary>Authored rest visibility still passes to children, so a layer cannot reveal an authored-hidden subtree.</summary>
    [Fact]
    public void AuthoredVisibilityStillInheritsUnderLayers()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Hierarchy(hideFirst: true);
        var pose = Posed(document);
        var layers = new SceneLayerVisibility(document, new Dictionary<string, bool> { ["second"] = true });
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, layers, token);
        presentation.Update(pose, null, token);
        Assert.False(presentation.IsVisible(1));
        Assert.False(presentation.IsVisible(2));
        Assert.False(presentation.IsVisible(3));
        Assert.True(presentation.IsVisible(4));
    }

    /// <summary>A presentation built without a shared state draws the source defaults and refuses another document's state.</summary>
    [Fact]
    public void PresentationWithoutSharedStateDrawsDefaults()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Hierarchy();
        var pose = Posed(document);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, token);
        Assert.NotNull(presentation.Layers);
        presentation.Update(pose, null, token);
        Assert.Equal(DefaultShown, Visible(presentation, document));
        Assert.Throws<ArgumentException>(() =>
            ScenePresentationWorkspace.CreateForPose(pose, new SceneLayerVisibility(Hierarchy()), token));
        Assert.Null(ScenePresentationWorkspace.CreateForPose(Posed(Hierarchy([])), token).Layers);
    }

    /// <summary>Preview bounds frame shown geometry and fall back to all geometry when the states hide every node.</summary>
    [Fact]
    public void PreviewBoundsFrameShownGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Placed();
        var pose = Posed(document);
        var layers = new SceneLayerVisibility(document);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, layers, token);
        Assert.Equal(11f, Bounds(presentation, pose).Maximum.X);
        layers.SetShown("far", false);
        Assert.Equal(1f, Bounds(presentation, pose).Maximum.X);
        layers.SetShown("near", false);
        Assert.Equal(11f, Bounds(presentation, pose).Maximum.X);

        static Bounds3 Bounds(ScenePresentationWorkspace presentation, ScenePoseWorkspace pose)
        {
            var bounds = presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken);
            Assert.NotNull(bounds);
            return bounds;
        }
    }

    /// <summary>Copies the published visibility of every node.</summary>
    /// <param name="presentation">An updated presentation.</param>
    /// <param name="document">Its document.</param>
    /// <returns>One flag per node.</returns>
    private static bool[] Visible(ScenePresentationWorkspace presentation, ModelDocument document)
    {
        return Enumerable.Range(0, document.Nodes.Count).Select(presentation.IsVisible).ToArray();
    }

    /// <summary>Evaluates the rest pose of a document's only scene.</summary>
    /// <param name="document">The source.</param>
    /// <returns>A published pose.</returns>
    private static ScenePoseWorkspace Posed(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(workspace, token);
        return workspace;
    }

    /// <summary>Two sets of one exclusive group, listing nodes 1 and 3.</summary>
    /// <returns>The declarations.</returns>
    private static SceneLayerSet[] Exclusive()
    {
        return
        [
            new SceneLayerSet("lod:0", "same", [1], true, "source.kind", "lod"),
            new SceneLayerSet("lod:1", "same", [3], false, "source.kind", "lod")
        ];
    }

    /// <summary>
    ///     Builds root 0 with children 1 and 4, node 2 under 1 and node 3 under 2; by default set "first" lists 1 and 4
    ///     and is on, set "second" lists 3 and 4 and is off.
    /// </summary>
    /// <param name="layers">Replacement declarations, or null for the default pair.</param>
    /// <param name="hideFirst">Whether node 1 is hidden by authored rest visibility.</param>
    /// <returns>A mesh-free source document.</returns>
    private static ModelDocument Hierarchy(SceneLayerSet[]? layers = null, bool hideFirst = false)
    {
        return new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 4]),
                new SceneNode("first", Matrix4x4.Identity, [2]) { Visible = !hideFirst },
                new SceneNode("inherits", Matrix4x4.Identity, [3]), new SceneNode("listed", Matrix4x4.Identity),
                new SceneNode("overlap", Matrix4x4.Identity)
            ],
            [],
            layerSets: layers ??
            [
                new SceneLayerSet("first", "same", [1, 4], true, "source.kind"),
                new SceneLayerSet("second", "same", [3, 4], false, "source.kind")
            ]);
    }

    /// <summary>Places one triangle at the origin (set "near") and one ten units along X (set "far"), both on.</summary>
    /// <returns>A lit source document with two root nodes.</returns>
    private static ModelDocument Placed()
    {
        return new ModelDocument("fixture", "bounds", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("near", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("far", Matrix4x4.CreateTranslation(10, 0, 0), meshIndex: 0)
            ],
            [
                new SceneMesh("triangle", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ],
            [new SceneMaterial("same", Vector4.One, unlit: false)],
            layerSets:
            [
                new SceneLayerSet("near", "same", [0], true, "source.kind"),
                new SceneLayerSet("far", "same", [1], true, "source.kind")
            ]);
    }
}
