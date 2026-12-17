// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using NativeDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;
using SourceDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises authored opaque ordering through real numerical poses and the native draw comparer.</summary>
/// <remarks>
///     Ranked fixtures use source-space numerical evaluation to retain source material declarations without renderer
///     capability admission. These tests do not establish native material admission, coplanar GPU coverage or full DDM
///     support. The ordinary sky fixture retains the normal evaluator and presentation admission.
/// </remarks>
public sealed class SceneAuthoredDrawOrderTests
{
    /// <summary>Signed priority spans opaque and masked placements before depth or source order, without subtraction overflow.</summary>
    [Fact]
    public void SignedPrioritiesOrderOpaqueAndMaskedPlacementsBeforeDepth()
    {
        var pose = SourcePose(Document(
            new Draw(2, Order: new SourceDrawOrder(int.MaxValue)),
            new Draw(8, SceneAlphaMode.Mask, new SourceDrawOrder(int.MinValue)),
            new Draw(4, Order: new SourceDrawOrder(10)),
            new Draw(6, SceneAlphaMode.Mask, new SourceDrawOrder(-10)),
            new Draw(5, Order: new SourceDrawOrder(0))));
        var order = new NativeDrawOrder(pose);

        AssertOrder(order, false, [1, 3, 4, 2, 0]);
        AssertOrder(order, true, [1, 3, 4, 2, 0]);
    }

    /// <summary>Uniform sorting at one priority follows the real camera while equal-depth draws retain source identity.</summary>
    /// <param name="sort">The explicit sorting policy shared by all four placements.</param>
    [Theory]
    [InlineData(SceneDrawSort.Authored)]
    [InlineData(SceneDrawSort.FrontToBack)]
    [InlineData(SceneDrawSort.BackToFront)]
    public void EqualPrioritySortTracksCameraReversalAndStableDepthTies(SceneDrawSort sort)
    {
        var declaration = new SourceDrawOrder(7, sort);
        var pose = SourcePose(Document(
            new Draw(6, Order: declaration),
            new Draw(2, SceneAlphaMode.Mask, declaration),
            new Draw(6, SceneAlphaMode.Mask, declaration),
            new Draw(8, Order: declaration)));
        var version = pose.Version;
        var positions = pose.GetWorldPositions(0).ToArray();
        var order = new NativeDrawOrder(pose);
        int[] forward = sort switch
        {
            SceneDrawSort.FrontToBack => [1, 0, 2, 3],
            SceneDrawSort.BackToFront => [3, 0, 2, 1],
            _ => [0, 1, 2, 3]
        };
        int[] reversed = sort switch
        {
            SceneDrawSort.FrontToBack => [3, 0, 2, 1],
            SceneDrawSort.BackToFront => [1, 0, 2, 3],
            _ => [0, 1, 2, 3]
        };

        AssertOrder(order, false, forward);
        AssertOrder(order, true, reversed);
        AssertOrder(order, false, forward);
        Assert.Equal(version, pose.Version);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>Different priority groups may choose different uniform sorts without creating cycles or unstable ties.</summary>
    [Fact]
    public void DifferentPrioritySortsRetainOneTotalOrderAcrossRepeatedCameraChanges()
    {
        var front = new SourceDrawOrder(20, SceneDrawSort.FrontToBack);
        var back = new SourceDrawOrder(-10, SceneDrawSort.BackToFront);
        var authored = new SourceDrawOrder(0);
        var pose = SourcePose(Document(
            new Draw(8, Order: front),
            new Draw(2, SceneAlphaMode.Mask, back),
            new Draw(6, SceneAlphaMode.Mask, front),
            new Draw(9, Order: back),
            new Draw(4, Order: authored),
            new Draw(7, SceneAlphaMode.Mask, authored),
            new Draw(6, Order: front)));
        var order = new NativeDrawOrder(pose);

        AssertOrder(order, false, [3, 1, 4, 5, 2, 6, 0]);
        AssertOrder(order, true, [1, 3, 4, 5, 0, 2, 6]);
        AssertOrder(order, false, [3, 1, 4, 5, 2, 6, 0]);
    }

    /// <summary>Undeclared world draws share priority zero and authored sorting with explicitly equivalent draws.</summary>
    [Fact]
    public void UndeclaredDrawsUseZeroPriorityAndAuthoredOrder()
    {
        var pose = SourcePose(Document(
            new Draw(9, SceneAlphaMode.Mask),
            new Draw(1, Order: new SourceDrawOrder(1)),
            new Draw(6, SceneAlphaMode.Mask, new SourceDrawOrder(0)),
            new Draw(8, Order: new SourceDrawOrder(-1)),
            new Draw(2)));
        var order = new NativeDrawOrder(pose);

        AssertOrder(order, false, [3, 0, 2, 4, 1]);
        AssertOrder(order, true, [3, 0, 2, 4, 1]);
    }

    /// <summary>Authored world priority does not move an opaque draw after transmission, transparency or additive effects.</summary>
    [Fact]
    public void RankedOpaqueDrawsRetainExistingWorldPassBoundaries()
    {
        var pose = SourcePose(Document(
            new Draw(2, SceneAlphaMode.Additive),
            new Draw(7, SceneAlphaMode.Blend),
            new Draw(1, Order: new SourceDrawOrder(int.MaxValue)),
            new Draw(8, Transmission: .5f),
            new Draw(5, SceneAlphaMode.Mask, new SourceDrawOrder(int.MinValue)),
            new Draw(9, SceneAlphaMode.Additive),
            new Draw(3, SceneAlphaMode.Blend),
            new Draw(2, SceneAlphaMode.Mask, Transmission: .5f)));
        var order = new NativeDrawOrder(pose);

        AssertOrder(order, false, [4, 2, 3, 7, 1, 6, 5, 0]);
        AssertOrder(order, true, [4, 2, 7, 3, 6, 1, 0, 5]);
        Assert.False(order.UsesOpaqueSnapshot(2));
        Assert.False(order.UsesOpaqueSnapshot(4));
        Assert.True(order.UsesOpaqueSnapshot(0));
        Assert.True(order.UsesOpaqueSnapshot(1));
        Assert.True(order.UsesOpaqueSnapshot(3));
    }

    /// <summary>Undeclared sky retains source order across alpha modes before the existing world passes.</summary>
    [Fact]
    public void UndeclaredSkyRetainsBackgroundOrderAcrossCameraChanges()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(
            new Draw(2, SceneAlphaMode.Blend),
            new Draw(8, SceneAlphaMode.Additive, Sky: true),
            new Draw(1, Sky: true),
            new Draw(6),
            new Draw(9, SceneAlphaMode.Additive),
            new Draw(7, SceneAlphaMode.Blend, Sky: true),
            new Draw(4, Transmission: .5f));
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        var order = new NativeDrawOrder(pose, presentation);

        foreach (var reversed in new[] { false, true, false })
        {
            var camera = Camera(reversed);
            presentation.Update(pose, camera, token);
            order.Update(Parameters(camera), presentation, token);
            Assert.Equal([1, 2, 5, 3, 6, 0, 4], order.Indices.ToArray());
            Assert.False(order.UsesOpaqueSnapshot(1));
            Assert.False(order.UsesOpaqueSnapshot(2));
            Assert.False(order.UsesOpaqueSnapshot(5));
        }
    }

    /// <summary>One explicit world declaration budgets priorities, sort rules and inspection scratch for every placement.</summary>
    /// <param name="declared">Whether one draw declares the otherwise equivalent zero-priority authored policy.</param>
    /// <param name="bytesPerInstance">Exact retained numeric payload, excluding array and object headers.</param>
    [Theory]
    [InlineData(false, 38)]
    [InlineData(true, 47)]
    public void OptionalOrderingStorageUsesExactPerInstanceBudget(bool declared, int bytesPerInstance)
    {
        var pose = SourcePose(Document(
            new Draw(2),
            new Draw(8, SceneAlphaMode.Mask),
            new Draw(4, Order: declared ? new SourceDrawOrder(0) : null),
            new Draw(6)));
        Assert.Equal(4, pose.Instances.Count);
        var exactBytes = (long)bytesPerInstance * pose.Instances.Count;

        Assert.Throws<InvalidOperationException>(() => new NativeDrawOrder(pose, maximumBytes: exactBytes - 1));
        var order = new NativeDrawOrder(pose, maximumBytes: exactBytes);
        Assert.Equal(declared, order.HasAuthoredOrdering);
        AssertOrder(order, false, [0, 1, 2, 3]);
        if (declared)
        {
            Assert.Equal([0, 1, 2, 3], order.GetInspectionIndices(0, pose.Instances.Count).ToArray());
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => { order.GetInspectionIndices(0, pose.Instances.Count); });
        }
    }

    /// <summary>Candidate subsets retain original instance identities and stable equal-depth ties across scratch reuse.</summary>
    [Fact]
    public void InspectionRangeReordersOriginalCandidatesWithoutChangingVisibleDraws()
    {
        var coplanar = new SourceDrawOrder(0, SceneDrawSort.FrontToBack);
        var pose = SourcePose(Document(
            new Draw(3, Order: new SourceDrawOrder(-20)),
            new Draw(4, Order: new SourceDrawOrder(20)),
            new Draw(4, SceneAlphaMode.Mask, coplanar),
            new Draw(4, Order: coplanar),
            new Draw(4, Order: new SourceDrawOrder(10)),
            new Draw(7, Order: new SourceDrawOrder(-30))));
        var order = new NativeDrawOrder(pose);

        foreach (var reversed in new[] { false, true, false })
        {
            AssertOrder(order, reversed, [5, 0, 2, 3, 4, 1]);
            Assert.Equal([2, 3, 4, 1], order.GetInspectionIndices(1, 4).ToArray());
            Assert.Equal([5, 4], order.GetInspectionIndices(4, 2).ToArray());
            Assert.Equal([2, 3, 4, 1], order.GetInspectionIndices(1, 4).ToArray());
            Assert.Equal([5, 0, 2, 3, 4, 1], order.Indices.ToArray());
        }
    }

    /// <summary>A raw inspection range retains its requested source candidates even when global frustum culling omitted one.</summary>
    [Fact]
    public void InspectionRangeRetainsCandidatesOmittedFromGlobalVisibility()
    {
        var pose = SourcePose(Document(
            new Draw(2, Order: new SourceDrawOrder(0)),
            new Draw(4, Order: new SourceDrawOrder(10)),
            new Draw(200, SceneAlphaMode.Mask, new SourceDrawOrder(-10))));
        var order = new NativeDrawOrder(pose);

        AssertOrder(order, false, [0, 1]);
        Assert.Equal([2, 1], order.GetInspectionIndices(1, 2).ToArray());
        Assert.Equal([0, 1], order.Indices.ToArray());
    }

    /// <summary>Culled candidates retain current camera depths for raw inspection ranges over reversal and return.</summary>
    /// <param name="sort">The uniform explicit depth ordering of visible and culled world draws.</param>
    [Theory]
    [InlineData(SceneDrawSort.FrontToBack)]
    [InlineData(SceneDrawSort.BackToFront)]
    public void InspectionDepthIncludesCulledCandidatesAcrossCameraChanges(SceneDrawSort sort)
    {
        var declaration = new SourceDrawOrder(4, sort);
        var pose = SourcePose(Document(
            new Draw(2, Order: declaration), new Draw(4, SceneAlphaMode.Mask, declaration),
            new Draw(200, Order: declaration)));
        var order = new NativeDrawOrder(pose);

        foreach (var reversed in new[] { false, true, false })
        {
            var increasing = sort == SceneDrawSort.FrontToBack != reversed;
            int[] visible = increasing ? [0, 1] : [1, 0];
            int[] candidates = increasing ? [0, 1, 2] : [2, 1, 0];
            AssertOrder(order, reversed, visible);
            Assert.Equal(candidates, order.GetInspectionIndices(0, 3).ToArray());
            Assert.Equal(visible, order.Indices.ToArray());
        }
    }

    /// <summary>Candidate ranges reject negative and overflowing bounds while accepting an empty range at the domain end.</summary>
    [Fact]
    public void InspectionRangeValidatesBoundsAndAcceptsEmptyEnd()
    {
        var pose = SourcePose(Document(
            new Draw(2, Order: new SourceDrawOrder(0)), new Draw(4), new Draw(6)));
        var order = new NativeDrawOrder(pose);
        AssertOrder(order, false, [0, 1, 2]);
        Assert.Empty(order.GetInspectionIndices(pose.Instances.Count, 0).ToArray());
        (int First, int Count)[] invalidRanges = [(-1, 1), (0, -1), (4, 0), (2, 2), (1, int.MaxValue)];

        foreach (var (first, count) in invalidRanges)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { order.GetInspectionIndices(first, count); });
        }
    }

    /// <summary>Creates separate meshes and materials with repeated labels so only source indices identify placements.</summary>
    /// <param name="draws">Declarations in original traversal order.</param>
    /// <returns>An immutable scene with unchanged triangle geometry and one mesh per placement.</returns>
    private static ModelDocument Document(params Draw[] draws)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-.25f, -.25f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(.25f, -.25f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, .25f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var nodes = new List<SceneNode>();
        var meshes = new List<SceneMesh>();
        var materials = new List<SceneMaterial>();
        for (var index = 0; index < draws.Length; index++)
        {
            var draw = draws[index];
            nodes.Add(new SceneNode("placement", Matrix4x4.CreateTranslation(0, 0, draw.Z), meshIndex: index,
                presentation: draw.Sky ? new SceneNodePresentation(true) : null));
            meshes.Add(new SceneMesh("mesh", [new ScenePrimitive("surface", vertices, [0, 1, 2], index)]));
            materials.Add(new SceneMaterial("surface", Vector4.One, alphaMode: draw.Alpha,
                unlit: draw.Transmission <= 0)
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                TransmissionFactor = draw.Transmission,
                RenderState = draw.Order is null ? null : new SceneRenderState(drawOrder: draw.Order)
            });
        }

        return new ModelDocument("fixture", "authored draw order",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Count))], nodes, meshes, materials);
    }

    /// <summary>Publishes real numerical positions while retaining source material state solely for comparer tests.</summary>
    /// <param name="document">The unchanged document with supported ordering declarations.</param>
    /// <returns>A completed numerical pose; renderer capability admission has deliberately not been performed.</returns>
    private static ScenePoseWorkspace SourcePose(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return pose;
    }

    /// <summary>Checks the final sequence and every comparer pair against the explicit expected total order.</summary>
    /// <param name="order">Reusable ordering storage for the completed pose.</param>
    /// <param name="reversed">Whether the camera observes the same geometry from the opposite side.</param>
    /// <param name="expected">Original instance indices in independently specified draw order.</param>
    private static void AssertOrder(NativeDrawOrder order, bool reversed, int[] expected)
    {
        order.Update(Parameters(Camera(reversed)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, order.Indices.ToArray());
        for (var left = 0; left < expected.Length; left++)
        {
            Assert.Equal(0, order.Compare(expected[left], expected[left]));
            for (var right = left + 1; right < expected.Length; right++)
            {
                Assert.True(order.Compare(expected[left], expected[right]) < 0);
                Assert.True(order.Compare(expected[right], expected[left]) > 0);
            }
        }
    }

    /// <summary>
    ///     Places a coherent camera on either side of ordinary fixtures; the deliberate far-out candidate remains
    ///     clipped.
    /// </summary>
    /// <param name="reversed">Whether the eye and forward direction observe from positive Z.</param>
    /// <returns>A real orthographic camera with finite clipping planes.</returns>
    private static CameraFrame Camera(bool reversed)
    {
        return new CameraFrame(
            new CameraPose(new Vector3(0, 0, reversed ? 20 : -10), reversed ? -Vector3.UnitZ : Vector3.UnitZ,
                Vector3.UnitY), CameraLens.Orthographic(8, .1f, 100), 1);
    }

    /// <summary>Supplies one camera publication to both clip rejection and depth ordering.</summary>
    /// <param name="camera">The coherent camera frame.</param>
    /// <returns>Native parameters with fixed finite lighting.</returns>
    private static SceneRenderParameters Parameters(CameraFrame camera)
    {
        return new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
    }

    /// <summary>Retains independent source placement, material, alpha and optional presentation declarations.</summary>
    /// <param name="Z">Source translation along the camera axis.</param>
    /// <param name="Alpha">Portable alpha category.</param>
    /// <param name="Order">Optional authored world ordering.</param>
    /// <param name="Sky">Whether the node belongs to the background.</param>
    /// <param name="Transmission">Portable PBR transmission fraction.</param>
    private readonly record struct Draw(
        float Z,
        SceneAlphaMode Alpha = SceneAlphaMode.Opaque,
        SourceDrawOrder? Order = null,
        bool Sky = false,
        float Transmission = 0);
}
