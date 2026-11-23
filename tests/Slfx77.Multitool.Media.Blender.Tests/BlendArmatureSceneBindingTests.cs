// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Connects source phases to conditional stored armature factors and position bounds without claiming importer
///     verification.
/// </summary>
public sealed class BlendArmatureSceneBindingTests
{
    private static readonly int[] MeshLayoutNode = [2];
    private static readonly int[] JointNode = [1];
    private static readonly int[] SceneRoots = [0, 2];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] JointSlots = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] RawWeights = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Translation = [1, 0, 0, 1.5f, 0, 0];
    private static readonly int?[] PhaseIndices = [null, 0, 1];
    private static readonly Vector3[] Positions = [new(2, 1, -1), new(3, 1, -1), new(2, 2, -1)];
    private static readonly Matrix4x4[] InverseBinds = [Matrix4x4.CreateTranslation(-3, 0, 0)];

    private static readonly SceneAffineMatrixEnvelope[] ConditionalRests =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(3, 0, 0))];

    private static readonly SceneAffineMatrixEnvelope[] ConditionalHelpers =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    /// <summary>Measured channels narrow only true rest and remain tied to the exact receipts used by completed evidence.</summary>
    [Fact]
    public void MeasuredChannelsNarrowOnlyTrueRestAndCannotBeExchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var channels =
            BlendArmatureRestChannels.Create(layout, 0, 1, [BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity)], token);
        var measured =
            BlendArmatureStaticBounds.Create(source, 0, 1, ConditionalRests, ConditionalHelpers, root, channels, token);
        var ordinary =
            BlendArmatureStaticBounds.Create(source, 0, 1, ConditionalRests, ConditionalHelpers, root, token);
        var baseline = BlendArmatureSceneBinding.Prepare(layout, ordinary, token);
        var cache = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, cache, 1, token);
        var binding = Assert.Single(owner.PrepareArmatures([measured], token));
        var phases = new List<int?>();
        var result = owner.Analyze((phase, _, _, window) =>
        {
            var original = baseline.Enclose(window, token);
            var actual = binding.Enclose(window, token);
            Span<B> point = stackalloc B[3];
            BlendArmatureDestinationBounds.EnclosePosition(Positions[0], [new BlendNativeSkinGroup(0, 1)],
                actual, point, out var diagnostic, token);
            if (phase is null)
            {
                Assert.True(Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction)
                    .InputWitness);
                Assert.Same(channels.Matrices[0], actual.Channels[0]);
                Assert.All(actual.Channels[0].Components, lane => Assert.Equal(lane.Low, lane.High));
                Assert.InRange(PositionBound(Weights(source), binding, window, actual), 0, .0005);
            }
            else
            {
                var modifier = Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction);
                Assert.False(modifier.InputWitness);
                Assert.True(modifier.Completed);
                Assert.True(Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic).PointProof);
                Assert.NotSame(channels.Matrices[0], actual.Channels[0]);
                Assert.Equal(original.Channels[0].Components, actual.Channels[0].Components);
                Assert.Contains(actual.Channels[0].Components, lane => lane.High > lane.Low);
            }

            phases.Add(phase);
            return true;
        }, token);
        Assert.Equal(PhaseIndices, phases.Distinct());
        result.RequireRoot([measured]);
        Assert.Throws<ArgumentException>(() => result.RequireRoot([ordinary]));
        var replacement = BlendArmatureStaticBounds.Create(source, 0, 1, ConditionalRests, ConditionalHelpers, root,
            channels, token);
        Assert.Throws<ArgumentException>(() => result.RequireRoot([replacement]));
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureSceneBinding.Prepare(Context(source).Layout, measured, token));

        var badChannels = BlendArmatureRestChannels.Create(layout, 0, 1,
            [BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(100, 0, 0))], token);
        var invalid = BlendArmatureSceneBinding.Prepare(layout,
            BlendArmatureStaticBounds.Create(source, 0, 1, ConditionalRests, ConditionalHelpers, root, badChannels,
                token), token);
        var rest = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, cache, 1, null, 0, root, token)
            .Enclose(0, 0, token);
        Assert.Throws<InvalidDataException>(() => invalid.Enclose(rest, token));
        Assert.Throws<OperationCanceledException>(() => binding.Enclose(rest, new CancellationToken(true)));
    }

    /// <summary>One measured static root reaches every original phase and cannot be dropped or exchanged after completion.</summary>
    [Fact]
    public void MeasuredRootIsSharedAcrossBindingPhasesAndCompletedEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var conditional = StaticBounds(source, 2);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var measured = BlendArmatureStaticBounds.Create(source, 0, 2,
            conditional.RestMatrices, conditional.HelperParentInverses, root, token);
        var original = BlendArmatureSceneBinding.Prepare(layout, conditional, token);
        var cache = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, cache, 2, token);
        var binding = Assert.Single(owner.PrepareArmatures([measured], token));
        Assert.All(binding.MeshWorld.Components, lane => Assert.Equal(lane.Low, lane.High));
        Assert.Contains(original.MeshWorld.Components, lane => lane.High > lane.Low);
        var phases = new List<int?>();
        var result = owner.Analyze((phase, _, _, window) =>
        {
            Assert.Equal(root.Components, window.Output.ActualDestinationRoot.Components);
            _ = binding.Enclose(window, token);
            phases.Add(phase);
            return true;
        }, token);
        Assert.Equal(PhaseIndices, phases.Distinct());
        result.RequireRoot([measured]);
        Assert.Throws<ArgumentException>(() => result.RequireRoot([conditional]));
        Assert.Throws<ArgumentException>(() => result.RequireRoot(null));
        var changed = Matrix4x4.CreateScale(2);
        changed.M11 = MathF.BitIncrement(changed.M11);
        var foreign = BlendArmatureStaticBounds.Create(source, 0, 2, conditional.RestMatrices,
            conditional.HelperParentInverses, SceneAffineMatrixEnvelope.FromMatrix(changed), token);
        Assert.Throws<ArgumentException>(() => result.RequireRoot([foreign]));
        var unmeasuredWindow = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, cache, 2, token)
            .Enclose(0, 0, token);
        Assert.Throws<ArgumentException>(() => binding.Enclose(unmeasuredWindow, token));
    }

    /// <summary>
    ///     The helper follows joint parents while the skinned mesh follows only mt_root, for singleton and moving
    ///     windows.
    /// </summary>
    /// <param name="first">Inclusive original playback start.</param>
    /// <param name="last">Inclusive original playback end.</param>
    [Theory]
    [InlineData(.5f, .5f)]
    [InlineData(.25f, .3125f)]
    public void ConditionalChainEnclosesPositionsWithoutApplyingMeshNodePlacement(float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var bounds = StaticBounds(source, 2);
        var binding = BlendArmatureSceneBinding.Prepare(layout, bounds, token);
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, new BlendGrannySrtPreparation(), 2, token);
        var window = phase.Enclose(first, last, token);
        var palette = binding.Enclose(window, token);
        var weights = Weights(source);

        Assert.Same(layout, binding.Layout);
        Assert.Same(bounds, binding.StaticBounds);
        Assert.Same(source, window.SourcePose.Document);
        Assert.Equal(RawWeights, weights.Source.Granny2FourWeightBytes);
        Assert.Equal(JointSlots, weights.Source.JointIndices);
        Assert.True(binding.RetainedBytes >= bounds.RetainedBytes);
        Assert.Equal(16, binding.MeshWorld.Components.Count);
        Contains(binding.MeshWorld.Components, Matrix4x4.CreateScale(2));
        Assert.InRange(binding.MeshWorld.Components[12].Magnitude(), 0, .001);
        Assert.True(window.Hierarchy[2].DestinationRuntimeWorld.Components[12].Low > 190);

        foreach (var seconds in new[] { first, last })
        {
            var expected = Matrix4x4.CreateTranslation(seconds * .5f, 0, 0);
            Contains(window.SourcePose.SkinMatrices[0][0].Components, expected);
            Contains(Assert.Single(palette.Channels).Components, expected);
        }

        Contains(palette.TargetToArmature.Components, Matrix4x4.Identity);
        Contains(palette.ArmatureToTarget.Components, Matrix4x4.Identity);
        Assert.InRange(PositionBound(weights, binding, window, palette), 0, .1);

        // A control using the source mesh node's world would apply its unrelated 100-unit placement again.
        var differences = new B[3];
        var misplaced = BlendNativeSkinPositionBounds.Enclose(weights, 0, Positions[0], Positions[0],
            window.SourcePose.SkinMatrices[0], palette, window.Output.IdealSourceTransform,
            BlendMatrixEnvelope.FromAffine(window.Hierarchy[2].DestinationRuntimeWorld), differences, token);
        Assert.True(misplaced > 100);
        Assert.True(differences[0].Low > 100);
    }

    /// <summary>
    ///     Complete rest, moving and absent-track phases share accounting and subdivide only when the position bound
    ///     requires it.
    /// </summary>
    [Fact]
    public void CoordinatorCoversEveryPhaseUsingConditionalPositionAcceptance()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var bounds = StaticBounds(source);
        var reservation = BlendArmatureSceneBinding.EstimateRetainedBytes(bounds);
        var coordinator = BlendNativeHierarchyPreparation.Create(evaluator, layout, new BlendGrannySrtPreparation(), 1,
            token, reservation);
        var bindingWork = 0;
        var binding = BlendArmatureSceneBinding.Prepare(layout, bounds, token, count =>
        {
            bindingWork += count;
            coordinator.ChargeWork(count);
        });
        Assert.Equal(reservation, binding.RetainedBytes);
        var weights = Weights(source, coordinator.ChargeWork);
        var accepted = new List<(int? Phase, float First, float Last)>();
        var rejected = new List<(float First, float Last)>();
        SceneAffineMatrixEnvelope? rest = null;
        SceneAffineMatrixEnvelope? absent = null;
        var expectedWork = 0;

        var result = coordinator.Analyze((index, first, last, window) =>
        {
            Assert.Same(source, window.SourcePose.Document);
            Assert.Equal(index, window.SourcePose.AnimationIndex);
            var contraction = window.Hierarchy[JointNode[0]].DestinationPointComparisonWork;
            Assert.True(contraction > 0);
            expectedWork += 1 + 4 + Positions.Length * (3 + contraction);
            var palette = binding.Enclose(window, token);
            var bound = PositionBound(weights, binding, window, palette);
            if (bound > .1)
            {
                Assert.Equal(0, index);
                rejected.Add((first, last));
                return false;
            }

            accepted.Add((index, first, last));
            if (index is null)
            {
                rest = window.SourcePose.SkinMatrices[0][0];
            }

            if (index == 1)
            {
                absent = window.SourcePose.SkinMatrices[0][0];
            }

            return true;
        }, token);

        Assert.Same(source, result.Source);
        Assert.Equal(3, result.PhaseCount);
        Assert.Equal(accepted.Count, result.AcceptedWindowCount);
        Assert.Equal(PhaseIndices, accepted.Select(static value => value.Phase).Distinct());
        Assert.Contains((0f, 1f), rejected);
        Assert.Contains(((int?)null, 0f, 0f), accepted);
        Assert.Contains(((int?)1, 0f, 1f), accepted);
        Assert.NotNull(rest);
        Assert.NotNull(absent);
        Assert.Equal(rest.Components, absent.Components);
        Contains(rest.Components, Matrix4x4.Identity);
        var moving = accepted.Where(static value => value.Phase == 0).OrderBy(static value => value.First).ToArray();
        Assert.True(moving.Length > 1);
        Assert.Equal(0, moving[0].First);
        Assert.Equal(1, moving[^1].Last);
        for (var index = 1; index < moving.Length; index++)
        {
            Assert.Equal(moving[index - 1].Last, moving[index].First);
        }

        // Preparation charges two. Every window charges one helper product plus four channel-witness residual
        // preparations, and each vertex query charges the inverse witness's two items, the joint recurrence depth
        // and one shared-coefficient modifier contraction.
        Assert.Equal(2 + expectedWork, bindingWork);
        Assert.True(coordinator.WorkItems > bindingWork);
    }

    /// <summary>Exact source, persistent layout and double scale identities cannot be exchanged between prepared owners.</summary>
    [Fact]
    public void ForeignSourceLayoutScaleAndPreCanceledWorkAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var bounds = StaticBounds(source);
        var charged = 0;
        var binding = BlendArmatureSceneBinding.Prepare(layout, bounds, token, count => charged += count);
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, new BlendGrannySrtPreparation(), 1,
            token);
        var window = phase.Enclose(0, 0, token);
        var original = binding.Enclose(window, token);
        var before = charged;

        Assert.Throws<ArgumentException>(() =>
            BlendArmatureSceneBinding.Prepare(layout, StaticBounds(Document()), token));
        var equivalent = BlendNativeHierarchyLayout.Create(source, MeshLayoutNode, token);
        var otherLayout =
            BlendNativeHierarchyPhase.Prepare(evaluator, equivalent, null, new BlendGrannySrtPreparation(), 1, token);
        Assert.Throws<ArgumentException>(() => binding.Enclose(otherLayout.Enclose(0, 0, token), token));
        var otherScale = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, new BlendGrannySrtPreparation(),
            Math.BitIncrement(1d), token);
        Assert.Throws<ArgumentException>(() => binding.Enclose(otherScale.Enclose(0, 0, token), token));
        var (foreignEvaluator, foreignLayout) = Context(Document());
        var foreignPhase = BlendNativeHierarchyPhase.Prepare(foreignEvaluator, foreignLayout, null,
            new BlendGrannySrtPreparation(), 1, token);
        var foreignSource = foreignPhase.Enclose(0, 0, token).SourcePose;
        Assert.Throws<ArgumentException>(() => binding.Enclose(window with { SourcePose = foreignSource }, token));
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => BlendArmatureSceneBinding.Prepare(layout, bounds, canceled,
            count => charged += count));
        Assert.Throws<OperationCanceledException>(() => binding.Enclose(window, canceled));
        Assert.Equal(before, charged);
        Contains(Assert.Single(original.Channels).Components, Matrix4x4.Identity);
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendNativeHierarchyPreparation.Create(evaluator, layout,
            new BlendGrannySrtPreparation(), 1, token, -1));
        var memoryFailure = Assert.Throws<NotSupportedException>(() => BlendNativeHierarchyPreparation.Create(evaluator,
            layout,
            new BlendGrannySrtPreparation(), 1, token, 256L * 1024 * 1024 + 1));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(memoryFailure));
    }

    /// <summary>
    ///     Accounting failures propagate unchanged, post-charge cancellation retains spent work, and completed palettes
    ///     remain immutable.
    /// </summary>
    [Fact]
    public void FailedQueriesCannotPublishPartialPalettesOrRefundCharges()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var bounds = StaticBounds(source);
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, new BlendGrannySrtPreparation(), 1, token);
        var window = phase.Enclose(.5f, .5f, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var failure = SceneBoundResourceFailure.Create("The shared test allowance is exhausted.");
        var reject = false;
        var cancelAfterCharge = false;
        var charged = 0;
        var binding = BlendArmatureSceneBinding.Prepare(layout, bounds, token, count =>
        {
            if (reject)
            {
                throw failure;
            }

            charged += count;
            if (cancelAfterCharge)
            {
                cancellation.Cancel();
            }
        });
        var completed = binding.Enclose(window, token);
        var snapshot = Assert.Single(completed.Channels).Components.ToArray();
        var before = charged;
        BlendArmatureDestinationPalette? published = null;

        reject = true;
        Assert.Same(failure, Record.Exception(() => published = binding.Enclose(window, token)));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal(before, charged);
        Assert.Null(published);
        reject = false;
        cancelAfterCharge = true;
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            published = binding.Enclose(window, cancellation.Token)).CancellationToken);
        Assert.Equal(before + 1, charged);
        Assert.Null(published);
        Assert.Equal(snapshot, Assert.Single(completed.Channels).Components);

        BlendArmatureSceneBinding? preparation = null;
        Assert.Same(failure, Record.Exception(() => preparation = BlendArmatureSceneBinding.Prepare(layout, bounds,
            token,
            _ => throw failure)));
        Assert.Null(preparation);
        cancelAfterCharge = false;
        var recovered = binding.Enclose(window, token);
        Assert.Equal(before + 6, charged);
        Assert.Equal(snapshot, Assert.Single(recovered.Channels).Components);
    }

    /// <summary>
    ///     Animated windows attach unmeasured channel point witnesses and the shared-coefficient modifier contraction,
    ///     while measured channels and the input witness stay rest-only.
    /// </summary>
    [Fact]
    public void AnimatedWindowsCarryChannelPointProofWithoutMeasuredRestData()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var channels =
            BlendArmatureRestChannels.Create(layout, 0, 1, [BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity)], token);
        var measured =
            BlendArmatureStaticBounds.Create(source, 0, 1, ConditionalRests, ConditionalHelpers, root, channels, token);
        var charged = 0;
        var binding = BlendArmatureSceneBinding.Prepare(layout, measured, token, count => charged += count);
        var cache = new BlendGrannySrtPreparation();
        var window = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, cache, 1, null, 0, root, token)
            .Enclose(.5f, .5f, token);
        var before = charged;

        var palette = binding.Enclose(window, token);

        // One helper product plus four channel-witness preparations for the single joint; no measured rest work.
        Assert.Equal(before + 5, charged);
        Assert.NotSame(channels.Matrices[0], palette.Channels[0]);
        Span<B> point = stackalloc B[3];
        BlendArmatureDestinationBounds.EnclosePosition(Positions[0], [new BlendNativeSkinGroup(0, 1)], palette, point,
            out var diagnostic, token);
        var contraction = window.Hierarchy[JointNode[0]].DestinationPointComparisonWork;
        Assert.True(contraction > 0);
        Assert.Equal(before + 8 + contraction, charged);
        var context = Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic);
        Assert.True(context.PointProof);
        Assert.True(context.InverseWitness);
        Assert.True(context.Completed);
        Assert.True(context.JointContraction);
        Assert.True(BlendArmaturePointDiagnostic.Width(context.JointStageAfter) <=
                    BlendArmaturePointDiagnostic.Width(context.JointStageBefore));
        var modifier = Assert.IsType<BlendArmatureInputPointDiagnostic>(context.InputContraction);
        Assert.False(modifier.InputWitness);
        Assert.True(modifier.Completed);
        Assert.Equal(1, modifier.PositiveGroups);
        Assert.True(BlendArmaturePointDiagnostic.Width(context.After) <=
                    BlendArmaturePointDiagnostic.Width(context.Before));
        // The joint world at 0.5 s is x = 3.25 and the rest inverse removes 3, so the stored point moves by 0.25.
        // Both modifier-space transforms are identity here, so armature-local and mesh-local coordinates agree.
        var expected = Vector3.Transform(Positions[0], Matrix4x4.CreateTranslation(.25f, 0, 0));
        Assert.InRange(expected.X, point[0].Low, point[0].High);
        Assert.InRange(expected.Y, point[1].Low, point[1].High);
        Assert.InRange(expected.Z, point[2].Low, point[2].High);
        Assert.InRange(expected[context.Axis], context.After.Low, context.After.High);
        Assert.InRange(expected[context.Axis], context.JointStageAfter.Low, context.JointStageAfter.High);
        var rest = binding.Enclose(BlendNativeHierarchyPhase
            .Prepare(evaluator, layout, null, cache, 1, null, 0, root, token)
            .Enclose(0, 0, token), token);
        Assert.Same(channels.Matrices[0], rest.Channels[0]);
    }

    /// <summary>A measured division schedule reaches every inverse site and stays inside the admitted result.</summary>
    [Fact]
    public void DivisionScheduleReachesEveryInverseSiteInsideTheAdmittedResult()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (evaluator, layout) = Context(source);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var channels =
            BlendArmatureRestChannels.Create(layout, 0, 1, [BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity)], token);
        var measured =
            BlendArmatureStaticBounds.Create(source, 0, 1, ConditionalRests, ConditionalHelpers, root, channels, token);
        var admitted = BlendArmatureSceneBinding.Prepare(layout, measured, token);
        var division = BlendArmatureSceneBinding.Prepare(layout, measured, token,
            schedule: BlendInverseReciprocalSchedule.Division);
        Assert.Equal(BlendInverseReciprocalSchedule.Admitted, admitted.InverseSchedule);
        Assert.Equal(BlendInverseReciprocalSchedule.Division, division.InverseSchedule);
        var cache = new BlendGrannySrtPreparation();
        var window = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, cache, 1, null, 0, root, token)
            .Enclose(.5f, .5f, token);

        var wide = admitted.Enclose(window, token);
        var narrow = division.Enclose(window, token);

        Assert.All(narrow.TargetToArmature.Components, static lane => Assert.Equal(lane.Low, lane.High));
        Assert.All(narrow.ArmatureToTarget.Components, static lane => Assert.Equal(lane.Low, lane.High));
        Assert.Contains(wide.TargetToArmature.Components, static lane => lane.High > lane.Low);
        Within(narrow.Channels[0].Components, wide.Channels[0].Components);
        Span<B> widePoint = stackalloc B[3];
        Span<B> narrowPoint = stackalloc B[3];
        BlendArmatureDestinationBounds.EnclosePosition(Positions[0], [new BlendNativeSkinGroup(0, 1)], wide, widePoint,
            out var wideDiagnostic, token);
        BlendArmatureDestinationBounds.EnclosePosition(Positions[0], [new BlendNativeSkinGroup(0, 1)], narrow,
            narrowPoint,
            out var narrowDiagnostic, token);
        Within(narrowPoint.ToArray(), widePoint.ToArray());
        // The bone-rest inverse site: division leaves the inverse rest exact, the admitted hull does not.
        Assert.Equal(0, Assert.IsType<BlendArmaturePointDiagnostic>(narrowDiagnostic).InverseRestWidth);
        Assert.True(Assert.IsType<BlendArmaturePointDiagnostic>(wideDiagnostic).InverseRestWidth > 0);
        var expected = Vector3.Transform(Positions[0], Matrix4x4.CreateTranslation(.25f, 0, 0));
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(expected[axis], narrowPoint[axis].Low, narrowPoint[axis].High);
        }

        Assert.True(narrowPoint[0].High - narrowPoint[0].Low < widePoint[0].High - widePoint[0].Low);
        var rest = division.Enclose(BlendNativeHierarchyPhase
            .Prepare(evaluator, layout, null, cache, 1, null, 0, root, token)
            .Enclose(0, 0, token), token);
        Assert.Same(channels.Matrices[0], rest.Channels[0]);
    }

    /// <summary>Creates standard authored transforms with a nontrivial joint parent and an unrelated skinned-mesh placement.</summary>
    private static ModelDocument Document()
    {
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(JointSlots, RawWeights);
        var primitive = new ScenePrimitive("triangle", Positions.Select(static position =>
            new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero)), Triangle, skinInfluences: influences);
        return new ModelDocument("fixture", "conditional armature", [new SceneDefinition("same", SceneRoots)],
            [
                new SceneNode("same", Trs(2), JointNode), new SceneNode("same", Trs(1)),
                new SceneNode("same", Trs(100), meshIndex: 0, skinIndex: 0)
            ], [new SceneMesh("same", [primitive])],
            skins: [new SceneSkin("same", JointNode, InverseBinds)],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, Times, Translation)],
                    durationSeconds: 1),
                new SceneAnimation("same", [], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Retains ordinary authored identity rotation and scale with an observable local X translation.</summary>
    private static SceneTrs Trs(float x)
    {
        return new SceneTrs(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.One);
    }

    /// <summary>
    ///     Creates exact source-space evaluation and the persistent layout whose static mesh node supplies the direct
    ///     route.
    /// </summary>
    private static (ScenePoseEvaluator Evaluator, BlendNativeHierarchyLayout Layout) Context(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        return (ScenePoseEvaluator.CreateSourceSpace(source, token),
            BlendNativeHierarchyLayout.Create(source, MeshLayoutNode, token));
    }

    /// <summary>Supplies a conditional actual-rest/helper premise; no edit-bone or importer measurement is inferred.</summary>
    private static BlendArmatureStaticBounds StaticBounds(ModelDocument source, double scale = 1)
    {
        return BlendArmatureStaticBounds.Create(source, 0, scale, ConditionalRests, ConditionalHelpers,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Retains all original four-byte rows and the identical emitted buffers, including repeated zero slots.</summary>
    private static BlendNativeSkinWeights Weights(ModelDocument source, Action<int>? chargeWork = null)
    {
        var influences = source.Meshes[0].Primitives[0].SkinInfluences!;
        return BlendNativeSkinWeights.Prepare(influences, influences, Positions.Length, 1,
            TestContext.Current.CancellationToken, chargeWork);
    }

    /// <summary>
    ///     Compares every original point through the same source palette, actual channel graph and full sixteen-lane mesh
    ///     world.
    /// </summary>
    private static double PositionBound(BlendNativeSkinWeights weights, BlendArmatureSceneBinding binding,
        BlendNativeHierarchyWindow window, BlendArmatureDestinationPalette palette)
    {
        Span<B> difference = stackalloc B[3];
        var maximum = 0d;
        for (var vertex = 0; vertex < Positions.Length; vertex++)
        {
            var bound = BlendNativeSkinPositionBounds.Enclose(weights, vertex, Positions[vertex], Positions[vertex],
                window.SourcePose.SkinMatrices[0], palette, window.Output.IdealSourceTransform, binding.MeshWorld,
                difference, TestContext.Current.CancellationToken);
            foreach (var lane in difference)
            {
                Assert.InRange(0d, lane.Low, lane.High);
            }

            maximum = Math.Max(maximum, bound);
        }

        return maximum;
    }

    /// <summary>Requires every narrower lane to lie inside its wider counterpart.</summary>
    private static void Within(IReadOnlyList<B> narrow, IReadOnlyList<B> wide)
    {
        Assert.Equal(wide.Count, narrow.Count);
        for (var lane = 0; lane < wide.Count; lane++)
        {
            Assert.InRange(narrow[lane].Low, wide[lane].Low, wide[lane].High);
            Assert.InRange(narrow[lane].High, wide[lane].Low, wide[lane].High);
        }
    }

    /// <summary>Checks independently known source or possible native matrices against all sixteen inclusive runtime lanes.</summary>
    private static void Contains(IReadOnlyList<B> bounds, Matrix4x4 matrix)
    {
        Assert.Equal(16, bounds.Count);
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            Assert.InRange(matrix[row, column], bounds[row * 4 + column].Low, bounds[row * 4 + column].High);
        }
    }
}
