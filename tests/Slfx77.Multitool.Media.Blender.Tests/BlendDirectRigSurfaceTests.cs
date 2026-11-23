// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises the complete direct surface comparison with original byte-weighted geometry.</summary>
public sealed class BlendDirectRigSurfaceTests
{
    /// <summary>Counts and checks every vertex in both original placements at rest and in motion.</summary>
    [Fact]
    public async Task RestAndMovingClipCoverBothInstancesOfTheSameMesh()
    {
        var token = TestContext.Current.CancellationToken;
        var phases = await BlendDirectRigSurface.AnalyzeAsync(Prepare(255, token), token);
        Assert.Equal(2, phases.Count);
        Assert.Null(phases[0].AnimationIndex);
        Assert.Equal(0, phases[1].AnimationIndex);
        Assert.All(phases, phase =>
        {
            Assert.Equal(8, phase.VertexCount);
            Assert.InRange(phase.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(phase.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
            Assert.Equal(0, phase.UndefinedZeroNormalCount);
        });
    }

    /// <summary>A changed vertex must still fail when Blender normalizes its weights.</summary>
    [Fact]
    public async Task NativeNormalizationDoesNotHideAnOriginalUnderweightedVertex()
    {
        var token = TestContext.Current.CancellationToken;
        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlendDirectRigSurface.AnalyzeAsync(Prepare(127, token), token));
        Assert.Contains("vertex 3", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Adjacent time windows remeasure a previous failure before revisiting the other vertices.</summary>
    [Fact]
    public void RefiningARejectedWindowChecksItsFailingVertexFirst()
    {
        var token = TestContext.Current.CancellationToken;
        var work = 0;
        var surface = new BlendDirectRigSurface(Prepare(127, token), count => work += count, null, token);
        var start = .25f;
        var stop = MathF.BitIncrement(start);
        work = 0;
        Assert.Null(surface.TryMeasure(0, start, stop, token));
        var firstWork = work;
        work = 0;
        Assert.Null(surface.TryMeasure(0, start, stop, token));
        Assert.True(work < firstWork);

        var error = Assert.Throws<NotSupportedException>(() => surface.TryMeasure(0, start, start, token));
        Assert.Contains("vertex 3", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(255, .25f, .75f, true)]
    [InlineData(255, .000001f, .999999f, true)]
    [InlineData(127, .25f, .75f, false)]
    public void ComparesTheMovingSurfaceAtTheSameTime(byte finalWeight, float first, float last, bool agrees)
    {
        var token = TestContext.Current.CancellationToken;
        var surface = new BlendDirectRigSurface(Prepare(finalWeight, token, .125f), static _ => { }, null, token);
        var measured = surface.TryMeasure(0, first, last, token);
        if (agrees)
        {
            Assert.NotNull(measured);
            Assert.Equal(8, measured.VertexCount);
            Assert.InRange(measured.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
        }
        else
        {
            Assert.Null(measured);
        }
    }

    private static BlendDirectRigSet Prepare(byte finalWeight, CancellationToken token, float travel = .0001f)
    {
        var joint = new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24));
        var skin = new SceneSkin("skin", [0], [Matrix4x4.Identity], 0);
        var lanes = SceneSkinInfluences.FromGranny2FourWeightSse(new int[16],
            [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, finalWeight, 0, 0, 0]);
        var motion = new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, travel, 0, 0]);
        var track = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, motion, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var source = new ModelDocument("granny2", "instanced", [new SceneDefinition("scene", [0, 1, 2])],
            [joint, new SceneNode("a", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
             new SceneNode("b", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("quad", [BlendTestScenes.Quad(faces: false, skinInfluences: lanes)])],
            skins: [skin], animations: [new SceneAnimation("shift", [], matrixTracks: [new SceneMatrixTrack(0, track)],
                durationSeconds: 1)], sourceBasis: BlendTestScenes.ZUp, units: new SceneUnits(1, SceneValueProvenance.Authored));
        var rest = new BlendDirectRigRest([null], [1], [Matrix4x4.Identity], [Matrix4x4.Identity], Matrix4x4.Identity)
        {
            NativeParenting = new BlendDirectRigNativeRest([Matrix4x4.Identity], [1])
        };
        return Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(source, 1, [rest], token));
    }
}
