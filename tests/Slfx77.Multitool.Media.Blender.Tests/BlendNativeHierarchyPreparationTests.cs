// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete original phase coverage, caller-controlled refinement and persistent coordinator budgets.</summary>
public sealed class BlendNativeHierarchyPreparationTests
{
    private const int MaximumWork = 1_048_576;
    private static readonly int[] RootNode = [0];
    private static readonly int?[] PhaseIndices = [null, 0, 1, 2];
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] LinearTranslations = [-1, 0, 2, 1, 2, 4];
    private static readonly float[] ConstantTranslation = [7, 8, 9];
    private static readonly Matrix4x4[] GenericMatrices = [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3)];

    /// <summary>True rest, duplicate-named clips, absent-track resets and zero-duration clips retain exact source identities.</summary>
    [Fact]
    public void AnalyzeVisitsEveryOriginalPhaseAndPublishesImmutableOrderedBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, evaluator, layout) = Prepare(source, 2);
        var visited = new List<(int? Index, BlendNativeHierarchyWindow Window)>();
        var maxima = new double[source.Nodes.Count];
        var result = owner.Analyze((index, first, last, window) =>
        {
            Assert.Same(layout, window.Layout);
            Assert.Same(source, window.SourcePose.Document);
            Assert.Equal(index, window.SourcePose.AnimationIndex);
            Assert.Equal(first, window.SourcePose.StartSeconds);
            Assert.Equal(last, window.SourcePose.StopSeconds);
            CheckSourceSamples(evaluator, window);
            visited.Add((index, window));
            Include(maxima, window);
            var before = owner.WorkItems;
            owner.ChargeWork(5);
            Assert.Equal(before + 5, owner.WorkItems);
            return true;
        }, token);

        Assert.Same(source, owner.Source);
        Assert.Same(layout, owner.Layout);
        Assert.Equal(2d, owner.OptionScale);
        Assert.Same(source, result.Source);
        Assert.Same(layout, result.Layout);
        Assert.Equal(2d, result.OptionScale);
        Assert.Equal(4, result.PhaseCount);
        Assert.Equal(4, result.AcceptedWindowCount);
        Assert.Equal(PhaseIndices, visited.Select(static entry => entry.Index));
        Assert.All(source.Animations, static clip => Assert.Equal("same", clip.Name));
        Assert.Equal(visited[0].Window.SourcePose.WorldMatrices[1].Components,
            visited[2].Window.SourcePose.WorldMatrices[1].Components);
        Contains(visited[0].Window.SourcePose.WorldMatrices[1], Matrix4x4.CreateTranslation(13, 25, 37));
        Contains(visited[3].Window.SourcePose.WorldMatrices[1], Matrix4x4.CreateTranslation(17, 28, 39));
        Assert.Equal(0, visited[3].Window.SourcePose.StartSeconds);
        Assert.Equal(0, visited[3].Window.SourcePose.StopSeconds);
        Assert.Equal(maxima, result.MaximumAbsoluteComponentErrors);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(result.MaximumAbsoluteComponentErrors).Clear());
    }

    /// <summary>Refinement retains the entire closed playback interval and reports only accepted-window error maxima.</summary>
    [Fact]
    public void RejectedBroadWindowsDivideWithoutDroppingEitherEndpoint()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([LinearClip()]);
        var (owner, evaluator, _) = Prepare(source);
        var accepted = new List<(float First, float Last)>();
        var attempts = new List<(float First, float Last)>();
        var maxima = new double[source.Nodes.Count];
        var result = owner.Analyze((index, first, last, window) =>
        {
            Assert.Equal(index, window.SourcePose.AnimationIndex);
            CheckSourceSamples(evaluator, window);
            if (index is null)
            {
                Include(maxima, window);
                return true;
            }

            attempts.Add((first, last));
            if ((double)last - first > .25)
            {
                return false;
            }

            accepted.Add((first, last));
            Include(maxima, window);
            return true;
        }, token);

        Assert.Contains((0f, 1f), attempts);
        Assert.True(attempts.Count > accepted.Count);
        Assert.NotEmpty(accepted);
        var ordered = accepted.OrderBy(static window => window.First).ToArray();
        Assert.Equal(0, ordered[0].First);
        Assert.Equal(1, ordered[^1].Last);
        for (var index = 0; index < ordered.Length; index++)
        {
            Assert.True(ordered[index].Last > ordered[index].First);
            Assert.InRange((double)ordered[index].Last - ordered[index].First, 0, .25);
            if (index != 0)
            {
                Assert.Equal(ordered[index - 1].Last, ordered[index].First);
            }
        }

        Assert.Equal(2, result.PhaseCount);
        Assert.Equal(accepted.Count + 1, result.AcceptedWindowCount);
        Assert.Equal(maxima, result.MaximumAbsoluteComponentErrors);
    }

    /// <summary>A rejected singleton or pair of adjacent Float32 instants refuses once without omitting an endpoint.</summary>
    /// <param name="duration">Zero or the smallest positive Float32 playback extent.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(float.Epsilon)]
    public void UnsplittableRejectedWindowsRefuseWithoutCallbackRetries(float duration)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, _) = Prepare(Document([ConstantClip(duration)]));
        var clipCalls = 0;
        BlendNativeHierarchyResult? published = null;

        Assert.Throws<NotSupportedException>(() => published = owner.Analyze((index, first, last, window) =>
        {
            if (index is null)
            {
                return true;
            }

            clipCalls++;
            Assert.Equal(0, index);
            Assert.Equal(0, first);
            Assert.Equal(duration, last);
            Assert.Equal(first, window.SourcePose.StartSeconds);
            Assert.Equal(last, window.SourcePose.StopSeconds);
            return false;
        }, token));
        Assert.Null(published);
        Assert.Equal(1, clipCalls);
        Assert.True(owner.WorkItems > 0);
    }

    /// <summary>Caller failures and cancellation propagate unchanged while spent work survives a later successful analysis.</summary>
    /// <param name="failureKind">A general, arithmetic or unsupported-policy exception raised by the caller.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CallbackFailureAndCancellationPublishNothingAndRetainWork(int failureKind)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var (owner, _, _) = Prepare(source);
        Exception failure = failureKind switch
        {
            0 => new InvalidDataException("The caller refused its independent source evidence."),
            1 => new ArithmeticException("Caller arithmetic failure is not a refinement request."),
            _ => new NotSupportedException("Caller policy failure is not a refinement request.")
        };
        var initialWork = owner.WorkItems;
        BlendNativeHierarchyResult? published = null;
        Assert.Same(failure, Record.Exception(() => published = owner.Analyze(
            (index, _, _, _) => index is null ? true : throw failure, token)));
        Assert.Null(published);
        var failedWork = owner.WorkItems;
        Assert.True(failedWork > initialWork);

        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() => published = owner.Analyze(
            (index, _, _, _) =>
            {
                if (index is not null)
                {
                    canceled.Cancel();
                }

                return true;
            }, canceled.Token)).CancellationToken);
        Assert.Null(published);
        var canceledWork = owner.WorkItems;
        Assert.True(canceledWork > failedWork);

        published = owner.Analyze(static (_, _, _, _) => true, token);
        Assert.Same(source, published.Source);
        Assert.Equal(4, published.PhaseCount);
        Assert.True(owner.WorkItems > canceledWork);
    }

    /// <summary>
    ///     A finite source whose singleton native matrix construction overflows refuses without retrying an indivisible
    ///     rest window.
    /// </summary>
    [Fact]
    public void SingletonArithmeticFailureDoesNotRetryOrPublishAWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new Quaternion(0, 0, MathF.Sqrt(.5f), MathF.Sqrt(.5f));
        var source = new ModelDocument("fixture", "native arithmetic refusal", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("direct root", Matrix4x4.Identity, [1]),
            new SceneNode("finite source", new SceneTrs(Vector3.Zero, rotation, new Vector3(float.MaxValue, 1, 1)))
        ], []);
        var (owner, _, _) = Prepare(source);
        var initialWork = owner.WorkItems;
        var callbacks = 0;
        BlendNativeHierarchyResult? published = null;

        Assert.Throws<NotSupportedException>(() => published = owner.Analyze((_, _, _, _) =>
        {
            callbacks++;
            return true;
        }, token));
        Assert.Null(published);
        Assert.Equal(0, callbacks);
        Assert.InRange(owner.WorkItems - initialWork, 1, 1024);
    }

    /// <summary>Remaining-work checks cannot overflow, partially spend a rejected charge or reset after analysis failure.</summary>
    [Fact]
    public void ExhaustedPersistentBudgetCannotBeResetByAnotherAnalyzeCall()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, _) = Prepare(Document([LinearClip()]));
        owner.ChargeWork(checked((int)(MaximumWork - owner.WorkItems - 1)));
        var nearLimit = owner.WorkItems;
        Assert.Equal(MaximumWork - 1, nearLimit);
        Assert.Throws<NotSupportedException>(() => owner.ChargeWork(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.ChargeWork(-1));
        Assert.Equal(nearLimit, owner.WorkItems);
        Assert.Throws<NotSupportedException>(() => owner.Analyze(static (_, _, _, _) => true, token));
        Assert.InRange(owner.WorkItems, nearLimit, MaximumWork);
        owner.ChargeWork(checked((int)(MaximumWork - owner.WorkItems)));
        Assert.Equal(MaximumWork, owner.WorkItems);
        Assert.Throws<NotSupportedException>(() => owner.Analyze(static (_, _, _, _) => true, token));
        Assert.Throws<NotSupportedException>(() => owner.ChargeWork(int.MaxValue));
        Assert.Equal(MaximumWork, owner.WorkItems);
    }

    /// <summary>
    ///     A tagged query-budget refusal propagates immediately instead of becoming another arithmetic subdivision
    ///     attempt.
    /// </summary>
    [Fact]
    public void ResourceFailureDuringRefinedQueryIsNotRetried()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, _) = Prepare(Document([LinearClip()]));
        var clipCalls = 0;
        var afterCallerCharge = -1L;
        BlendNativeHierarchyResult? published = null;

        var failure = Assert.Throws<NotSupportedException>(() => published = owner.Analyze((index, first, last, _) =>
        {
            if (index is null)
            {
                return true;
            }

            clipCalls++;
            Assert.Equal(0, first);
            Assert.Equal(1, last);
            owner.ChargeWork(checked((int)(MaximumWork - owner.WorkItems - 2)));
            afterCallerCharge = owner.WorkItems;
            return false;
        }, token));

        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(published);
        Assert.Equal(1, clipCalls);
        Assert.Equal(MaximumWork - 2, afterCallerCharge);
        // Exactly one further window-attempt charge fits; its proportional query block must refuse atomically.
        Assert.Equal(afterCallerCharge + 1, owner.WorkItems);
    }

    /// <summary>A phase preparation refusal cannot become repeated window subdivision or a partial coordinator result.</summary>
    [Fact]
    public void UnsupportedPhasePreparationIsNotRetriedAsAWindowFailure()
    {
        var token = TestContext.Current.CancellationToken;
        var general = new SceneAnimation("same", [], matrixTracks:
            [new SceneMatrixTrack(0, UnitTimes, GenericMatrices, SceneMatrixInterpolation.LinearClamped)],
            durationSeconds: 1);
        var (owner, _, _) = Prepare(Document([general]));
        var callbacks = 0;
        BlendNativeHierarchyResult? published = null;

        Assert.Throws<NotSupportedException>(() => published = owner.Analyze((index, _, _, _) =>
        {
            callbacks++;
            Assert.Null(index);
            return true;
        }, token));
        Assert.Null(published);
        Assert.Equal(1, callbacks);
        Assert.True(owner.WorkItems > 0);
    }

    /// <summary>Construction rejects a foreign source association and cancellation before an owner can be published.</summary>
    [Fact]
    public void ForeignLayoutAndCanceledCreationAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        var foreignLayout = BlendNativeHierarchyLayout.Create(Document(), RootNode, token);
        var preparation = new BlendGrannySrtPreparation();

        Assert.Throws<ArgumentException>(() =>
            BlendNativeHierarchyPreparation.Create(evaluator, foreignLayout, preparation, 1, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 1, canceled)).CancellationToken);
    }

    /// <summary>Creates the exact source evaluator and persistent layout used by a test coordinator.</summary>
    /// <param name="source">The original immutable source document.</param>
    /// <param name="optionScale">The unchanged output scale retained by the coordinator.</param>
    /// <returns>The coordinator with its independent source evaluator and exact layout owner.</returns>
    private static (BlendNativeHierarchyPreparation Owner, ScenePoseEvaluator Evaluator, BlendNativeHierarchyLayout
        Layout)
        Prepare(ModelDocument source, double optionScale = 1)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        var owner = BlendNativeHierarchyPreparation.Create(evaluator, layout, new BlendGrannySrtPreparation(),
            optionScale, token);
        return (owner, evaluator, layout);
    }

    /// <summary>Builds a small original hierarchy with a direct matrix root and an ordinary child with observable rest values.</summary>
    /// <param name="clips">Optional explicit clips; otherwise supplies moving, absent and zero-duration original clips.</param>
    /// <returns>A document with duplicate labels and stable original node and animation indices.</returns>
    private static ModelDocument Document(IEnumerable<SceneAnimation>? clips = null)
    {
        return new ModelDocument("fixture", "coordinator source", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(10, 20, 30), [1]),
                new SceneNode("same", new SceneTrs(new Vector3(3, 5, 7), Quaternion.Identity, Vector3.One))
            ], [],
            animations: clips ??
            [
                LinearClip(),
                new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")]),
                ConstantClip(0)
            ]);
    }

    /// <summary>Creates a moving ordinary channel whose source and native windows remain finite under refinement.</summary>
    /// <returns>The exact one-second original clip.</returns>
    private static SceneAnimation LinearClip()
    {
        return new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, UnitTimes, LinearTranslations)],
            durationSeconds: 1);
    }

    /// <summary>Creates a held ordinary channel with an explicitly retained zero or finite playback duration.</summary>
    /// <param name="duration">The complete original playback endpoint.</param>
    /// <returns>The exact constant clip.</returns>
    private static SceneAnimation ConstantClip(float duration)
    {
        return new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                state: SceneAnimationChannelState.Constant,
                staticValue: ConstantTranslation)
        ], durationSeconds: duration);
    }

    /// <summary>Accumulates only the accepted callback windows' public hierarchy errors in original node order.</summary>
    /// <param name="maxima">The caller's independent per-node aggregate.</param>
    /// <param name="window">The accepted complete hierarchy window.</param>
    private static void Include(double[] maxima, BlendNativeHierarchyWindow window)
    {
        Assert.Equal(maxima.Length, window.Hierarchy.Count);
        for (var node = 0; node < maxima.Length; node++)
        {
            maxima[node] = Math.Max(maxima[node], window.Hierarchy[node].MaximumAbsoluteComponentError);
        }
    }

    /// <summary>Checks source endpoint and midpoint worlds independently of the coordinator's destination comparison.</summary>
    /// <param name="evaluator">The exact original source evaluator.</param>
    /// <param name="window">The complete source and destination window passed to the callback.</param>
    private static void CheckSourceSamples(ScenePoseEvaluator evaluator, BlendNativeHierarchyWindow window)
    {
        var token = TestContext.Current.CancellationToken;
        var source = window.SourcePose;
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 2; sample++)
        {
            var seconds =
                (float)(source.StartSeconds + ((double)source.StopSeconds - source.StartSeconds) * sample / 2);
            if (source.AnimationIndex is { } clip)
            {
                evaluator.EvaluateClip(pose, clip, seconds, token);
            }
            else
            {
                evaluator.EvaluateRest(pose, token);
            }

            for (var node = 0; node < evaluator.Document.Nodes.Count; node++)
            {
                Contains(source.LocalMatrices[node], pose.LocalMatrices.Span[node]);
                Contains(source.WorldMatrices[node], pose.WorldMatrices.Span[node]);
            }
        }
    }

    /// <summary>Checks each independently evaluated stored matrix component against its inclusive source envelope.</summary>
    /// <param name="bounds">The complete immutable source matrix enclosure.</param>
    /// <param name="actual">The independently evaluated or analytically known source matrix.</param>
    private static void Contains(SceneAffineMatrixEnvelope bounds, Matrix4x4 actual)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var component = bounds.Components[row * 4 + column];
            Assert.InRange(actual[row, column], component.Low, component.High);
        }
    }
}
