// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns unchanged numeric Granny controls and their explicit degree-zero, linear or quadratic source policy.</summary>
/// <remarks>
///     Degree zero selects the first strictly later control by default, or the first equal-or-later control when
///     requested explicitly, clamping its index at the end. Degree one holds
///     before the first knot and extrapolates the final pair. Degree two uses the retained Granny quadratic
///     polynomial with an explicit terminal duration. The default policies match <see cref="SceneMatrixCurve" />;
///     format readers remain responsible for qualifying which policy applies to a source revision.
///     Controls are never normalized, hemisphere-adjusted, or replaced with sampled keys. Playback clocks
///     and quaternion normalization, when applicable, belong to the consuming animation channel.
///     Inclusive degree-zero selection preserves Granny 1's measured exact-knot ownership. This numeric contract
///     does not implement its approximate quaternion normalization or resulting nonunit rotation matrices.
/// </remarks>
public sealed class SceneGrannyCurve
{
    /// <summary>The inclusive bound on owned source knots and complete controls.</summary>
    public const int MaximumControlPointCount = 1_048_576;

    private readonly float[] _controlPoints;

    private readonly float[] _times;

    /// <summary>Copies one bounded, finite source curve without changing its knots or scalar bit patterns.</summary>
    /// <param name="degree">The source polynomial degree, from zero through two.</param>
    /// <param name="componentCount">The scalar width of each control, from one through four.</param>
    /// <param name="times">One finite nondecreasing knot per control; signed starts and repeated knots are retained.</param>
    /// <param name="controlPoints">Flattened control-major finite values, with one complete tuple per knot.</param>
    /// <param name="curveDurationSeconds">
    ///     Positive quadratic terminal duration; a singleton needs no terminal interval and may
    ///     use zero. Zero for other degrees.
    /// </param>
    /// <param name="knotSelection">The exact-knot ownership policy; inclusive selection is admitted only for degree zero.</param>
    /// <exception cref="ArgumentNullException">Either source sequence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A degree, dimension, knot, scalar, duration, count or selection value is
    ///     invalid.
    /// </exception>
    /// <exception cref="ArgumentException">The knot order, complete control count or degree/selection combination is invalid.</exception>
    public SceneGrannyCurve(int degree, int componentCount, IEnumerable<float> times,
        IEnumerable<float> controlPoints, float curveDurationSeconds = 0,
        SceneGrannyKnotSelection knotSelection = SceneGrannyKnotSelection.FirstAfter)
    {
        if (degree is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(degree));
        }

        if (componentCount is < 1 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(componentCount));
        }

        if (!Enum.IsDefined(knotSelection))
        {
            throw new ArgumentOutOfRangeException(nameof(knotSelection));
        }

        if (degree != 0 && knotSelection == SceneGrannyKnotSelection.FirstAtOrAfter)
        {
            throw new ArgumentException("Inclusive knot selection is supported only for degree zero.",
                nameof(knotSelection));
        }

        if (!float.IsFinite(curveDurationSeconds) ||
            (degree == 2 ? curveDurationSeconds < 0 : curveDurationSeconds != 0))
        {
            throw new ArgumentOutOfRangeException(nameof(curveDurationSeconds));
        }

        var ownedTimes = CopyValues(times, MaximumControlPointCount, nameof(times));
        if (ownedTimes.Length == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(times), "The curve requires at least one control.");
        }

        if (degree == 2 && ownedTimes.Length > 1 && curveDurationSeconds == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(curveDurationSeconds),
                "A multi-control quadratic requires a positive terminal duration.");
        }

        for (var index = 0; index < ownedTimes.Length; index++)
        {
            if (!float.IsFinite(ownedTimes[index]))
            {
                throw new ArgumentOutOfRangeException(nameof(times), "Source knots must be finite.");
            }

            if (index > 0 && ownedTimes[index] < ownedTimes[index - 1])
            {
                throw new ArgumentException("Source knots must be nondecreasing.", nameof(times));
            }
        }

        var expectedCount = ownedTimes.Length * componentCount;
        var ownedControls = CopyValues(controlPoints, expectedCount, nameof(controlPoints));
        if (ownedControls.Length != expectedCount)
        {
            throw new ArgumentException("Each source knot requires one complete control tuple.", nameof(controlPoints));
        }

        if (Array.Exists(ownedControls, static value => !float.IsFinite(value)))
        {
            throw new ArgumentOutOfRangeException(nameof(controlPoints), "Source controls must be finite.");
        }

        Degree = degree;
        ComponentCount = componentCount;
        CurveDurationSeconds = curveDurationSeconds;
        KnotSelection = knotSelection;
        _times = ownedTimes;
        _controlPoints = ownedControls;
        Times = Array.AsReadOnly(ownedTimes);
        ControlPoints = Array.AsReadOnly(ownedControls);
    }

    /// <summary>The retained source polynomial degree.</summary>
    public int Degree { get; }

    /// <summary>The complete scalar width of each control.</summary>
    public int ComponentCount { get; }

    /// <summary>The count of source controls, which need not correspond to animation frames.</summary>
    public int ControlPointCount => _times.Length;

    /// <summary>Privately owned unchanged source knots, including duplicates and signed starts.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Privately owned unchanged source scalar values in control-major order.</summary>
    public IReadOnlyList<float> ControlPoints { get; }

    /// <summary>
    ///     The quadratic terminal duration, optionally zero for a singleton; zero for other degrees and independent of
    ///     clip playback.
    /// </summary>
    public float CurveDurationSeconds { get; }

    /// <summary>The retained exact-knot ownership policy, independent of playback clocks and component interpretation.</summary>
    public SceneGrannyKnotSelection KnotSelection { get; }

    /// <summary>Samples one finite component vector atomically with logarithmic lookup and bounded stack scratch.</summary>
    /// <param name="seconds">Finite signed source time, without clamping, looping or other clock transformation.</param>
    /// <param name="destination">At least ComponentCount slots; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and before publishing the completed vector.</param>
    /// <exception cref="ArgumentOutOfRangeException">Source time is nonfinite.</exception>
    /// <exception cref="ArgumentException">The destination has fewer slots than the control width.</exception>
    /// <exception cref="ArithmeticException">An extrapolated component cannot be represented by a finite Float32 value.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled; the destination remains unchanged.</exception>
    /// <remarks>Evaluation costs O(log(control count) + component count) time and O(1) auxiliary space.</remarks>
    public void Sample(float seconds, Span<float> destination, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (destination.Length < ComponentCount)
        {
            throw new ArgumentException("The destination is shorter than the curve component domain.",
                nameof(destination));
        }

        Span<float> result = stackalloc float[4];
        if (ControlPointCount == 1)
        {
            CopyControl(0, result);
        }
        else
        {
            var next = FindKnot(seconds);
            var knot = Math.Min(next, ControlPointCount - 1);
            if (Degree == 0)
            {
                CopyControl(knot, result);
            }
            else if (Degree == 2)
            {
                SampleQuadratic(seconds, knot, result);
            }
            else if (next == 0)
            {
                CopyControl(0, result);
            }
            else
            {
                SampleLinear(seconds, knot, result);
            }
        }

        for (var component = 0; component < ComponentCount; component++)
        {
            if (!float.IsFinite(result[component]))
            {
                throw new ArithmeticException("Granny curve extrapolation is not finite.");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        result[..ComponentCount].CopyTo(destination);
    }

    /// <summary>Interpolates or extrapolates the final pair with the same vector primitive as the matrix sampler.</summary>
    /// <param name="seconds">Finite source time.</param>
    /// <param name="upper">A validated next-control index of at least one.</param>
    /// <param name="result">Private four-component scratch; only the declared components are published.</param>
    private void SampleLinear(float seconds, int upper, Span<float> result)
    {
        var lower = upper - 1;
        var interval = (double)_times[upper] - _times[lower];
        if (interval == 0)
        {
            CopyControl(lower, result);
            return;
        }

        var amount = (float)(((double)seconds - _times[lower]) / interval);
        Span<float> first = stackalloc float[4];
        Span<float> second = stackalloc float[4];
        first.Clear();
        second.Clear();
        CopyControl(lower, first);
        CopyControl(upper, second);
        Vector4.Lerp(new Vector4(first), new Vector4(second), amount).CopyTo(result);
    }

    /// <summary>Combines the three active source controls with the matrix sampler's exact weighted arithmetic.</summary>
    /// <param name="seconds">Finite source time.</param>
    /// <param name="knot">First strictly later knot, clamped to the final control.</param>
    /// <param name="result">Private scratch for the completed vector.</param>
    private void SampleQuadratic(float seconds, int knot, Span<float> result)
    {
        var weights = SceneGrannyQuadraticCoefficients.Calculate(_times, seconds, knot, CurveDurationSeconds);
        var earlier = Math.Max(0, knot - 2) * ComponentCount;
        var previous = Math.Max(0, knot - 1) * ComponentCount;
        var current = knot * ComponentCount;
        for (var component = 0; component < ComponentCount; component++)
        {
            result[component] = (float)(weights.Earlier * _controlPoints[earlier + component] +
                                        weights.Previous * _controlPoints[previous + component] +
                                        weights.Current * _controlPoints[current + component]);
        }
    }

    /// <summary>Finds the first qualifying knot under the retained policy without scanning repeated-knot runs.</summary>
    /// <param name="seconds">Finite source time.</param>
    /// <returns>A source control index, or the control count when no knot satisfies the selected boundary rule.</returns>
    private int FindKnot(float seconds)
    {
        var lower = 0;
        var upper = _times.Length;
        var inclusive = KnotSelection == SceneGrannyKnotSelection.FirstAtOrAfter;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            var precedes = inclusive ? _times[middle] < seconds : _times[middle] <= seconds;
            if (precedes)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }

    /// <summary>Copies one complete stored control without normalization or intermediate arithmetic.</summary>
    /// <param name="index">The validated source control index.</param>
    /// <param name="destination">Private scratch with at least ComponentCount slots.</param>
    private void CopyControl(int index, Span<float> destination)
    {
        _controlPoints.AsSpan(index * ComponentCount, ComponentCount).CopyTo(destination);
    }

    /// <summary>Owns a bounded source sequence, rejecting oversized collections before allocation.</summary>
    /// <param name="source">Borrowed knots or flattened control values.</param>
    /// <param name="maximum">Maximum admitted scalar count, derived before enumeration.</param>
    /// <param name="name">Caller-visible argument name used for validation errors.</param>
    /// <returns>An independent scalar array preserving every source bit pattern.</returns>
    private static float[] CopyValues(IEnumerable<float> source, int maximum, string name)
    {
        if (source is null)
        {
            throw new ArgumentNullException(name);
        }

        if (source is ICollection<float> collection)
        {
            if (collection.Count > maximum)
            {
                throw new ArgumentOutOfRangeException(name, "The curve exceeds its source control budget.");
            }

            var result = new float[collection.Count];
            collection.CopyTo(result, 0);
            return result;
        }

        var values = new List<float>();
        foreach (var value in source)
        {
            if (values.Count == maximum)
            {
                throw new ArgumentOutOfRangeException(name, "The curve exceeds its source control budget.");
            }

            values.Add(value);
        }

        return values.ToArray();
    }
}
