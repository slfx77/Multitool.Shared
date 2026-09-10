using System.Reflection;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Observes a real inactive-pose publication before requesting cancellation, without production callbacks or mutation hooks.</summary>
internal static class SceneAtomicProbeCancellation
{
    /// <summary>Runs the actual finite large sample and drains the phase observer before any result inspection.</summary>
    /// <param name="evaluator">Exact owner of the fresh paired workspace.</param>
    /// <param name="sample">Workspace with only its first pair published.</param>
    /// <param name="lifetime">Owner cancellation; native and UI objects never cross to the observer thread.</param>
    /// <returns>Explicit observed phase and active-pair retention facts; a missed phase is not a passing result.</returns>
    internal static async Task<JsonObject> ObserveAsync(SceneSampleEvaluator evaluator, SceneSampleWorkspace sample,
        CancellationToken lifetime)
    {
        var activePose = sample.Pose;
        var activeNormals = sample.Normals;
        var revision = sample.Revision;
        var working = SceneBufferProbeReadback.Field<object>(sample, "_working");
        var pose = Component<ScenePoseWorkspace>(working, "Pose");
        var normals = Component<SceneNormalWorkspace>(working, "Normals");
        if (pose.HasPose || normals.HasNormals) throw new InvalidOperationException("Cancellation phase requires a fresh inactive pair.");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = 0;
        var observer = Task.Factory.StartNew(() =>
        {
            ready.TrySetResult();
            var observed = SpinWait.SpinUntil(() => pose.HasPose || Volatile.Read(ref finished) != 0, TimeSpan.FromSeconds(20));
            if (!observed || !pose.HasPose) return (Observed: false, Overlap: (Exception?)null);
            Exception? overlap = null;
            try { evaluator.EvaluateRest(sample, lifetime); }
            catch (Exception error) { overlap = error; }
            cancellation.Cancel();
            return (Observed: true, Overlap: overlap);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        OperationCanceledException? canceled = null;
        try
        {
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), lifetime);
            try { evaluator.EvaluateClip(sample, 0, 1, cancellation.Token); }
            catch (OperationCanceledException error) { canceled = error; }
        }
        finally
        {
            Volatile.Write(ref finished, 1);
            await observer.WaitAsync(TimeSpan.FromSeconds(25), CancellationToken.None);
        }
        var result = await observer;
        return new JsonObject
        {
            ["observed"] = result.Observed, ["canceled"] = canceled is not null,
            ["inactivePoseVersion"] = pose.Version, ["inactiveNormalVersion"] = normals.Version,
            ["inactiveHasNormals"] = normals.HasNormals,
            ["overlapRejected"] = result.Overlap is InvalidOperationException,
            ["overlapFailure"] = result.Overlap?.ToString(),
            ["activeRetained"] = sample.Revision == revision && ReferenceEquals(sample.Pose, activePose) && ReferenceEquals(sample.Normals, activeNormals),
            ["phasePassed"] = result.Observed && canceled is not null && pose.Version == 1 && normals.Version == 0 &&
                !normals.HasNormals && result.Overlap is InvalidOperationException && sample.Revision == revision &&
                ReferenceEquals(sample.Pose, activePose) && ReferenceEquals(sample.Normals, activeNormals)
        };
    }

    /// <summary>Reads one existing inactive component identity before sampling starts.</summary>
    /// <typeparam name="T">Expected existing public workspace type.</typeparam>
    /// <param name="pair">Private retained pair inspected without modification.</param>
    /// <param name="name">Exact inventoried internal property name.</param>
    /// <returns>The borrowed component.</returns>
    private static T Component<T>(object pair, string name) where T : class =>
        pair.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pair) as T ??
        throw new InvalidOperationException("Inactive sample inspection property changed: " + name);
}
