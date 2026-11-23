// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises complete same-clock error covers through real prepared native/Blender owners.</summary>
/// <remarks>Static identity factors are synthetic conditions, not original-data or Blender runtime qualification.</remarks>
public sealed class BlendNativeSkinClockCellsTests
{
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly BlendNativeSkinGroup[] Groups = [new(0, 1)];

    [Fact]
    public void WholeErrorCoverNarrowsAllAxesWithoutNewKeysOrChangingSourceClock()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create();
        var differences = new B[3];
        var coarse = Compare(fixture, differences, out var diagnostic);
        var before = differences.ToArray();
        var work = fixture.Phase.WorkItems;
        var result = fixture.Palette.RefineClockCells(fixture.Window.SourcePose, 0, Slots, Bytes, Groups,
            Vector3.Zero, Vector3.Zero, 0, 0, coarse, differences, ref diagnostic, token);
        Assert.True(result < coarse * .3, $"Closed-cell bound {result} did not improve whole-window bound {coarse}.");
        Assert.True(fixture.Phase.WorkItems > work);
        Assert.Equal(0, fixture.Preparation.NativeRevision);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(differences[axis].Magnitude() < before[axis].Magnitude() * .3);
            Assert.InRange(0d, differences[axis].Low, differences[axis].High);
            Assert.InRange(differences[axis].Magnitude(), 0, result);
        }

        Assert.InRange(result, 0, BlendNativeSkinPositionBounds.DisplacementNorm(differences));
        var pose = fixture.Evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 32; sample++)
        {
            var time = .5f + .25f * sample / 32;
            fixture.Evaluator.EvaluateClip(pose, 0, time, token);
            var actual =
                SceneGranny2SkinMath.TransformPosition(Vector3.Zero, Slots, Bytes, pose.GetSkinMatrices(0).Span, token);
            // The authored LINEAR translation and offset clock give this independently known destination.
            var nominal = new Vector3(1, 2, 3) * (time + .125f);
            double[] delta = [(double)nominal.X - actual.X, (double)nominal.Y - actual.Y, (double)nominal.Z - actual.Z];
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(delta[axis], differences[axis].Low, differences[axis].High);
            }

            Assert.InRange(Math.Sqrt(delta.Sum(static component => component * component)), 0, result);
        }
    }

    /// <summary>A complete real clock-cell cover keeps axis extrema at distinct times instead of inventing a diagonal.</summary>
    [Fact]
    public void CompleteCellNormsDoNotCombineAxisExtremaFromDifferentTimes()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create(turnAxes: true);
        var differences = new B[3];
        var coarse = Compare(fixture, differences, out var diagnostic);
        const double allowance = .04;
        Assert.True(coarse > allowance);
        var before = fixture.Phase.WorkItems;
        var result = fixture.Palette.RefineClockCells(fixture.Window.SourcePose, 0, Slots, Bytes, Groups,
            Vector3.Zero, Vector3.Zero, 0, allowance, coarse, differences, ref diagnostic, token);
        // X moves on the first half and Y on the second. Eight cells each cover 1/32 unit of one axis;
        // hulling both axis ranges invents a simultaneous diagonal that no individual cell needs to cover.
        Assert.InRange(result, .03, allowance);
        Assert.True(BlendNativeSkinPositionBounds.DisplacementNorm(differences) > allowance);
        foreach (var axis in differences)
        {
            Assert.InRange(axis.Magnitude(), 0, result);
        }

        Assert.True(fixture.Phase.WorkItems > before);
        Assert.Equal(0, fixture.Preparation.NativeRevision);
        var pose = fixture.Evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 32; sample++)
        {
            var time = .5f + .25f * sample / 32;
            fixture.Evaluator.EvaluateClip(pose, 0, time, token);
            var actual =
                SceneGranny2SkinMath.TransformPosition(Vector3.Zero, Slots, Bytes, pose.GetSkinMatrices(0).Span, token);
            var sourceTime = time + .125f;
            var expected = new Vector3(MathF.Min(sourceTime, .75f), MathF.Max(sourceTime - .75f, 0), 0);
            var dx = (double)expected.X - actual.X;
            var dy = (double)expected.Y - actual.Y;
            var dz = (double)expected.Z - actual.Z;
            Assert.InRange(dx, differences[0].Low, differences[0].High);
            Assert.InRange(dy, differences[1].Low, differences[1].High);
            Assert.InRange(dz, differences[2].Low, differences[2].High);
            Assert.InRange(Math.Sqrt(dx * dx + dy * dy + dz * dz), 0, result);
        }
    }

    [Fact]
    public void AdmissionUsesCompleteCellsWhenSmoothMotionCannotModelTheClock()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create();
        Assert.Null(fixture.Window.TryPrepareMotion(token));
        var differences = new B[3];
        var coarse = Compare(fixture, differences, out _);
        var result = BlendNativeSkinPositionBounds.EncloseForAdmission(fixture.Weights, 0, Vector3.Zero, Vector3.Zero,
            fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette, fixture.Window.Output.IdealSourceTransform,
            fixture.Binding.MeshWorld, differences, coarse * .3, out var diagnostic, token, fixture.Window.SourcePose,
            0,
            count => fixture.Phase.ChargeSelectedWork(count, token));
        Assert.InRange(result, 0, coarse * .3);
        Assert.Equal(0, diagnostic.Vertex);
        Assert.False(diagnostic.ReferenceRelative);
        Assert.Equal(0, fixture.Preparation.NativeRevision);
    }

    [Theory]
    [InlineData(853177359, 854966928, 2)]
    [InlineData(853177359, 854966928, 4)]
    [InlineData(853177359, 854966928, 8)]
    [InlineData(1056964608, 1056964609, 2)]
    [InlineData(1056964608, 1056964611, 8)]
    public void ClosedCellBoundariesCoverRealIntervalsAndEveryStoredInstant(int first, int last, int count)
    {
        Assert.Equal(first, BitConverter.SingleToInt32Bits(BlendNativeSkinClockCells.Boundary(first, last, 0, count)));
        Assert.Equal(last,
            BitConverter.SingleToInt32Bits(BlendNativeSkinClockCells.Boundary(first, last, count, count)));
        var previous = BitConverter.Int32BitsToSingle(first);
        for (var cell = 0; cell < count; cell++)
        {
            var start = BlendNativeSkinClockCells.Boundary(first, last, cell, count);
            var stop = BlendNativeSkinClockCells.Boundary(first, last, cell + 1, count);
            Assert.Equal(previous, start); // Equality, not nextfloat: no continuous-time gap.
            Assert.True(start <= stop);
            previous = stop;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailureAfterACompleteCoverCannotPublishOrRefundAttemptWork(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        var completed = Create();
        var completedDifferences = new B[3];
        var completedBound = Compare(completed, completedDifferences, out var completedDiagnostic);
        var completedBefore = completed.Phase.WorkItems;
        _ = completed.Palette.RefineClockCells(completed.Window.SourcePose, 0, Slots, Bytes, Groups,
            Vector3.Zero, Vector3.Zero, 0, completedBound, completedBound, completedDifferences,
            ref completedDiagnostic, token); // A passing allowance stops after the first complete two-cell cover.
        var coverWork = completed.Phase.WorkItems - completedBefore;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        long countdown = int.MaxValue;
        var fixture = Create(count =>
        {
            countdown -= count;
            if (cancel && countdown < 0)
            {
                stop.Cancel();
            }
        });
        var differences = new B[3];
        var coarse = Compare(fixture, differences, out var diagnostic);
        var expected = differences.ToArray();
        var expectedDiagnostic = diagnostic;
        countdown = coverWork + 5;
        if (!cancel)
        {
            // Keep enough actual persistent allowance for one completed cover, then fail during the next one.
            fixture.Phase.ChargeSelectedWork(
                checked((int)(SceneSourcePoseBounds.MaximumWorkItems - fixture.Phase.WorkItems - countdown)), token);
        }

        var before = fixture.Phase.WorkItems;
        var failure = Record.Exception(() => fixture.Palette.RefineClockCells(fixture.Window.SourcePose,
            0, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, 0, 0, coarse, differences, ref diagnostic,
            stop.Token));
        if (cancel)
        {
            Assert.IsAssignableFrom<OperationCanceledException>(failure);
        }
        else
        {
            Assert.True(SceneBoundResourceFailure.IsResourceFailure(Assert.IsType<NotSupportedException>(failure)));
        }

        Assert.True(fixture.Phase.WorkItems >= before + coverWork);
        Assert.Equal(expected, differences);
        Assert.Equal(expectedDiagnostic, diagnostic);
        var retained = fixture.Phase.WorkItems;
        Assert.NotNull(Record.Exception(() => fixture.Palette.RefineClockCells(fixture.Window.SourcePose,
            0, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, 0, 0, coarse, differences, ref diagnostic,
            stop.Token)));
        Assert.True(fixture.Phase.WorkItems >= retained);
        Assert.Equal(expected, differences);
    }

    [Fact]
    public void AChangedNativeRevisionCannotConsumeOrPublishSelectedEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create();
        var differences = new B[3];
        var coarse = Compare(fixture, differences, out var diagnostic);
        var expected = differences.ToArray();
        _ = fixture.Palette.RefineClockCells(fixture.Window.SourcePose, 0, Slots, Bytes, Groups,
            Vector3.Zero, Vector3.Zero, 0, 0, coarse, new B[3], ref diagnostic, token);
        var curve = BlendAnimationCurves.Enumerate(fixture.Evaluator.Document.Animations[0]).First();
        fixture.Preparation.RefineGranny2(curve, [.6f], token);
        var before = fixture.Phase.WorkItems;
        Assert.Throws<InvalidOperationException>(() => fixture.Palette.RefineClockCells(fixture.Window.SourcePose,
            0, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, 0, 0, coarse, differences, ref diagnostic, token));
        Assert.Equal(before, fixture.Phase.WorkItems);
        Assert.Equal(expected, differences);
    }

    [Fact]
    public void WorkObserverFailureCannotBeMistakenForOptionalNumericalRefusal()
    {
        var token = TestContext.Current.CancellationToken;
        var countdown = int.MaxValue;
        var failure = new ArithmeticException("Persistent work owner failed.");
        var fixture = Create(count =>
        {
            countdown -= count;
            if (countdown < 0)
            {
                throw failure;
            }
        });
        var differences = new B[3];
        var coarse = Compare(fixture, differences, out var diagnostic);
        var expected = differences.ToArray();
        countdown = 30; // Selection completes; the observer refuses subsequent cell arithmetic work.
        var before = fixture.Phase.WorkItems;
        Assert.Same(failure, Record.Exception(() => fixture.Palette.RefineClockCells(fixture.Window.SourcePose,
            0, Slots, Bytes, Groups, Vector3.Zero, Vector3.Zero, 0, 0, coarse, differences, ref diagnostic, token)));
        Assert.Equal(expected, differences);
        Assert.True(fixture.Phase.WorkItems > before);
    }

    private static double Compare(Fixture fixture, B[] differences, out BlendNativePositionDiagnostic diagnostic)
    {
        return BlendNativeSkinPositionBounds.Enclose(fixture.Weights, 0, Vector3.Zero, Vector3.Zero,
            fixture.Window.SourcePose.SkinMatrices[0], fixture.Palette, fixture.Window.Output.IdealSourceTransform,
            fixture.Binding.MeshWorld, differences, out diagnostic, TestContext.Current.CancellationToken,
            fixture.Window.SourcePose, 0);
    }

    internal static Fixture Create(Action<int>? charge = null, int jointCount = 1,
        int ancestorCount = 0, bool separateAncestry = false, bool turnAxes = false)
    {
        var token = TestContext.Current.CancellationToken;
        var translation = turnAxes
            ? new SceneGrannyCurve(1, 3, [0, .75f, 2], [0, 0, 0, .75f, 0, 0, .75f, 1.25f, 0])
            : new SceneGrannyCurve(1, 3, [0, 2], [0, 0, 0, 2, 4, 6]);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            translation, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, Bytes);
        var chainCount = separateAncestry ? jointCount : 1;
        var sharedRootCount = jointCount > 1 ? 1 : 0;
        var jointNodes = Enumerable.Range(sharedRootCount + ancestorCount * chainCount, jointCount).ToArray();
        var roots = ancestorCount == 0
            ? jointNodes
            : Enumerable.Range(0, chainCount).Select(chain => sharedRootCount + chain * ancestorCount).ToArray();
        var nodes = new List<SceneNode>();
        if (sharedRootCount != 0)
        {
            // Every palette has one skeleton; independent branches retain their distinct motion below it.
            nodes.Add(new SceneNode("skeleton", Matrix4x4.Identity, roots));
        }

        for (var chain = 0; chain < chainCount; chain++)
        {
            for (var depth = 0; depth < ancestorCount; depth++)
            {
                var node = sharedRootCount + chain * ancestorCount + depth;
                int[] children;
                if (depth + 1 == ancestorCount)
                {
                    children = separateAncestry ? [jointNodes[chain]] : jointNodes;
                }
                else
                {
                    children = [node + 1];
                }

                nodes.Add(new SceneNode("ancestor", frame, children));
            }
        }

        var tracks = new List<SceneMatrixTrack>();
        for (var joint = 0; joint < jointCount; joint++)
        {
            nodes.Add(new SceneNode("joint", frame));
            var motion = joint == 0
                ? curve
                : new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                    new SceneGrannyCurve(1, 3, [0, 2], [10, 0, 0, 12, 4, 6]), null, null,
                    SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
            tracks.Add(new SceneMatrixTrack(jointNodes[joint], motion));
        }

        var source = new ModelDocument("fixture", "closed clock cells",
            [new SceneDefinition("scene", sharedRootCount == 0 ? roots : [0])], nodes, [],
            skins: [new SceneSkin("skin", jointNodes, Enumerable.Repeat(Matrix4x4.Identity, jointCount))],
            animations:
            [
                new SceneAnimation("offset", [], matrixTracks: tracks,
                    durationSeconds: 1, clock: new SceneAnimationClock(1, .125f, 0, 2, SceneAnimationCycle.Clamp))
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, Enumerable.Range(0, nodes.Count).ToArray(), token);
        var preparation = new BlendGrannySrtPreparation();
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, charge, 0, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var binding = BlendArmatureSceneBinding.Prepare(layout,
            BlendArmatureStaticBounds.Create(source, 0, 1, Enumerable.Repeat(identity, jointCount).ToArray(),
                Enumerable.Repeat(identity, jointCount).ToArray(), token), token,
            count => phase.ChargeSelectedWork(count, token));
        var window = phase.Enclose(.5f, .75f, token);
        var weights = BlendNativeSkinWeights.Prepare(influences, influences, 1, jointCount, token);
        return new Fixture(evaluator, preparation, phase, binding, window, binding.Enclose(window, token), weights);
    }

    internal sealed record Fixture(
        ScenePoseEvaluator Evaluator,
        BlendGrannySrtPreparation Preparation,
        BlendNativeHierarchyPhase Phase,
        BlendArmatureSceneBinding Binding,
        BlendNativeHierarchyWindow Window,
        BlendArmatureDestinationPalette Palette,
        BlendNativeSkinWeights Weights);
}
