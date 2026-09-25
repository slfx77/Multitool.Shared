// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

#pragma warning disable S1244 // Boundaries are compared exactly because each is produced by the same closed-form expression on both sides; a tolerance would merge distinct pieces or miss a zero-length interval.

/// <summary>Enumerates the exact affine pieces of <see cref="SceneAnimationClock.Map"/> and of its clip-then-track composition.</summary>
/// <remarks>Each clock maps its input piecewise affinely: slope +f inside a Clamp interval and zero outside it; slope +f
/// between Loop wraps, where the position jumps back to the start; slope +f and -f alternating at Reverse turnarounds.
/// Breakpoints are solved in closed form from frequency, phase, start and stop, so a long window is not stepped
/// through and positions reached at a boundary carry the clock's exact start or stop. The enumeration mirrors
/// <see cref="SceneAnimationClock.Map"/>, including its start-anchored Reverse and its positive-modulo Loop; the tests
/// compare the two directly. At a descending Loop wrap the engine's instant belongs to the ending cycle, while these
/// pieces give it to the next one; that single instant is within the output key-time bound.</remarks>
internal static class ModelGltfClockMap
{
    /// <summary>The refusal reason when a window needs more pieces or keys than the derived-key budget allows.</summary>
    internal const string BudgetMessage = "The clock window needs more output keys than the derived-key budget allows.";

    /// <summary>Whether the clock repeats its interval for ever: a nondegenerate Loop or Reverse with nonzero frequency.</summary>
    /// <param name="clock">The source clock.</param>
    /// <returns>True for a repeating cycle; Clamp, zero-length intervals and zero frequency hold instead.</returns>
    internal static bool Repeats(SceneAnimationClock clock) =>
        clock.Cycle != SceneAnimationCycle.Clamp && clock.StopSeconds > clock.StartSeconds && clock.Frequency != 0;

    /// <summary>The output time after which a clock started at input zero either holds or repeats.</summary>
    /// <param name="clock">The source clock.</param>
    /// <returns>For Clamp, when the input reaches the far endpoint (zero if it starts there); for Loop, one interval;
    /// for Reverse, one interval out and back; zero for a zero-length interval or zero frequency.</returns>
    internal static double Extent(SceneAnimationClock clock)
    {
        double frequency = clock.Frequency, phase = clock.PhaseSeconds, start = clock.StartSeconds, stop = clock.StopSeconds;
        var length = stop - start;
        if (length == 0 || frequency == 0) return 0;
        if (clock.Cycle == SceneAnimationCycle.Clamp)
            return Math.Max(0, ((frequency > 0 ? stop : start) - phase) / frequency);
        return (clock.Cycle == SceneAnimationCycle.Loop ? length : 2 * length) / Math.Abs(frequency);
    }

    /// <summary>Enumerates the source time of one track over the output window, applying the clip clock first.</summary>
    /// <param name="clip">The optional clip clock; null is the identity.</param>
    /// <param name="track">The optional track clock applied to the clip clock's output; null is the identity.</param>
    /// <param name="window">The finite nonnegative output window in seconds.</param>
    /// <param name="maximumPieces">The refusal limit on the number of pieces.</param>
    /// <param name="token">Cancels long enumerations.</param>
    /// <returns>Contiguous pieces covering [0, window] in increasing output time.</returns>
    /// <exception cref="NotSupportedException">The window would need more than <paramref name="maximumPieces"/> pieces.</exception>
    internal static List<ModelGltfClockPiece> Enumerate(SceneAnimationClock? clip, SceneAnimationClock? track, double window,
        int maximumPieces, CancellationToken token)
    {
        if (!double.IsFinite(window) || window < 0) throw new NotSupportedException("The clock output window is not a finite nonnegative time.");
        var outer = new List<ModelGltfClockPiece>();
        if (clip is null) outer.Add(new(0, window, 0, window, 1));
        else Append(clip, 0, window, 0, 1, outer, maximumPieces, token);
        if (track is null) return outer;
        var result = new List<ModelGltfClockPiece>();
        foreach (var piece in outer)
        {
            token.ThrowIfCancellationRequested();
            Append(track, piece.OutputStart, piece.OutputStop, piece.SourceStart, piece.Slope, result, maximumPieces, token);
        }
        return result;
    }

    /// <summary>Returns the position <see cref="SceneAnimationClock.Map"/> gives for an already scaled and shifted input.</summary>
    /// <param name="clock">The source clock.</param>
    /// <param name="local">Frequency times input plus phase, in double.</param>
    /// <returns>The source time in double, without the final Float32 rounding of <see cref="SceneAnimationClock.Map"/>.</returns>
    internal static double Position(SceneAnimationClock clock, double local)
    {
        double start = clock.StartSeconds, stop = clock.StopSeconds;
        var length = stop - start;
        if (length == 0) return start;
        if (clock.Cycle == SceneAnimationCycle.Clamp) return Math.Clamp(local, start, stop);
        if (clock.Cycle == SceneAnimationCycle.Loop) return Math.Min(start + PositiveModulo(local - start, length), stop);
        var offset = PositiveModulo(local - start, 2 * length);
        return offset <= length ? start + offset : stop - (offset - length);
    }

    /// <summary>Appends the pieces of one clock whose input moves affinely over an output interval.</summary>
    /// <param name="clock">The clock to apply.</param>
    /// <param name="start">The output start.</param>
    /// <param name="stop">The output stop, at least the start.</param>
    /// <param name="input">The clock input at the output start.</param>
    /// <param name="inputSlope">Clock input seconds per output second.</param>
    /// <param name="output">Receives pieces in increasing output time.</param>
    /// <param name="maximumPieces">The refusal limit on the total piece count.</param>
    /// <param name="token">Cancels long enumerations.</param>
    private static void Append(SceneAnimationClock clock, double start, double stop, double input, double inputSlope,
        List<ModelGltfClockPiece> output, int maximumPieces, CancellationToken token)
    {
        double lower = clock.StartSeconds, upper = clock.StopSeconds;
        var length = upper - lower;
        var local = (double)clock.Frequency * input + clock.PhaseSeconds;
        var rate = clock.Frequency * inputSlope;
        if (!(stop > start) || length == 0 || rate == 0)
        {
            var held = Position(clock, local);
            Add(output, new(start, stop, held, held, 0), maximumPieces);
            return;
        }
        if (clock.Cycle == SceneAnimationCycle.Clamp) AppendClamp(start, stop, local, rate, lower, upper, output, maximumPieces);
        else if (clock.Cycle == SceneAnimationCycle.Loop) AppendLoop(start, stop, local, rate, lower, upper, output, maximumPieces, token);
        else AppendReverse(start, stop, local, rate, lower, upper, output, maximumPieces, token);
    }

    /// <summary>Holds the near endpoint, follows the input inside the interval, then holds the far endpoint.</summary>
    private static void AppendClamp(double start, double stop, double local, double rate, double lower, double upper,
        List<ModelGltfClockPiece> output, int maximumPieces)
    {
        var near = rate > 0 ? lower : upper;
        var far = rate > 0 ? upper : lower;
        var enter = start + (near - local) / rate;
        var leave = start + (far - local) / rate;
        var cursor = start;
        var entered = false;
        if (enter > start)
        {
            cursor = Math.Min(enter, stop);
            Add(output, new(start, cursor, near, near, 0), maximumPieces);
            if (!(cursor < stop)) return;
            entered = true;
        }
        if (leave > cursor)
        {
            var end = Math.Min(leave, stop);
            var reached = end == leave;
            var from = entered ? near : Math.Clamp(local + rate * (cursor - start), lower, upper);
            var to = reached ? far : Math.Clamp(local + rate * (end - start), lower, upper);
            Add(output, new(cursor, end, from, to, rate), maximumPieces);
            cursor = end;
        }
        if (cursor < stop) Add(output, new(cursor, stop, far, far, 0), maximumPieces);
    }

    /// <summary>Follows the input between wraps; each wrap restarts at the interval start (or its stop when descending).</summary>
    private static void AppendLoop(double start, double stop, double local, double rate, double lower, double upper,
        List<ModelGltfClockPiece> output, int maximumPieces, CancellationToken token)
    {
        var length = upper - lower;
        var period = length / Math.Abs(rate);
        var offset = PositiveModulo(local - lower, length);
        // Rising: the next wrap is (length - offset) away. Falling: the right limit at an exact wrap is the stop.
        var above = rate > 0 ? offset : offset == 0 ? length : offset;
        var first = start + (rate > 0 ? length - above : above) / Math.Abs(rate);
        Reserve(output, start, stop, first, period, maximumPieces);
        var from = lower + above;
        var end = Math.Min(first, stop);
        Add(output, new(start, end, from, end == first ? (rate > 0 ? upper : lower) : from + rate * (end - start), rate), maximumPieces);
        for (long cycle = 0; ; cycle++)
        {
            if ((cycle & 1023) == 0) token.ThrowIfCancellationRequested();
            var wrap = first + cycle * period;
            if (!(wrap < stop)) break;
            var next = first + (cycle + 1) * period;
            end = Math.Min(next, stop);
            var restart = rate > 0 ? lower : upper;
            Add(output, new(wrap, end, restart, end == next ? (rate > 0 ? upper : lower) : restart + rate * (end - wrap), rate), maximumPieces);
        }
    }

    /// <summary>Follows the input out and back, turning at each endpoint without a discontinuity.</summary>
    private static void AppendReverse(double start, double stop, double local, double rate, double lower, double upper,
        List<ModelGltfClockPiece> output, int maximumPieces, CancellationToken token)
    {
        var length = upper - lower;
        var speed = Math.Abs(rate);
        var half = length / speed;
        var offset = PositiveModulo(local - lower, 2 * length);
        bool rising;
        double from, toTurn;
        if (rate > 0)
        {
            rising = offset < length;
            from = rising ? lower + offset : upper - (offset - length);
            toTurn = (rising ? length - offset : 2 * length - offset) / speed;
        }
        else
        {
            // Falling offsets approach an exact multiple of two intervals from above.
            var right = offset == 0 ? 2 * length : offset;
            rising = right > length;
            from = rising ? upper - (right - length) : lower + right;
            toTurn = (rising ? right - length : right) / speed;
        }
        var first = start + toTurn;
        Reserve(output, start, stop, first, half, maximumPieces);
        var end = Math.Min(first, stop);
        var slope = rising ? speed : -speed;
        Add(output, new(start, end, from, end == first ? (rising ? upper : lower) : from + slope * (end - start), slope), maximumPieces);
        for (long turn = 0; ; turn++)
        {
            if ((turn & 1023) == 0) token.ThrowIfCancellationRequested();
            var at = first + turn * half;
            if (!(at < stop)) break;
            rising = !rising;
            var next = first + (turn + 1) * half;
            end = Math.Min(next, stop);
            slope = rising ? speed : -speed;
            var restart = rising ? lower : upper;
            Add(output, new(at, end, restart, end == next ? (rising ? upper : lower) : restart + slope * (end - at), slope), maximumPieces);
        }
    }

    /// <summary>Refuses a repeating enumeration whose piece count would exceed the limit, before any piece is added.</summary>
    private static void Reserve(List<ModelGltfClockPiece> output, double start, double stop, double first, double step,
        int maximumPieces)
    {
        var count = first >= stop ? 1d : 2 + Math.Floor((stop - first) / step);
        if (!double.IsFinite(count) || count > maximumPieces - output.Count)
            throw new NotSupportedException(BudgetMessage);
    }

    /// <summary>Appends one piece, refusing output past the limit.</summary>
    private static void Add(List<ModelGltfClockPiece> output, ModelGltfClockPiece piece, int maximumPieces)
    {
        if (output.Count >= maximumPieces)
            throw new NotSupportedException(BudgetMessage);
        output.Add(piece);
    }

    /// <summary>Returns a remainder in [0, modulus) for a finite value and a positive finite modulus.</summary>
    private static double PositiveModulo(double value, double modulus)
    {
        var remainder = value % modulus;
        if (remainder < 0) remainder += modulus;
        return remainder >= modulus ? 0 : remainder;
    }
}
#pragma warning restore S1244
