// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Times each scene request of one view from its request to its first presented frame.</summary>
/// <param name="host">The view that raises the timing, on whose UI thread every member runs.</param>
/// <remarks>
///     The controller marks each phase as its request passes it. A request that retires before presenting is
///     forgotten without a report. Reports are queued to the dispatcher after the frame callback completes, and
///     observer failures are contained.
/// </remarks>
internal sealed class NativeSceneAdoptionTimer(ContentControl host)
{
    private readonly Dictionary<NativeSceneRequest, NativeSceneAdoptionMarks> _pending = [];
    private long _completed;

    /// <summary>Raised on the view's UI thread once per request, after its first presented frame.</summary>
    internal event EventHandler<NativeSceneAdoptionTiming>? Timed;

    /// <summary>Starts timing a newly registered request.</summary>
    /// <param name="request">The registered request.</param>
    /// <param name="hostRequested">The presenter's earlier request timestamp, or zero when the host called the view.</param>
    internal void Requested(NativeSceneRequest request, long hostRequested)
    {
        var now = Stopwatch.GetTimestamp();
        _pending[request] = new NativeSceneAdoptionMarks(hostRequested > 0 && hostRequested <= now ? hostRequested : now,
            now);
    }

    /// <summary>Marks the start of CPU preparation.</summary>
    /// <param name="request">The request about to prepare.</param>
    internal void PreparationStarted(NativeSceneRequest request)
    {
        if (_pending.TryGetValue(request, out var marks))
        {
            marks.PreparationStarted = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Marks the end of CPU preparation.</summary>
    /// <param name="request">The request that prepared.</param>
    internal void Prepared(NativeSceneRequest request)
    {
        if (_pending.TryGetValue(request, out var marks))
        {
            marks.Prepared = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Marks the start of a presenter's commit.</summary>
    /// <param name="request">The prepared request being committed.</param>
    internal void CommitStarted(NativeSceneRequest request)
    {
        if (_pending.TryGetValue(request, out var marks))
        {
            marks.CommitStarted = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Marks the creation and mounting of the request's native viewport.</summary>
    /// <param name="request">The request being mounted.</param>
    internal void Mounted(NativeSceneRequest request)
    {
        if (_pending.TryGetValue(request, out var marks))
        {
            marks.Mounted = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Completes a request's timing and resource counts at its first presented frame and queues the report.</summary>
    /// <param name="request">The current request whose viewport presented.</param>
    /// <param name="presented">Stopwatch timestamp of the present.</param>
    /// <remarks>Later frames of the same request find nothing pending and cost one dictionary probe at most.</remarks>
    internal void Presented(NativeSceneRequest request, long presented)
    {
        if (_pending.Count == 0 || !_pending.Remove(request, out var marks) || request.Playback is not { } playback)
        {
            return;
        }

        var counts = playback.InitializationCounts;
        var timing = marks.ToTiming(request.Identity, ++_completed, playback.InitializationStartedTimestamp,
            playback.InitializationCompletedTimestamp, presented, 1000d / Stopwatch.Frequency) with
        {
            ShaderCompilations = counts.ShaderCompilations,
            ShaderCacheHits = counts.ShaderCacheHits,
            ShaderPacksRead = counts.ShaderPacksRead,
            ShaderPackEntriesServed = counts.ShaderPackEntriesServed,
            ShaderPackFailures = counts.ShaderPackFailures,
            PipelinesCreated = counts.PipelinesCreated,
            PipelinesReused = counts.PipelinesReused
        };
        if (Timed is not null)
        {
            _ = host.DispatcherQueue.TryEnqueue(() => Raise(timing));
        }
    }

    /// <summary>Drops a request that retires, presented or not.</summary>
    /// <param name="request">The retiring request.</param>
    internal void Forget(NativeSceneRequest request)
    {
        _pending.Remove(request);
    }

    /// <summary>Reports one adoption to each observer, containing observer failures.</summary>
    /// <param name="timing">The completed adoption.</param>
    private void Raise(NativeSceneAdoptionTiming timing)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(Timed))
        {
            try
            {
                handler(host, timing);
            }
            catch (Exception)
            {
                /* Timing observers do not own the scene or its native resources. */
            }
        }
    }
}
