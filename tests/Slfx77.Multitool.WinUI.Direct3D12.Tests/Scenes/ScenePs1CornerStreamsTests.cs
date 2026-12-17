// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Direct3D12;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1CornerTestScenes;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     The corner streams of the PS1 GPU route: the corner record's layout, target checks, the ring's measured budget
///     and restaging only touched placements. The readbacks are <see cref="ScenePs1CornerStreamsGpuTests" />.
/// </summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePs1CornerStreamsTests
{
    private const string WindowsReason = "The PS1 GPU route requires Windows D3D12 and D3DCompiler.";

    /// <summary>Reports whether native calls are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>The corner record is the stream's 52 bytes in the input layout's order.</summary>
    [Fact]
    public void TheCornerRecordIsTheStreamLayout()
    {
        Assert.Equal(ScenePs1Corner.Stride, System.Runtime.CompilerServices.Unsafe.SizeOf<ScenePs1Corner>());
        var elements = ScenePs1GpuPipelines.CornerInputElements;
        Assert.Equal(ScenePs1GpuPipelines.InputElements.Length + 4, elements.Length);
        Assert.All(elements.Skip(ScenePs1GpuPipelines.InputElements.Length),
            static element => Assert.Equal((uint)ScenePs1GpuPipelines.CornerSlot, element.Slot));
        Assert.Equal(new uint[] { 0, 16, 32, 40 },
            elements.Skip(ScenePs1GpuPipelines.InputElements.Length).Select(static element => element.AlignedByteOffset));
    }

    /// <summary>
    ///     A target names a primitive the route draws, once, with at least one channel; a document without programs has
    ///     none to touch; a source without targets adds no corner family; the fill is off unless asked for.
    /// </summary>
    [Fact]
    public void TargetsAreCheckedByName()
    {
        var document = TwoQuads();
        NotSupportedException Refuse(params ScenePs1CornerTarget[] targets)
        {
            return Assert.Throws<NotSupportedException>(() =>
                ScenePs1GpuRoutePlan.Create(document, new TestSource(targets, Keep), ScenePs1GpuRouteOptions.Default));
        }

        Assert.Contains("is not a primitive of the document",
            Refuse(new ScenePs1CornerTarget(0, 2, ScenePs1CornerChannels.Color)).Message,
            StringComparison.Ordinal);
        Assert.Contains("replaces None", Refuse(new ScenePs1CornerTarget(0, 0, ScenePs1CornerChannels.None)).Message,
            StringComparison.Ordinal);
        Assert.Contains("replaces 8", Refuse(new ScenePs1CornerTarget(0, 0, (ScenePs1CornerChannels)8)).Message,
            StringComparison.Ordinal);
        Assert.Contains("is named twice", Refuse(new ScenePs1CornerTarget(0, 1, ScenePs1CornerChannels.TexCoord),
            new ScenePs1CornerTarget(0, 1, ScenePs1CornerChannels.Color)).Message, StringComparison.Ordinal);

        var refusal = Assert.Throws<NotSupportedException>(() => ScenePs1GpuRoutePlan.Create(
            StripPrograms(document), new TestSource([new ScenePs1CornerTarget(0, 0, ScenePs1CornerChannels.Color)],
                Keep), ScenePs1GpuRouteOptions.Default));
        Assert.Contains("has no PS1 GPU program", refusal.Message, StringComparison.Ordinal);

        var empty = ScenePs1GpuRoutePlan.Create(document, new TestSource([], Keep), ScenePs1GpuRouteOptions.Default);
        Assert.Null(empty.Corners);
        Assert.Empty(empty.CornerTargets);
        Assert.False(empty.InspectionFill);
        var planned = ScenePs1GpuRoutePlan.Create(document,
            new TestSource([new ScenePs1CornerTarget(0, 1, ScenePs1CornerChannels.ClipPosition)], Keep),
            new ScenePs1GpuRouteOptions { InspectionFill = true });
        Assert.NotNull(planned.Corners);
        Assert.Equal(ScenePs1CornerChannels.ClipPosition, planned.CornerTargets[(0, 1)]);
        Assert.True(planned.InspectionFill);
        // The stock declarations are unchanged: the corner stream is bound by the route, not declared to Shared.
        Assert.Equal(ScenePs1GpuRoutePlan.Create(document).Primitives.Select(static route => route.Attributes.Count),
            planned.Primitives.Select(static route => route.Attributes.Count));
    }

    /// <summary>
    ///     Only the touched primitive's placements are written, once per view per recording, each frame carrying the
    ///     placement's pose; the slot holds two views of every placement and a third faults by name; the budget is the
    ///     measured allocation of one slot's block times the slots; an omitted placement binds nothing; a value that is
    ///     not finite faults.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void OnlyTouchedPlacementsAreRestaged()
    {
        // Mesh 0 holds four quads and two nodes place it; mesh 1 holds one quad. The source touches mesh 0 primitive 2
        // and leaves node 1's placement out on the second frame.
        var quads = Enumerable.Range(0, 4).Select(static index => Quad(0, 4 + index * 8, 4, 10 + index * 8, 10,
            (64, 64, 64))).ToArray();
        var document = Document([Material("flat", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true),
                null)], [], [new SceneMesh("four", quads), new SceneMesh("one", [Quad(0, 40, 40, 50, 50, (8, 8, 8))])],
            [
                new SceneNode("a", Matrix4x4.Identity, meshIndex: 0), new SceneNode("b", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("c", Matrix4x4.Identity, meshIndex: 1)
            ]);
        var pose = Rest(document);
        var source = new TestSource([new ScenePs1CornerTarget(0, 2, ScenePs1CornerChannels.Color)],
            (in ScenePs1CornerFrame frame) =>
            {
                Assert.Same(pose, frame.Pose);
                foreach (ref var corner in frame.Corners)
                {
                    corner.Color = new Vector4((float)frame.PresentationTimeSeconds, 0.5f, 0.25f, 1f);
                }

                return !(frame.NodeIndex == 1 && frame.PresentationTimeSeconds > 0.5);
            });
        var plan = ScenePs1GpuRoutePlan.Create(document, source, ScenePs1GpuRouteOptions.Default);
        using var device = ShaderPipelineGpuFixture.CreateWarpDevice();
        using var streams = new ScenePs1CornerStreams(device, document, source, plan.CornerTargets, 2);
        Assert.Equal(2L * 4 * ScenePs1Corner.Stride * ScenePs1CornerStreams.ViewsPerPlacement, streams.SlotBytes);
        var allocation = (long)device.GetResourceAllocationInfo(0,
            ResourceDescription.Buffer((ulong)streams.SlotBytes)).SizeInBytes;
        Assert.Equal(2 * allocation, streams.BudgetBytes);
        Assert.Equal(0, streams.AllocatedBytes);
        Assert.Throws<InvalidOperationException>(() =>
            streams.Stage(Placement(pose, 0, 0, 0, 2, 0, Matrix4x4.Identity)));

        var view = Matrix4x4.CreateScale(0.5f);
        var instances = document.Nodes.SelectMany((node, index) =>
            document.Meshes[node.MeshIndex!.Value].Primitives.Select((_, primitive) =>
                (Node: index, Mesh: node.MeshIndex!.Value, Primitive: primitive))).ToArray();
        for (var frame = 0; frame < 2; frame++)
        {
            streams.BeginFrame(frame);
            // Every instance is recorded; only the touched one is staged, as the route asks only for it.
            for (var instance = 0; instance < instances.Length; instance++)
            {
                var (node, mesh, primitive) = instances[instance];
                if (streams.ChannelsOf(mesh, primitive) is null)
                {
                    continue;
                }

                var first = streams.Stage(Placement(pose, instance, node, mesh, primitive, frame, view));
                // The inspection pass of the same recording binds the same range.
                var again = streams.Stage(Placement(pose, instance, node, mesh, primitive, frame, view));
                Assert.Equal(first?.BufferLocation, again?.BufferLocation);
                Assert.Equal(node == 1 && frame == 1, first is null);
            }

            streams.OnSubmissionOutcome(Core.Lifetime.SubmissionOutcome.Submitted);
            Assert.False(streams.IsFrameOpen);
        }

        Assert.Equal(new ScenePs1CornerStatistics(2, 3, 12, 4, 1), streams.Statistics);
        Assert.All(source.Calls, static call => Assert.Equal((0, 2), (call.Mesh, call.Primitive)));
        Assert.Equal(4, source.Calls.Count);
        Assert.Equal(2 * allocation, streams.AllocatedBytes);

        // Two views of both placements fill the slot; a third view faults by name.
        streams.BeginFrame(0);
        var other = Matrix4x4.CreateScale(0.25f);
        foreach (var matrix in (Matrix4x4[])[view, other])
        {
            Assert.NotNull(streams.Stage(Placement(pose, 2, 0, 0, 2, 0, matrix)));
            Assert.NotNull(streams.Stage(Placement(pose, 6, 1, 0, 2, 0, matrix)));
        }

        var full = Assert.Throws<InvalidOperationException>(() =>
            streams.Stage(Placement(pose, 2, 0, 0, 2, 0, Matrix4x4.CreateScale(0.125f))));
        Assert.Contains("needs more", full.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => streams.Stage(Placement(pose, 0, 0, 0, 0, 0, view)));

        var broken = new TestSource([new ScenePs1CornerTarget(0, 2, ScenePs1CornerChannels.ClipPosition)],
            static (in ScenePs1CornerFrame frame) =>
            {
                frame.Corners[1].ClipPosition = new Vector4(float.NaN, 0, 0, 1);
                return true;
            });
        using var faulting = new ScenePs1CornerStreams(device, document, broken,
            ScenePs1GpuRoutePlan.Create(document, broken, ScenePs1GpuRouteOptions.Default).CornerTargets, 2);
        faulting.BeginFrame(0);
        var nonFinite = Assert.Throws<InvalidOperationException>(() =>
            faulting.Stage(Placement(pose, 2, 0, 0, 2, 0, view)));
        Assert.Contains("not finite at corner 1", nonFinite.Message, StringComparison.Ordinal);
    }
}
