// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that singleton refinement decisions follow the actual retained native source samples.</summary>
public sealed class BlendNativeSingletonSampleTests
{
    private static readonly int[] Nodes = [0, 1];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Positions = [0, 0, 0, 1f / 8192f, 0, 0];
    private static readonly float[] AddedPoint = [.25f];

    /// <summary>A point remains refinable until every native track samples it; rest and absent-track clips cannot add keys.</summary>
    [Fact]
    public void SingletonRequiresSamplesInEveryNativeTrack()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, Nodes, token);
        var preparation = new BlendGrannySrtPreparation();
        var curves = BlendAnimationCurves.Enumerate(source.Animations[0]).ToArray();
        Assert.Equal(2, curves.Length);
        var initial = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);

        Assert.True(initial.Enclose(.25f, .25f, token).HasAbsentNativeSample);
        Assert.False(initial.Enclose(0, 0, token).HasAbsentNativeSample);
        Assert.False(initial.Enclose(1, 1, token).HasAbsentNativeSample);
        Assert.False(initial.Enclose(0, 1, token).HasAbsentNativeSample);

        preparation.RefineGranny2(curves[0], AddedPoint, token);
        var partial = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);
        Assert.True(partial.Enclose(.25f, .25f, token).HasAbsentNativeSample);

        preparation.RefineGranny2(curves[1], AddedPoint, token);
        var complete = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);
        Assert.False(complete.Enclose(.25f, .25f, token).HasAbsentNativeSample);
        Assert.True(complete.Enclose(.75f, .75f, token).HasAbsentNativeSample);

        var rest = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, preparation, 1, token);
        var absent = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 1, preparation, 1, token);
        Assert.False(rest.Enclose(0, 0, token).HasAbsentNativeSample);
        Assert.False(absent.Enclose(.25f, .25f, token).HasAbsentNativeSample);
    }

    /// <summary>
    ///     Present and missing points in dense candidates charge local searches without retrieving whole cached key
    ///     lists.
    /// </summary>
    [Fact]
    public void DenseSingletonMembershipKeepsPersistentQueryWorkLocal()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, Nodes, token);
        var preparation = new BlendGrannySrtPreparation();
        var extra = Enumerable.Range(0, 1025).Select(static index => index / 1024f).ToArray();
        foreach (var curve in BlendAnimationCurves.Enumerate(source.Animations[0]))
        {
            var candidate = preparation.RefineGranny2(curve, extra, token);
            Assert.True(candidate.Samples.Times.Count >= 1025);
        }

        var charged = 0;
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1,
            count => charged += count, 0, token);
        var before = phase.WorkItems;

        Assert.False(phase.Enclose(.5f, .5f, token).HasAbsentNativeSample);

        Assert.InRange(phase.WorkItems - before, 1, 512);
        Assert.Equal(phase.WorkItems, charged);
        before = phase.WorkItems;

        Assert.True(phase.Enclose(MathF.BitIncrement(.5f), MathF.BitIncrement(.5f), token).HasAbsentNativeSample);

        Assert.InRange(phase.WorkItems - before, 1, 512);
        Assert.Equal(phase.WorkItems, charged);
    }

    /// <summary>Retains two independent native matrix tracks and a distinct absent-track original phase.</summary>
    private static ModelDocument Document()
    {
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, Times, Positions), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        return new ModelDocument("fixture", "singleton native membership", [new SceneDefinition("scene", Nodes)],
            [
                new SceneNode("first", new SceneGranny2Frame(SceneGrannySrt.Identity,
                    SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24)),
                new SceneNode("second", new SceneGranny2Frame(SceneGrannySrt.Identity,
                    SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))
            ], [],
            animations:
            [
                new SceneAnimation("active", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, native),
                    new SceneMatrixTrack(1, native)
                ], durationSeconds: 1),
                new SceneAnimation("absent", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
