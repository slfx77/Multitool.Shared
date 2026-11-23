// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains fixed-size charged-work context for one original phase, including every native-key retry.</summary>
/// <remarks>
///     Uses the coordinator's existing fixed bookkeeping reservation. It retains no windows, source poses,
///     geometry or per-attempt logs. Stage values describe admitted work units, not elapsed time or complete fidelity.
/// </remarks>
internal sealed class BlendNativeRefinementWorkContext
{
    /// <summary>Stable namespace for scalar terminal diagnostics read by the native qualification runner.</summary>
    internal const string Prefix = "BlenderNativeRefinement.";

    private readonly long _initialWork;
    private readonly BlendNativeHierarchyPreparation _owner;
    private readonly int? _phase;
    private readonly long[] _work = new long[6];
    private int _attempts;
    private float _first;
    private bool _hasInterval;
    private bool _hasPoint;
    private float _last;
    private EnclosureFailure? _lastEnclosureFailure;
    private long _lastWork;
    private int _pending;
    private float _point;
    private int _requested;
    private Stage _stage;

    /// <summary>Starts one phase-local delta ledger without charging or changing the persistent owner.</summary>
    /// <param name="owner">The unchanged persistent work and native-revision owner.</param>
    /// <param name="phase">The original clip index; null identifies independent true rest.</param>
    internal BlendNativeRefinementWorkContext(BlendNativeHierarchyPreparation owner, int? phase)
    {
        _owner = owner;
        _phase = phase;
        _initialWork = owner.WorkItems;
        _lastWork = _initialWork;
    }

    /// <summary>Counts the next attempt while preserving work totals from every earlier retry of this phase.</summary>
    internal void BeginAttempt()
    {
        Enter(Stage.PhasePreparation);
        _attempts++;
        _hasInterval = false;
        _first = 0;
        _last = 0;
        _hasPoint = false;
        _point = 0;
        _pending = 0;
        _requested = 0;
        _lastEnclosureFailure = null;
    }

    /// <summary>Retains the actual declined covering interval, independently of a later work-exhaustion interval.</summary>
    /// <param name="failure">The already caught subdividable enclosure failure; no query is repeated.</param>
    internal void SetEnclosureFailure(Exception failure)
    {
        _lastEnclosureFailure = new EnclosureFailure(_first, _last, _owner.NativeRevision, _owner.WorkItems,
            failure.GetType().FullName ?? failure.GetType().Name, BoundedMessage(failure));
    }

    /// <summary>Bounds diagnostic text within the existing fixed coordinator/query reservation.</summary>
    internal static string BoundedMessage(Exception failure)
    {
        try
        {
            var message = failure.Message;
            return message.Length <= 1024 ? message : message[..1024];
        }
        catch
        {
            // Optional text must not change the handling of the already caught exception.
            return "Exception message unavailable.";
        }
    }

    /// <summary>Attributes only newly admitted owner work to the preceding stage before selecting the next stage.</summary>
    /// <param name="stage">The operation that is about to execute, including its failure path.</param>
    internal void Enter(Stage stage)
    {
        var current = _owner.WorkItems;
        _work[(int)_stage] += current - _lastWork;
        _lastWork = current;
        _stage = stage;
    }

    /// <summary>Records the active exact stored interval after it is popped, excluding it from remaining pending count.</summary>
    /// <param name="first">The exact inclusive Float32 start.</param>
    /// <param name="last">The exact inclusive Float32 stop.</param>
    /// <param name="pending">Remaining stack entries after the active interval is popped.</param>
    /// <param name="requested">Failed points already queued for native refinement.</param>
    internal void SetInterval(float first, float last, int pending, int requested)
    {
        Enter(Stage.AggregationOther);
        _hasInterval = true;
        _first = first;
        _last = last;
        _hasPoint = false;
        _point = 0;
        SetQueueCounts(pending, requested);
    }

    /// <summary>Retains the exact singleton selected inside the current original interval.</summary>
    /// <param name="point">The stored Float32 singleton whose source execution is about to run.</param>
    internal void SetPoint(float point)
    {
        _hasPoint = true;
        _point = point;
        Enter(Stage.PointEnclosure);
    }

    /// <summary>Updates bounded queue sizes after a successful stack or requested-key mutation.</summary>
    /// <param name="pending">Remaining stack entries; the active interval is excluded.</param>
    /// <param name="requested">Already queued failed native sample instants.</param>
    internal void SetQueueCounts(int pending, int requested)
    {
        _pending = pending;
        _requested = requested;
    }

    /// <summary>Snapshots one terminal failure and always declines its exception filter, preserving the original throw.</summary>
    /// <param name="failure">The exact propagated source, caller, cancellation or resource exception.</param>
    /// <returns>False so the existing exception continues without interception, retry, wrapping or a changed stack.</returns>
    /// <remarks>
    ///     The filter also preserves the original exception if its Data implementation rejects a write.
    ///     Only scalar data is attached, once. Work totals include admitted work before a partially failed stage;
    ///     rejected charge blocks contribute no invented work. A phase index of -1 denotes independent true rest.
    /// </remarks>
    internal bool RecordFailure(Exception failure)
    {
        var data = failure.Data;
        if (data.Contains(Prefix + "SnapshotVersion"))
        {
            return false;
        }

        Enter(_stage);
        data[Prefix + "PhaseIndex"] = _phase ?? -1;
        data[Prefix + "AttemptCount"] = _attempts;
        data[Prefix + "NativeRevision"] = _owner.NativeRevision;
        data[Prefix + "Stage"] = _stage.ToString();
        data[Prefix + "WorkItemsAtPhaseStart"] = _initialWork;
        data[Prefix + "WorkItemsAtFailure"] = _lastWork;
        data[Prefix + "WorkItemsInPhase"] = _lastWork - _initialWork;
        data[Prefix + "WorkItemsRemaining"] = _owner.RemainingWork;
        data[Prefix + "Work.AggregationOther"] = _work[(int)Stage.AggregationOther];
        data[Prefix + "Work.PhasePreparation"] = _work[(int)Stage.PhasePreparation];
        data[Prefix + "Work.IntervalEnclosure"] = _work[(int)Stage.IntervalEnclosure];
        data[Prefix + "Work.PointEnclosure"] = _work[(int)Stage.PointEnclosure];
        data[Prefix + "Work.GeometryCallback"] = _work[(int)Stage.GeometryCallback];
        data[Prefix + "Work.NativeRefinement"] = _work[(int)Stage.NativeRefinement];
        data[Prefix + "HasInterval"] = _hasInterval;
        data[Prefix + "IntervalFirstSeconds"] = _first;
        data[Prefix + "IntervalLastSeconds"] = _last;
        data[Prefix + "IntervalFirstBits"] = BitConverter.SingleToInt32Bits(_first);
        data[Prefix + "IntervalLastBits"] = BitConverter.SingleToInt32Bits(_last);
        data[Prefix + "HasPoint"] = _hasPoint;
        data[Prefix + "PointSeconds"] = _point;
        data[Prefix + "PointBits"] = BitConverter.SingleToInt32Bits(_point);
        data[Prefix + "PendingCount"] = _pending;
        data[Prefix + "RequestedCount"] = _requested;
        if (_lastEnclosureFailure is { } rejected)
        {
            const string rejectionPrefix = Prefix + "LastEnclosureFailure.";
            data[rejectionPrefix + "PhaseIndex"] = _phase ?? -1;
            data[rejectionPrefix + "IntervalFirstBits"] = BitConverter.SingleToInt32Bits(rejected.First);
            data[rejectionPrefix + "IntervalLastBits"] = BitConverter.SingleToInt32Bits(rejected.Last);
            data[rejectionPrefix + "NativeRevision"] = rejected.NativeRevision;
            data[rejectionPrefix + "WorkItems"] = rejected.WorkItems;
            data[rejectionPrefix + "ExceptionType"] = rejected.Type;
            data[rejectionPrefix + "ExceptionMessage"] = rejected.Message;
        }

        data[Prefix + "SnapshotVersion"] = 1;
        return false;
    }

    /// <summary>Names stable, disjoint categories of the existing persistent work allowance.</summary>
    internal enum Stage
    {
        AggregationOther,
        PhasePreparation,
        IntervalEnclosure,
        PointEnclosure,
        GeometryCallback,
        NativeRefinement
    }

    /// <summary>One current-attempt failure, with bounded text and no retained exception, pose, palette or source.</summary>
    private readonly record struct EnclosureFailure(
        float First,
        float Last,
        long NativeRevision,
        long WorkItems,
        string Type,
        string Message);
}
