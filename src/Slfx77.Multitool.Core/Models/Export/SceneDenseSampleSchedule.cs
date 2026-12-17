// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Lists the clip-local times at which a saved animated export is compared with its source, so that both writers
///     sample the same instants and a convention fault at a key cannot fall between samples.
/// </summary>
/// <remarks>
///     <para>
///         The schedule holds every distinct key time of the clip exactly as given (the same Float32 bits, never
///         recomputed), the clip's first time 0 and its last time, and equal steps between each pair of adjacent
///         distinct times: <see cref="StepsPerSpan" /> of them, or <see cref="LowDegreeStepsPerSpan" /> on a span the
///         caller declares low-degree (below). Exact key times matter because a degree-0 source curve changes value at
///         its knot, and Granny holds on (previous, knot] while Blender CONSTANT holds on [knot, next): only a sample
///         at the knot itself shows that difference.
///     </para>
///     <para>
///         Why steps between keys, and how many. Between two adjacent schedule points no channel of either side has a
///         key, so each channel is one polynomial piece there and the difference of a source channel and the saved
///         channel that replaces it is one polynomial of the larger degree d. Sampled at n + 1 equally spaced points
///         of the span, a polynomial of degree d at most exceeds its sampled maximum by a bounded factor: for d = 3 and
///         n = 32 the factor is 1 / (1 - d^2 / n) = 1.39 (lane-c plan, section 3), and for d at most 2 and n = 4 it is
///         the Lebesgue constant of the three points 0, 1/2 and 1, 1.25, since those points are among the five.
///         So a span on which every channel is of degree at most 2 needs <see cref="LowDegreeStepsPerSpan" /> steps
///         for a guarantee at least as strong as the one <see cref="StepsPerSpan" /> gives a cubic span.
///     </para>
///     <para>
///         The condition the low-degree count rests on, which the caller states per channel: the channel is one
///         polynomial of degree at most 2 in its stored components between each pair of its own key times (source
///         keys are its knots; a linear or constant saved curve qualifies, a cubic one does not), and its key times
///         are among the schedule's, so no piece boundary falls inside a span. A channel whose piece boundaries are not
///         given (a B-spline payload that exposes only its ends, a clocked track whose knots are not clip times) or
///         whose pieces are cubic is not low-degree. A span gets the low-degree count only when it lies inside the key
///         range of at least one low-degree channel and inside the key range of no other channel; every other span,
///         including one no channel's keys bracket, gets <see cref="StepsPerSpan" />. The argument is per stored
///         channel: a vertex position composes channels (a rotation through its normalization, a hierarchy through
///         matrix products), which neither count bounds exactly; the low-degree count is meant for spans as short as
///         a sampled lowering's keys (milliseconds), where that composition is close to linear.
///     </para>
///     <para>
///         The low-degree count must not be applied to saved keys whose spans are not sampled at all: a linear saved
///         channel written at the 32 steps of a longer cubic source span is exact at every one of those steps and
///         wrong between them, which only steps between the saved keys show (Media's
///         SavedKeysInsideASourceSpanAreMeasuredBetweenThem). That is why every saved key time is a span point here and
///         keeps steps of its own.
///     </para>
///     <para>
///         The clip runs from 0 (the evaluator samples finite nonnegative clip-local time) to the authored duration
///         when one is given, otherwise to the largest key, otherwise it is the single instant 0. Keys outside that
///         range are never played, so they are left out and counted in <see cref="OmittedKeyCount" />; the clip's
///         boundaries take their place as span ends. Repeated keys and keys in any order are one sorted union. Negative
///         zero is the same instant as zero for every evaluator and is kept as +0, so the schedule has one zero; every
///         other key keeps its bits.
///     </para>
///     <para>
///         Key times must already be clip-local seconds: a clip or track clock maps clip time to channel time, so a
///         caller with clocks passes the clip times at which channel keys fall, not the raw channel times.
///     </para>
///     <para>
///         An intermediate step is computed in binary64 from the two Float32 span ends and rounded once to Float32.
///         A step that rounds onto a neighbour or out of its span is dropped, which keeps the times strictly ascending
///         and distinct; a span narrower than its step count of Float32 spacings therefore holds fewer steps.
///         <see cref="MaximumTimes" /> stays the hard bound whatever the step counts.
///     </para>
/// </remarks>
public sealed class SceneDenseSampleSchedule
{
    /// <summary>The number of equal steps between adjacent distinct times (31 interior samples per span).</summary>
    /// <remarks>
    ///     Between adjacent knots every stored channel is a polynomial of degree at most 3 on both sides (source
    ///     degree at most 2, Blender cubic Bezier, glTF LINEAR or CUBICSPLINE), so an interpolation fault is a hump
    ///     of degree at most 3 across the span, not a spike. By Markov's inequality, sampling degree d at spacing h/N
    ///     bounds the true maximum by the sampled maximum divided by (1 - d^2/N): with d = 3 and N = 32 that factor
    ///     is 1.39 (N = 16 gives 2.29), so a fault reaching 0.5 mm shows at least 0.36 mm in the samples (lane-c
    ///     plan, section 3).
    /// </remarks>
    public const int StepsPerSpan = 32;

    /// <summary>
    ///     The number of equal steps on a span where every channel is of degree at most 2 (three interior samples):
    ///     the midpoint gives a quadratic its 1.25 bound, and the quarter points halve the spacing for the part of a
    ///     position the per-channel argument does not cover.
    /// </summary>
    public const int LowDegreeStepsPerSpan = 4;

    /// <summary>The most times one schedule may hold, counted after the key union and its steps.</summary>
    /// <remarks>
    ///     2^18 times is 8,192 spans of 32 steps, 64 times the 4,097 times a 128-span clip on the 1/32 s frame grid
    ///     needs. Every scheduled time costs a full skinned pose on both sides and, for the Blender check, times x
    ///     vertices x 12 bytes of receipt, so a clip beyond this is refused rather than left to run without limit.
    /// </remarks>
    public const int MaximumTimes = 1 << 18;

    /// <summary>The most input keys, repeats across channels counted, that one schedule reads.</summary>
    /// <remarks>
    ///     Channels of one clip usually share their keys (every bone's rotation, translation and scale on the same
    ///     frames), so the raw count is many times the union and cannot stand in for <see cref="MaximumTimes" />.
    ///     The union is built in one copy of the raw keys, and 2^24 keys bounds that copy at 64 MB, room for 2,048
    ///     channels that each hold the largest key union <see cref="MaximumTimes" /> allows (8,192 keys). A clip
    ///     beyond this is refused before its keys are copied.
    /// </remarks>
    public const int MaximumInputKeys = 1 << 24;

    private readonly float[] _times;

    /// <summary>Builds the schedule from every channel's key times, every span at the full step count.</summary>
    /// <param name="channelKeyTimes">
    ///     The clip-local key times of each channel; only their union matters, so order, repeats and empty channels are
    ///     immaterial.
    /// </param>
    /// <param name="durationSeconds">
    ///     The clip's authored duration (<see cref="SceneAnimation.DurationSeconds" />), or null to end at the largest
    ///     key.
    /// </param>
    /// <exception cref="ArgumentNullException">The channel list or one of its channels is null.</exception>
    /// <exception cref="ArgumentException">A key time or the duration is not finite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The duration is negative.</exception>
    /// <exception cref="NotSupportedException">
    ///     More than <see cref="MaximumInputKeys" /> keys are given, or the schedule would hold more than
    ///     <see cref="MaximumTimes" /> times.
    /// </exception>
    public SceneDenseSampleSchedule(IReadOnlyList<IReadOnlyList<float>> channelKeyTimes, float? durationSeconds)
        : this(channelKeyTimes, null, durationSeconds)
    {
    }

    /// <summary>Builds the schedule, giving spans that only low-degree channels bracket the low-degree count.</summary>
    /// <param name="channelKeyTimes">The clip-local key times of each channel, source and saved alike.</param>
    /// <param name="lowDegree">
    ///     For each channel, whether it meets the low-degree condition of the remarks; null declares none.
    /// </param>
    /// <param name="durationSeconds">The clip's authored duration, or null to end at the largest key.</param>
    /// <exception cref="ArgumentNullException">The channel list or one of its channels is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A key time or the duration is not finite, or the flags do not match the channels.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The duration is negative.</exception>
    /// <exception cref="NotSupportedException">
    ///     More than <see cref="MaximumInputKeys" /> keys are given, or the schedule would hold more than
    ///     <see cref="MaximumTimes" /> times.
    /// </exception>
    public SceneDenseSampleSchedule(IReadOnlyList<IReadOnlyList<float>> channelKeyTimes, IReadOnlyList<bool>? lowDegree,
        float? durationSeconds)
    {
        ArgumentNullException.ThrowIfNull(channelKeyTimes);
        if (lowDegree is not null && lowDegree.Count != channelKeyTimes.Count)
        {
            throw new ArgumentException("One low-degree flag is needed per channel.", nameof(lowDegree));
        }

        if (durationSeconds is { } authored)
        {
            if (!float.IsFinite(authored))
            {
                throw new ArgumentException("The clip duration is not a finite time.", nameof(durationSeconds));
            }

            if (authored < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), authored,
                    "The clip duration is negative.");
            }
        }

        // Count and validate before copying, so an oversized clip is refused without an allocation proportional to it.
        long keyCount = 0;
        var largest = 0f;
        foreach (var channel in channelKeyTimes)
        {
            if (channel is null)
            {
                throw new ArgumentNullException(nameof(channelKeyTimes), "A channel's key-time list is null.");
            }

            keyCount += channel.Count;
            if (keyCount > MaximumInputKeys)
            {
                throw new NotSupportedException(
                    $"The clip has more than {MaximumInputKeys} key times, which exceeds the dense-sampling bound.");
            }

            for (var index = 0; index < channel.Count; index++)
            {
                var time = channel[index];
                if (!float.IsFinite(time))
                {
                    throw new ArgumentException("A key time is not finite.", nameof(channelKeyTimes));
                }

                largest = Math.Max(largest, time);
            }
        }

        var end = durationSeconds ?? largest;
        if (end == 0f)
        {
            // One zero: a duration of negative zero is the clip that ends at its start, stored as +0 like a key.
            end = 0f;
        }

        // Room for every in-range key plus the two clip boundaries.
        var points = new float[keyCount + 2];
        var count = 0;
        var omitted = 0;
        var startIsKey = false;
        var endIsKey = false;
        foreach (var channel in channelKeyTimes)
        {
            for (var index = 0; index < channel.Count; index++)
            {
                var time = channel[index];
                if (time < 0 || time > end)
                {
                    omitted++;
                    continue;
                }

                // Equals treats -0 and +0 as one instant, so normalising keeps one zero without moving any sample.
                var zero = time.Equals(0f);
                startIsKey |= zero;
                endIsKey |= time.Equals(end);
                points[count++] = zero ? 0f : time;
            }
        }

        points[count++] = 0f;
        points[count++] = end;
        Array.Sort(points, 0, count);
        var distinct = 0;
        for (var index = 0; index < count; index++)
        {
            if (distinct == 0 || points[index] > points[distinct - 1])
            {
                points[distinct++] = points[index];
            }
        }

        var spans = distinct - 1;
        var steps = SpanSteps(channelKeyTimes, lowDegree, points, distinct, end);
        long bound = distinct;
        for (var span = 0; span < spans; span++)
        {
            bound += steps[span] - 1;
        }

        if (bound > MaximumTimes)
        {
            throw new NotSupportedException(
                $"The clip needs {bound} sample times, which exceeds the dense-sampling bound of {MaximumTimes}.");
        }

        var times = new float[bound];
        var written = 0;
        for (var point = 0; point < distinct; point++)
        {
            var start = points[point];
            times[written++] = start;
            if (point == spans)
            {
                break;
            }

            var stop = points[point + 1];
            var width = (double)stop - start;
            var divisions = steps[point];
            for (var step = 1; step < divisions; step++)
            {
                var time = (float)(start + width * step / divisions);
                if (time > times[written - 1] && time < stop)
                {
                    times[written++] = time;
                }
            }
        }

        _times = written == times.Length ? times : times[..written];
        EndSeconds = end;
        // A boundary no key supplied is not a key; when the clip is the single instant 0, start and end are one point.
        var boundaries = (startIsKey ? 0 : 1) + (endIsKey || end.Equals(0f) ? 0 : 1);
        DistinctKeyCount = distinct - boundaries;
        OmittedKeyCount = omitted;
        LowDegreeSpanCount = steps.Count(static value => value == LowDegreeStepsPerSpan);
    }

    /// <summary>The ascending, distinct clip-local sample times.</summary>
    public ReadOnlySpan<float> Times => _times;

    /// <summary>The number of scheduled times.</summary>
    public int Count => _times.Length;

    /// <summary>The clip's first time, always 0 because the evaluator samples nonnegative clip-local time.</summary>
    public float StartSeconds => 0f;

    /// <summary>The clip's last time: the authored duration, or the largest key when no duration is given.</summary>
    public float EndSeconds { get; }

    /// <summary>The number of distinct in-range key times, each in <see cref="Times" /> bit for bit.</summary>
    public int DistinctKeyCount { get; }

    /// <summary>The number of input keys (repeats counted) left out for lying before 0 or after the end.</summary>
    public int OmittedKeyCount { get; }

    /// <summary>The number of spans sampled with <see cref="LowDegreeStepsPerSpan" /> steps.</summary>
    public int LowDegreeSpanCount { get; }

    /// <summary>Chooses each span's step count from the key ranges of the low-degree and other channels.</summary>
    /// <param name="channels">The channels' key times.</param>
    /// <param name="lowDegree">Each channel's flag, or null for none.</param>
    /// <param name="points">The distinct sorted span points.</param>
    /// <param name="distinct">The number of points.</param>
    /// <param name="end">The clip's last time.</param>
    /// <returns>One step count per span.</returns>
    private static int[] SpanSteps(IReadOnlyList<IReadOnlyList<float>> channels, IReadOnlyList<bool>? lowDegree,
        float[] points, int distinct, float end)
    {
        var spans = Math.Max(distinct - 1, 0);
        var steps = new int[spans];
        Array.Fill(steps, StepsPerSpan);
        if (lowDegree is null || !lowDegree.Contains(true) || spans == 0)
        {
            return steps;
        }

        // Difference arrays over spans: how many low-degree and how many other channels bracket each span.
        var low = new int[spans + 1];
        var other = new int[spans + 1];
        for (var channel = 0; channel < channels.Count; channel++)
        {
            var keys = channels[channel];
            if (keys.Count < 2)
            {
                continue;
            }

            var first = keys.Min();
            var last = keys.Max();
            // Clamped to the clip, both ends are span points: a kept key, 0 or the end.
            var from = first <= 0 ? 0f : first;
            var to = last >= end ? end : last;
            if (!(to > from))
            {
                continue;
            }

            var begin = Array.BinarySearch(points, 0, distinct, from);
            var stop = Array.BinarySearch(points, 0, distinct, to);
            var counts = lowDegree[channel] ? low : other;
            counts[begin]++;
            counts[stop]--;
        }

        int lows = 0, others = 0;
        for (var span = 0; span < spans; span++)
        {
            lows += low[span];
            others += other[span];
            if (lows > 0 && others == 0)
            {
                steps[span] = LowDegreeStepsPerSpan;
            }
        }

        return steps;
    }
}
