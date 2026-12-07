// SPDX-License-Identifier: 0BSD

using System.Diagnostics;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     Always-on accounting of a native viewport's presented frames: intervals, stalls, CPU timing and
///     input-to-present latency.
/// </summary>
/// <remarks>
///     <para>
///         The newest <see cref="Capacity" /> frames stay in a fixed ring, and running sums cover the current window,
///         which starts at creation or at the latest reset. Recording a frame takes no lock and allocates nothing.
///     </para>
///     <para>
///         Threads: the UI thread of the viewport that records into this instance is the only writer of frames, and
///         only one viewport may present into an instance at a time. <see cref="RecordInput()" />, <see cref="Read()" />,
///         <see cref="ReadAndReset()" />, <see cref="Reset()" /> and <see cref="CopyFrames" /> are safe from any thread:
///         readers copy under a sequence counter and retry when a frame was recorded meanwhile, so the writer never
///         waits for them. A reset is posted by frame number; the writer applies it before its next frame, and reads
///         already leave out the frames before it, so no frame is lost or counted twice between two windows.
///     </para>
///     <para>
///         A frame's interval runs from the previous present while frames were requested without a break, and from
///         the request that woke an idle viewport otherwise; a static scene that draws nothing is therefore never a
///         stall, while a requested frame that is late is.
///     </para>
/// </remarks>
public sealed class NativeViewportFrameStatistics
{
    /// <summary>The number of recent frames kept by default, 12 seconds at 60 frames per second.</summary>
    /// <remarks>
    ///     At 112 bytes a frame the default ring stays under the 85,000-byte large-object threshold, so creating
    ///     statistics never puts an array on the large object heap, which only a full collection frees.
    /// </remarks>
    public const int DefaultCapacity = 720;

    /// <summary>The frame interval, in milliseconds, at and above which a frame counts as a stall.</summary>
    public const double StallMilliseconds = 400;

    private readonly double _millisecondsPerTick;
    private readonly NativeViewportFrameTiming[] _ring;
    private WindowStart _applied;
    private long _lastPresent;
    private long _pendingInput;
    private long _recorded;
    private WindowStart _requested;
    private long _sequence;
    private NativeViewportFrameWindow _window;

    /// <summary>Creates empty statistics whose first window starts now.</summary>
    /// <param name="capacity">The number of recent frames kept for <see cref="CopyFrames" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">The capacity is not positive.</exception>
    public NativeViewportFrameStatistics(int capacity = DefaultCapacity)
        : this(capacity, Stopwatch.Frequency, Stopwatch.GetTimestamp())
    {
    }

    /// <summary>Creates empty statistics on an explicit clock, for tests with injected timestamps.</summary>
    /// <param name="capacity">The number of recent frames kept.</param>
    /// <param name="frequency">Timestamp ticks per second.</param>
    /// <param name="startTimestamp">The timestamp at which the first window starts.</param>
    internal NativeViewportFrameStatistics(int capacity, long frequency, long startTimestamp)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequency);
        _ring = new NativeViewportFrameTiming[capacity];
        _millisecondsPerTick = 1000d / frequency;
        _applied = new WindowStart(0, startTimestamp);
        _requested = _applied;
        _window = new NativeViewportFrameWindow(startTimestamp, 1);
    }

    /// <summary>Gets the number of recent frames kept for <see cref="CopyFrames" />.</summary>
    public int Capacity => _ring.Length;

    /// <summary>Records that a pointer or key event which changes the drawn view arrived now.</summary>
    /// <remarks>The next frame that starts after it reports the input-to-present latency. Any thread may call this.</remarks>
    public void RecordInput()
    {
        RecordInput(Stopwatch.GetTimestamp());
    }

    /// <summary>Records the arrival of a pointer or key event which changes the drawn view.</summary>
    /// <param name="timestamp">The Stopwatch timestamp at which the event arrived.</param>
    /// <remarks>
    ///     The first input that no frame has taken yet is kept, and later inputs wait with it, so the latency a frame
    ///     reports is that of the input that waited longest. The first frame that starts at or after the kept input
    ///     takes it when the frame begins and reports its latency at its present; an input recorded while that frame
    ///     renders waits for the next one. Record only input that changes what the viewport draws: an input that
    ///     requests no frame would pair with a later, unrelated one. Any thread may call this.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The timestamp is not positive.</exception>
    public void RecordInput(long timestamp)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(timestamp);
        Interlocked.CompareExchange(ref _pendingInput, timestamp, 0);
    }

    /// <summary>Copies the current window without changing it.</summary>
    /// <returns>The window from its start to now.</returns>
    public NativeViewportFrameStatisticsSnapshot Read()
    {
        return Read(Stopwatch.GetTimestamp());
    }

    /// <summary>Copies the current window and starts a new one, so the next read covers only later frames.</summary>
    /// <returns>The window that ended with this read, including its longest interval.</returns>
    public NativeViewportFrameStatisticsSnapshot ReadAndReset()
    {
        return ReadAndReset(Stopwatch.GetTimestamp());
    }

    /// <summary>Starts a new window now without reading the current one.</summary>
    public void Reset()
    {
        Reset(Stopwatch.GetTimestamp());
    }

    /// <summary>Copies the current window's newest frames, oldest first.</summary>
    /// <param name="destination">Receives at most its length, and at most <see cref="Capacity" />, frames.</param>
    /// <returns>The number of frames copied.</returns>
    public int CopyFrames(Span<NativeViewportFrameTiming> destination)
    {
        var spinner = new SpinWait();
        while (true)
        {
            var sequence = Volatile.Read(ref _sequence);
            if ((sequence & 1) == 0)
            {
                var recorded = Volatile.Read(ref _recorded);
                var first = Math.Max(Volatile.Read(ref _requested).AfterFrame + 1,
                    Math.Max(recorded - _ring.Length + 1, recorded - destination.Length + 1));
                var count = (int)Math.Max(0, recorded - first + 1);
                for (var offset = 0; offset < count; offset++)
                {
                    destination[offset] = _ring[Slot(first + offset)];
                }

                Interlocked.MemoryBarrier();
                if (Volatile.Read(ref _sequence) == sequence)
                {
                    return count;
                }
            }

            spinner.SpinOnce();
        }
    }

    /// <summary>Converts a Stopwatch tick count to milliseconds on this instance's clock.</summary>
    /// <param name="ticks">A tick difference.</param>
    /// <returns>The same span in milliseconds.</returns>
    internal double ToMilliseconds(long ticks)
    {
        return ticks * _millisecondsPerTick;
    }

    /// <summary>Takes the waiting input when a frame begins, so the frame reports that input's latency.</summary>
    /// <param name="frameStart">The Stopwatch timestamp at which the frame callback began.</param>
    /// <returns>The waiting input's timestamp, or zero when none waited or the waiting one arrived after the start.</returns>
    /// <remarks>Called on the recording viewport's UI thread, the only consumer, before the renderer samples the view.</remarks>
    internal long TakeInput(long frameStart)
    {
        var input = Volatile.Read(ref _pendingInput);
        if (input == 0 || input > frameStart)
        {
            return 0;
        }

        return Interlocked.CompareExchange(ref _pendingInput, 0, input) == input ? input : 0;
    }

    /// <summary>Records one presented frame on the recording viewport's UI thread.</summary>
    /// <param name="frame">The frame with its timestamps, the input it took and renderer timing.</param>
    /// <returns>The stored frame, with its index, interval and input latency resolved.</returns>
    /// <remarks>Never blocks and never allocates; readers that overlap it retry.</remarks>
    internal NativeViewportFrameTiming Record(in NativeViewportFrameTiming frame)
    {
        var requested = Volatile.Read(ref _requested);
        Interlocked.Increment(ref _sequence);
        if (!ReferenceEquals(requested, _applied))
        {
            _window = Collect(requested, _recorded);
            Volatile.Write(ref _applied, requested);
        }

        var index = _recorded + 1;
        var reference = frame.RequestTimestamp;
        if (reference == 0)
        {
            reference = _lastPresent != 0 ? _lastPresent : frame.FrameStartTimestamp;
        }

        var stored = frame with
        {
            Index = index,
            IntervalMilliseconds = ToMilliseconds(Math.Max(0, frame.PresentTimestamp - reference)),
            InputLatencyMilliseconds = frame.InputTimestamp == 0
                ? double.NaN
                : ToMilliseconds(Math.Max(0, frame.PresentTimestamp - frame.InputTimestamp))
        };
        _ring[Slot(index)] = stored;
        _window.Add(in stored);
        _lastPresent = frame.PresentTimestamp;
        Volatile.Write(ref _recorded, index);
        Interlocked.Increment(ref _sequence);
        return stored;
    }

    /// <summary>Copies the current window as of an explicit timestamp.</summary>
    /// <param name="timestamp">The read's timestamp.</param>
    /// <returns>The window from its start to the timestamp.</returns>
    internal NativeViewportFrameStatisticsSnapshot Read(long timestamp)
    {
        var spinner = new SpinWait();
        while (true)
        {
            var sequence = Volatile.Read(ref _sequence);
            if ((sequence & 1) == 0)
            {
                var requested = Volatile.Read(ref _requested);
                var recorded = Volatile.Read(ref _recorded);
                var window = ReferenceEquals(requested, Volatile.Read(ref _applied))
                    ? _window
                    : Collect(requested, recorded);
                Interlocked.MemoryBarrier();
                if (Volatile.Read(ref _sequence) == sequence)
                {
                    return window.ToSnapshot(timestamp, recorded, _millisecondsPerTick);
                }
            }

            spinner.SpinOnce();
        }
    }

    /// <summary>Copies the current window and posts a new one after its newest frame.</summary>
    /// <param name="timestamp">The read's timestamp, which also starts the new window.</param>
    /// <returns>The window that ended with this read.</returns>
    internal NativeViewportFrameStatisticsSnapshot ReadAndReset(long timestamp)
    {
        var snapshot = Read(timestamp);
        Post(snapshot.RecordedFrameCount, timestamp);
        return snapshot;
    }

    /// <summary>Posts a new window after the newest recorded frame.</summary>
    /// <param name="timestamp">The timestamp at which the new window starts.</param>
    internal void Reset(long timestamp)
    {
        Post(Volatile.Read(ref _recorded), timestamp);
    }

    /// <summary>Publishes a window start unless a later one is already posted.</summary>
    /// <param name="afterFrame">The newest frame the ending window keeps.</param>
    /// <param name="timestamp">The timestamp at which the new window starts.</param>
    private void Post(long afterFrame, long timestamp)
    {
        var next = new WindowStart(afterFrame, timestamp);
        var current = Volatile.Read(ref _requested);
        while (current.AfterFrame <= afterFrame)
        {
            var observed = Interlocked.CompareExchange(ref _requested, next, current);
            if (ReferenceEquals(observed, current))
            {
                return;
            }

            current = observed;
        }
    }

    /// <summary>Rebuilds a window from the ring for a start that the writer has not applied yet.</summary>
    /// <param name="start">The posted window start.</param>
    /// <param name="recorded">The newest recorded frame.</param>
    /// <returns>The window holding the kept frames after the start.</returns>
    private NativeViewportFrameWindow Collect(WindowStart start, long recorded)
    {
        var window = new NativeViewportFrameWindow(start.Timestamp, start.AfterFrame + 1);
        for (var index = Math.Max(start.AfterFrame + 1, recorded - _ring.Length + 1); index <= recorded; index++)
        {
            window.Add(in _ring[Slot(index)]);
        }

        return window;
    }

    /// <summary>Maps a 1-based frame index to its ring slot.</summary>
    /// <param name="index">A positive frame index.</param>
    /// <returns>The slot holding that frame while it is among the newest kept.</returns>
    private int Slot(long index)
    {
        return (int)((index - 1) % _ring.Length);
    }

    /// <summary>One posted window start: the frames after <paramref name="AfterFrame" />, timed from the timestamp.</summary>
    /// <param name="AfterFrame">The newest frame the previous window keeps.</param>
    /// <param name="Timestamp">The Stopwatch timestamp at which the window starts.</param>
    private sealed record WindowStart(long AfterFrame, long Timestamp);
}
