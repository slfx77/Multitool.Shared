using System.Reflection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Observes an actual inactive pose publication before canceling its unfinished normal stage, without production
///     callbacks.
/// </summary>
public sealed class SceneSampleCancellationTests
{
    private readonly ITestOutputHelper _output;

    /// <summary>Retains the test runner's artifact output for explicit observed-phase or unexercised-gap reporting.</summary>
    /// <param name="output">Runner-owned output sink; never passed to production sampling.</param>
    public SceneSampleCancellationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    ///     A bounded observer cancels after the inactive pose actually publishes while the active complete pair remains
    ///     intact.
    /// </summary>
    /// <returns>Completion after the observer has exited and all private fixture work is finished.</returns>
    /// <remarks>
    ///     The reflection is read-only phase observation of existing private state, not a mutation or production test hook.
    ///     It does not establish concurrent-read support for application callers. If scheduling misses the required phase,
    ///     the test reports an explicit skip rather than claiming a precanceled or fully completed sample proves this seam.
    /// </remarks>
    [Fact]
    public async Task CancelAfterInactivePosePublicationPreservesActivePair()
    {
        var testToken = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Large(), cancellationToken: testToken);
        var sample = evaluator.CreateWorkspace(0, testToken);
        evaluator.EvaluateRest(sample, testToken);
        var activePose = sample.Pose;
        var activeNormals = sample.Normals;
        var activePositions = activePose.GetWorldPositions(0);
        var lastPosition = activePositions.Span[^1];
        var working = typeof(SceneSampleWorkspace).GetField("_working", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sample)!;
        var inactivePose = ReadComponent<ScenePoseWorkspace>(working, "Pose");
        var inactiveNormals = ReadComponent<SceneNormalWorkspace>(working, "Normals");
        Assert.False(inactivePose.HasPose);
        Assert.False(inactiveNormals.HasNormals);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = 0;
        // A dedicated observer avoids depending on an available thread-pool worker during CPU-bound sampling.
        var observer = Task.Factory.StartNew(() =>
        {
            ready.TrySetResult();
            var observed = SpinWait.SpinUntil(() => inactivePose.HasPose || Volatile.Read(ref finished) != 0,
                TimeSpan.FromSeconds(20));
            if (!observed || !inactivePose.HasPose)
            {
                return (Observed: false, ConcurrentFailure: null);
            }

            var concurrentFailure = Record.Exception(() => evaluator.EvaluateRest(sample, testToken));
            cancellation.Cancel();
            return (Observed: true, ConcurrentFailure: concurrentFailure);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        OperationCanceledException? canceled = null;
        try
        {
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), testToken);
            try
            {
                evaluator.EvaluateRest(sample, cancellation.Token);
            }
            catch (OperationCanceledException error)
            {
                canceled = error;
            }
        }
        finally
        {
            Volatile.Write(ref finished, 1);
            await observer.WaitAsync(TimeSpan.FromSeconds(25), CancellationToken.None);
        }

        var observation = await observer;
        _output.WriteLine($"ObservedInactivePose={observation.Observed}; InactivePoseVersion={inactivePose.Version}; " +
                          $"InactiveNormalVersion={inactiveNormals.Version}; ActiveRevision={sample.Revision}; " +
                          $"Canceled={canceled is not null}; ConcurrentFailure={observation.ConcurrentFailure?.GetType().FullName ?? "none"}.");
        if (canceled is not null)
        {
            Assert.Same(activePose, sample.Pose);
            Assert.Same(activeNormals, sample.Normals);
            Assert.Equal(1, sample.Revision);
            Assert.Equal(lastPosition, activePositions.Span[^1]);
        }

        if (!observation.Observed || canceled is null || inactiveNormals.HasNormals)
        {
            Assert.Skip(
                "Scheduling did not expose cancellation after inactive pose publication and before normal publication; this phase remains unexercised.");
        }

        Assert.Equal(1, inactivePose.Version);
        Assert.Equal(0, inactiveNormals.Version);
        Assert.IsType<InvalidOperationException>(observation.ConcurrentFailure);
        evaluator.EvaluateRest(sample, testToken);
        Assert.Equal(2, sample.Revision);
        Assert.Same(inactivePose, sample.Pose);
        Assert.Equal(2, sample.Pose.Version);
        Assert.Equal(1, sample.Normals.Version);
        Assert.Equal(2, sample.Normals.PoseVersion);
        Assert.Equal(lastPosition, sample.Pose.GetWorldPositions(0).Span[^1]);
    }

    /// <summary>Reads an existing inactive component identity solely to observe the phase of the real evaluator.</summary>
    /// <typeparam name="T">The existing public pose or normal workspace type.</typeparam>
    /// <param name="pair">Private pair retained by the fixture workspace before any concurrent sampling.</param>
    /// <param name="property">The exact internal component property name.</param>
    /// <returns>The same retained component without changing state or replacing an evaluator.</returns>
    private static T ReadComponent<T>(object pair, string property) where T : class
    {
        return (T)pair.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pair)!;
    }
}
