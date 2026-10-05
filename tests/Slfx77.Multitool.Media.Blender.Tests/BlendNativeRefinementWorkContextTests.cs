// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks terminal refinement diagnostics without changing source execution, failure identity or persistent work.</summary>
public sealed class BlendNativeRefinementWorkContextTests
{
    private static readonly string[] WorkStages =
        ["PhasePreparation", "IntervalEnclosure", "PointEnclosure", "GeometryCallback", "NativeRefinement", "AggregationOther"];

    /// <summary>Geometry failures retain their exact object, message, resource marker and original throw frames.</summary>
    /// <param name="failureKind">Selects an ordinary, arithmetic, unsupported-policy or marked-resource callback failure.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CallbackFailureRetainsExactExceptionAndPartialStageWork(int failureKind)
    {
        var token = TestContext.Current.CancellationToken;
        var owner = Prepare();
        Exception expected = failureKind switch
        {
            0 => new InvalidDataException("Fixture evidence failed."),
            1 => new ArithmeticException("Fixture arithmetic failed."),
            2 => new NotSupportedException("Fixture policy failed."),
            _ => SceneBoundResourceFailure.Create("Fixture resource failed.")
        };
        expected.Data["fixture"] = "preserved";
        var initialWork = owner.WorkItems;
        var accepted = 0;
        var errors = new double[owner.Source.Nodes.Count];
        long? published = null;
        var actual = Record.Exception(() => published = BlendNativeHierarchyRefinement.VisitPhase(owner, 0,
            (_, first, last, _) =>
            {
                owner.ChargeWork(7);
                if (BitConverter.SingleToInt32Bits(first) != BitConverter.SingleToInt32Bits(last)) return false;
                throw expected;
            }, static _ => { }, errors, ref accepted, token));

        Assert.NotNull(actual);
        Assert.Same(expected, actual);
        Assert.Equal("preserved", actual.Data["fixture"]);
        Assert.Equal(failureKind == 3, SceneBoundResourceFailure.IsResourceFailure(actual));
        var stack = Assert.IsType<string>(actual.StackTrace);
        Assert.Contains(nameof(CallbackFailureRetainsExactExceptionAndPartialStageWork), stack, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(BlendNativeRefinementWorkContext.RecordFailure), stack, StringComparison.Ordinal);
        Assert.Null(published);
        Assert.Equal(0, accepted);
        Assert.All(errors, static error => Assert.Equal(0, error));
        Assert.Equal("GeometryCallback", Value<string>(actual, "Stage"));
        Assert.Equal(14, Value<int>(actual, "Work.GeometryCallback"));
        Assert.True(Value<int>(actual, "Work.IntervalEnclosure") > 0);
        Assert.True(Value<int>(actual, "Work.PointEnclosure") > 0);
        Assert.Equal(1, Value<int>(actual, "AttemptCount"));
        Assert.Equal(0, Value<int>(actual, "PhaseIndex"));
        Assert.Equal(0L, Value<long>(actual, "NativeRevision"));
        Assert.True(Value<bool>(actual, "HasInterval"));
        Assert.True(Value<bool>(actual, "HasPoint"));
        Assert.Equal(BitConverter.SingleToInt32Bits(0), Value<int>(actual, "IntervalFirstBits"));
        Assert.Equal(BitConverter.SingleToInt32Bits(1), Value<int>(actual, "IntervalLastBits"));
        Assert.Equal(BitConverter.SingleToInt32Bits(.5f), Value<int>(actual, "PointBits"));
        Assert.Equal(0, Value<int>(actual, "PendingCount"));
        Assert.Equal(0, Value<int>(actual, "RequestedCount"));
        AssertLedger(actual, owner, initialWork);
    }

    /// <summary>A refused charge contributes no fictional work while earlier admitted callback work remains attributed.</summary>
    [Fact]
    public void ResourceFailureRetainsTheOriginalObjectAndAdmittedPartialCallback()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = Prepare();
        var initialWork = owner.WorkItems;
        var accepted = 0;
        var errors = new double[owner.Source.Nodes.Count];
        NotSupportedException? thrown = null;
        var admittedCallback = 0;
        var actual = Assert.Throws<NotSupportedException>(() => BlendNativeHierarchyRefinement.VisitPhase(owner, 0,
            (_, _, _, _) =>
            {
                admittedCallback = SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems - 5;
                owner.ChargeWork(admittedCallback);
                try { owner.ChargeWork(10); }
                catch (NotSupportedException failure) { thrown = failure; throw; }
                return true;
            }, static _ => { }, errors, ref accepted, token));

        Assert.Same(thrown, actual);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(actual));
        Assert.Equal("GeometryCallback", Value<string>(actual, "Stage"));
        Assert.Equal(admittedCallback, Value<int>(actual, "Work.GeometryCallback"));
        Assert.Equal(5, Value<int>(actual, "WorkItemsRemaining"));
        Assert.False(Value<bool>(actual, "HasPoint"));
        Assert.Equal(0, accepted);
        AssertLedger(actual, owner, initialWork);
    }

    /// <summary>The failure snapshot includes the last admitted source-query work when a singleton exhausts the owner.</summary>
    [Fact]
    public void PartialSingletonEnclosureIsAttributedBeforeResourcePropagation()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = Prepare();
        var initialWork = owner.WorkItems;
        var accepted = 0;
        var errors = new double[owner.Source.Nodes.Count];
        var failure = Assert.Throws<NotSupportedException>(() => BlendNativeHierarchyRefinement.VisitPhase(owner, 0,
            (_, _, _, _) =>
            {
                owner.ChargeWork(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems - 1);
                return false;
            }, static _ => { }, errors, ref accepted, token));

        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal("PointEnclosure", Value<string>(failure, "Stage"));
        Assert.Equal(1, Value<int>(failure, "Work.PointEnclosure"));
        Assert.Equal(0, Value<int>(failure, "WorkItemsRemaining"));
        Assert.Equal(BitConverter.SingleToInt32Bits(.5f), Value<int>(failure, "PointBits"));
        Assert.Equal(0, accepted);
        AssertLedger(failure, owner, initialWork);
    }

    /// <summary>Cancellation from either hook retains the exact exception/token and includes work admitted before cancellation.</summary>
    /// <param name="atBegin">Cancels in phase preparation instead of the geometry callback.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellationKeepsIdentityAndPartialStageAccounting(bool atBegin)
    {
        var owner = Prepare();
        var initialWork = owner.WorkItems;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var expected = new OperationCanceledException("Fixture cancellation.", cancellation.Token);
        var accepted = 0;
        var errors = new double[owner.Source.Nodes.Count];
        var actual = Assert.Throws<OperationCanceledException>(() => BlendNativeHierarchyRefinement.VisitPhase(owner, 0,
            (_, _, _, _) =>
            {
                owner.ChargeWork(13);
                cancellation.Cancel();
                throw expected;
            }, _ =>
            {
                if (!atBegin) return;
                owner.ChargeWork(13);
                cancellation.Cancel();
                throw expected;
            }, errors, ref accepted, cancellation.Token));

        Assert.Same(expected, actual);
        Assert.Equal(cancellation.Token, actual.CancellationToken);
        var stage = atBegin ? "PhasePreparation" : "GeometryCallback";
        Assert.Equal(stage, Value<string>(actual, "Stage"));
        Assert.Equal(13, Value<int>(actual, "Work." + stage));
        Assert.Equal(!atBegin, Value<bool>(actual, "HasInterval"));
        Assert.Equal(0, accepted);
        AssertLedger(actual, owner, initialWork);
    }

    /// <summary>Retry-local coordinates reset while every earlier attempt's charged stages and native revision remain visible.</summary>
    [Fact]
    public void RetryFailureAccumulatesPriorPreparationTraversalAndNativeResampling()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = Prepare();
        var initialWork = owner.WorkItems;
        var expected = new InvalidDataException("Fixture retry hook failed.");
        var attempts = 0;
        var accepted = 0;
        var errors = new double[owner.Source.Nodes.Count];
        var actual = Assert.Throws<InvalidDataException>(() => BlendNativeHierarchyRefinement.VisitPhase(owner, 0,
            (_, _, _, _) => { owner.ChargeWork(3); return false; }, _ =>
            {
                owner.ChargeWork(5);
                if (++attempts == 2) throw expected;
            }, errors, ref accepted, token));

        Assert.Same(expected, actual);
        Assert.Equal(2, Value<int>(actual, "AttemptCount"));
        Assert.Equal(1L, Value<long>(actual, "NativeRevision"));
        Assert.Equal("PhasePreparation", Value<string>(actual, "Stage"));
        Assert.True(Value<int>(actual, "Work.PhasePreparation") > 10);
        Assert.True(Value<int>(actual, "Work.NativeRefinement") > 0);
        Assert.True(Value<int>(actual, "Work.IntervalEnclosure") > 0);
        Assert.True(Value<int>(actual, "Work.PointEnclosure") > 0);
        Assert.Equal(6, Value<int>(actual, "Work.GeometryCallback"));
        Assert.False(Value<bool>(actual, "HasInterval"));
        Assert.False(Value<bool>(actual, "HasPoint"));
        Assert.Equal(0, Value<int>(actual, "RequestedCount"));
        Assert.Equal(0, Value<int>(actual, "PendingCount"));
        Assert.Equal(0, accepted);
        AssertLedger(actual, owner, initialWork);
    }

    /// <summary>Failure data is observational: a reused exception retains its first complete scalar snapshot.</summary>
    [Fact]
    public void ExistingSnapshotAndUnrelatedExceptionDataArePreserved()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = Prepare();
        var expected = new InvalidDataException("Fixture exception already has a snapshot.");
        expected.Data[BlendNativeRefinementWorkContext.Prefix + "SnapshotVersion"] = 1;
        expected.Data[BlendNativeRefinementWorkContext.Prefix + "AttemptCount"] = 37;
        expected.Data["fixture"] = "preserved";
        var accepted = 0;
        var actual = Assert.Throws<InvalidDataException>(() => BlendNativeHierarchyRefinement.VisitPhase(owner, null,
            static (_, _, _, _) => true, _ => throw expected, new double[owner.Source.Nodes.Count], ref accepted, token));
        Assert.Same(expected, actual);
        Assert.Equal(37, Value<int>(actual, "AttemptCount"));
        Assert.Equal("preserved", actual.Data["fixture"]);
        Assert.Equal(3, actual.Data.Count);
    }

    /// <summary>Builds one immutable constant native track with an unsampled interior and a complete original clip.</summary>
    /// <returns>The existing persistent coordinator without changing any limits or fidelity policy.</returns>
    private static BlendNativeHierarchyPreparation Prepare()
    {
        var token = TestContext.Current.CancellationToken;
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, native);
        var clip = new SceneAnimation("diagnostic fixture", [], matrixTracks: [track], durationSeconds: 1);
        var source = new ModelDocument("fixture", "native work diagnostics", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))], [], animations: [clip]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, [0], token);
        return BlendNativeHierarchyPreparation.Create(evaluator, layout, new BlendGrannySrtPreparation(), 1, token);
    }

    /// <summary>Reads one stable scalar failure field without interpreting exception messages.</summary>
    /// <typeparam name="T">The exact scalar storage type.</typeparam><param name="failure">The observed original failure.</param>
    /// <param name="key">The suffix within the stable diagnostic prefix.</param><returns>The field's typed value.</returns>
    private static T Value<T>(Exception failure, string key) =>
        Assert.IsType<T>(failure.Data[BlendNativeRefinementWorkContext.Prefix + key]);

    /// <summary>Verifies disjoint stage totals cover exactly the admitted phase-local delta, including a failing stage.</summary>
    /// <param name="failure">The unchanged propagated failure.</param><param name="owner">Its persistent work owner.</param>
    /// <param name="initialWork">The exact owner's work before this VisitPhase call.</param>
    private static void AssertLedger(Exception failure, BlendNativeHierarchyPreparation owner, int initialWork)
    {
        Assert.Equal(1, Value<int>(failure, "SnapshotVersion"));
        Assert.Equal(initialWork, Value<int>(failure, "WorkItemsAtPhaseStart"));
        Assert.Equal(owner.WorkItems, Value<int>(failure, "WorkItemsAtFailure"));
        Assert.Equal(owner.WorkItems - initialWork, Value<int>(failure, "WorkItemsInPhase"));
        var sum = 0;
        foreach (var stage in WorkStages)
        {
            var charged = Value<int>(failure, "Work." + stage);
            Assert.True(charged >= 0);
            sum += charged;
        }
        Assert.Equal(owner.WorkItems - initialWork, sum);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems, Value<int>(failure, "WorkItemsRemaining"));
    }
}
