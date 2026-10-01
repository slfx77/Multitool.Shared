// SPDX-License-Identifier: 0BSD

using System.Diagnostics;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains constant-space progress for a canceled hierarchy proof without publishing partial evidence.</summary>
/// <remarks>Only scalar counters, one current interval and the most recent refusal are retained. Timings are
/// diagnostic wall time, not a change to work admission, numerical limits, output or cancellation ownership.</remarks>
/// <param name="work">The existing per-plan work budget, whose completed charges remain authoritative.</param>
internal sealed class ModelGltfHierarchyProgress(ModelGltfHierarchyWorkBudget work)
{
    internal const string DataKey = "Slfx77.Multitool.Media.Models.HierarchyProgress";
    private long _stamp = Stopwatch.GetTimestamp();
    private long _localTicks;
    private long _geometryTicks;
    private long _otherTicks;
    private string _stage = "preparation";
    private int _clip = -1;
    private (float First, float Last)? _window;
    private int _pending;
    private int _accepted;
    private int _refined;
    private int? _acceptedClip;
    private (float First, float Last)? _acceptedWindow;
    private string? _lastRefusal;
    private int? _refusedClip;
    private (float First, float Last)? _refusedWindow;
    private int? _refusedNode;
    private int? _refusedVertex;
    private double? _refusedBound;

    /// <summary>Records the next proof domain before its unchanged work admission and execution.</summary>
    /// <param name="clip">Original clip index, or minus one for rest.</param>
    /// <param name="window">Current closed interval, or null for a complete phase.</param>
    /// <param name="pending">Sibling windows already retained by the existing depth-first traversal.</param>
    internal void Begin(int clip, (float First, float Last)? window, int pending)
    {
        SetStage("admission");
        _clip = clip;
        _window = window;
        _pending = pending;
    }

    /// <summary>Accumulates elapsed work under the preceding stage and records the next fixed planner stage.</summary>
    /// <param name="stage">Local construction, geometry proof, or another planner stage.</param>
    internal void SetStage(string stage)
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = now - _stamp;
        if (_stage == "locals") _localTicks += elapsed;
        else if (_stage == "geometry") _geometryTicks += elapsed;
        else _otherTicks += elapsed;
        _stamp = now;
        _stage = stage;
    }

    /// <summary>Counts only a complete admitted window after its maxima have been retained.</summary>
    internal void Accepted()
    {
        _accepted++;
        _acceptedClip = _clip;
        _acceptedWindow = _window;
    }

    /// <summary>Records one discarded broad proof without retaining its exception, source arrays or scratch buffers.</summary>
    /// <param name="failure">The original refusal being handled by the unchanged subdivision policy.</param>
    internal void Refined(NotSupportedException failure)
    {
        _refined++;
        _lastRefusal = failure.Message.Length <= 512 ? failure.Message : failure.Message[..512];
        _refusedClip = _clip;
        _refusedWindow = _window;
        _refusedNode = null;
        _refusedVertex = null;
        _refusedBound = null;
        if (failure.Data[ModelGltfSkinPositionFailure.DataKey] is not IReadOnlyDictionary<string, object> point) return;
        if (point.TryGetValue("node", out var node) && node is int nodeIndex) _refusedNode = nodeIndex;
        if (point.TryGetValue("vertex", out var vertex) && vertex is int vertexIndex) _refusedVertex = vertexIndex;
        if (point.TryGetValue("vertexBound", out var bound) && bound is double displacement) _refusedBound = displacement;
    }

    /// <summary>Adds an owned snapshot to the original cancellation exception without replacing it or its token.</summary>
    /// <param name="failure">The original cancellation exception, subsequently rethrown unchanged.</param>
    /// <remarks>The dictionary and interval arrays are allocated only on cancellation. No animation keys,
    /// source paths, source objects or partial successful proof are added to serialized output.</remarks>
    internal void Attach(OperationCanceledException failure)
    {
        SetStage(_stage);
        failure.Data[DataKey] = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["attempts"] = work.Attempts,
            ["acceptedWindows"] = _accepted,
            ["refinedAttempts"] = _refined,
            ["clip"] = _clip,
            ["window"] = _window is { } window ? new[] { window.First, window.Last } : null,
            ["pendingSiblings"] = _pending,
            ["stage"] = _stage,
            ["localMilliseconds"] = _localTicks * 1000d / Stopwatch.Frequency,
            ["geometryMilliseconds"] = _geometryTicks * 1000d / Stopwatch.Frequency,
            ["otherMilliseconds"] = _otherTicks * 1000d / Stopwatch.Frequency,
            ["lastRefusal"] = _lastRefusal,
            ["lastAcceptedClip"] = _acceptedClip,
            ["lastAcceptedWindow"] = _acceptedWindow is { } accepted ? new[] { accepted.First, accepted.Last } : null,
            ["lastRefusedClip"] = _refusedClip,
            ["lastRefusedWindow"] = _refusedWindow is { } refused ? new[] { refused.First, refused.Last } : null,
            ["lastRefusedNode"] = _refusedNode,
            ["lastRefusedVertex"] = _refusedVertex,
            ["lastRefusedBound"] = _refusedBound
        };
    }
}
