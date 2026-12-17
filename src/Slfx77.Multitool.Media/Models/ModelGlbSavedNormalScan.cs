// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Keeps the running worst angle between saved-file vertex normals and their source directions over the sampled
///     clip times of one saved-pose check, with the place where it occurred.
/// </summary>
/// <remarks>
///     <para>
///         Only maxima and counts are kept, so the memory is constant. A vertex whose source direction is zero or not
///         finite at a sampled time has no direction to compare: it is counted as undefined and not compared. A saved
///         normal that is zero or not finite where the source is defined counts as 180 degrees, the largest angle, so a
///         file that loses a defined direction is Degraded rather than refused or passed.
///     </para>
///     <para>
///         The alternative angle is the same comparison with the saved normal transported by the inverse transpose of
///         each vertex's blended joint matrix, the rule of Shared's CPU normal evaluator. It is stated beside the
///         measurement and decides nothing.
///     </para>
/// </remarks>
internal sealed class ModelGlbSavedNormalScan
{
    /// <summary>Starts an empty scan.</summary>
    /// <param name="limitDegrees">The finite nonnegative angular limit, in degrees.</param>
    /// <exception cref="ArgumentOutOfRangeException">The limit is negative or not finite.</exception>
    internal ModelGlbSavedNormalScan(double limitDegrees)
    {
        if (!double.IsFinite(limitDegrees) || limitDegrees < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limitDegrees));
        }

        LimitDegrees = limitDegrees;
    }

    /// <summary>The angular limit, in degrees.</summary>
    internal double LimitDegrees { get; }

    /// <summary>The number of vertex normals compared, over all sampled times and draws.</summary>
    internal long PairCount { get; private set; }

    /// <summary>
    ///     The number of vertex samples not compared because the source direction was zero or not finite.
    /// </summary>
    internal long UndefinedSourceCount { get; private set; }

    /// <summary>Whether at least one normal was compared.</summary>
    internal bool HasWorst => PairCount != 0;

    /// <summary>The largest compared angle, in degrees.</summary>
    internal double WorstDegrees { get; private set; }

    /// <summary>The source clip of the largest angle, or -1 before a comparison.</summary>
    internal int WorstClipIndex { get; private set; } = -1;

    /// <summary>The clip time of the largest angle.</summary>
    internal float WorstTimeSeconds { get; private set; }

    /// <summary>The source pose instance of the largest angle, or -1 before a comparison.</summary>
    internal int WorstInstanceIndex { get; private set; } = -1;

    /// <summary>The vertex of the largest angle, or -1 before a comparison.</summary>
    internal int WorstVertexIndex { get; private set; } = -1;

    /// <summary>
    ///     The largest angle with the saved normal transported by the inverse of the blended joint matrix.
    /// </summary>
    internal double AlternativeWorstDegrees { get; private set; }

    /// <summary>Whether the largest angle exceeds the limit.</summary>
    internal bool ExceedsLimit => WorstDegrees > LimitDegrees;

    /// <summary>Records one compared vertex normal.</summary>
    /// <param name="clipIndex">The source clip.</param>
    /// <param name="timeSeconds">The sampled clip time.</param>
    /// <param name="instanceIndex">The source pose instance.</param>
    /// <param name="vertexIndex">The vertex in the source primitive.</param>
    /// <param name="degrees">The angle under the measured reader rule, in degrees.</param>
    /// <param name="alternativeDegrees">The angle under the blended-inverse rule, in degrees.</param>
    /// <exception cref="ArgumentOutOfRangeException">An angle is negative or not finite.</exception>
    internal void Observe(int clipIndex, float timeSeconds, int instanceIndex, int vertexIndex, double degrees,
        double alternativeDegrees)
    {
        if (!double.IsFinite(degrees) || degrees < 0 || !double.IsFinite(alternativeDegrees) ||
            alternativeDegrees < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(degrees), "A compared angle is finite and nonnegative.");
        }

        PairCount++;
        AlternativeWorstDegrees = Math.Max(AlternativeWorstDegrees, alternativeDegrees);
        if (PairCount != 1 && degrees <= WorstDegrees)
        {
            return;
        }

        WorstDegrees = degrees;
        WorstClipIndex = clipIndex;
        WorstTimeSeconds = timeSeconds;
        WorstInstanceIndex = instanceIndex;
        WorstVertexIndex = vertexIndex;
    }

    /// <summary>Counts one vertex sample whose source direction is zero or not finite.</summary>
    internal void SkipUndefinedSource()
    {
        UndefinedSourceCount++;
    }

    /// <summary>States a miss with its measured place.</summary>
    /// <param name="clipName">The display name of a source clip index.</param>
    /// <returns>One sentence without a final full stop.</returns>
    /// <exception cref="InvalidOperationException">The largest angle does not exceed the limit.</exception>
    internal string ExceedanceMessage(Func<int, string> clipName)
    {
        ArgumentNullException.ThrowIfNull(clipName);
        if (!ExceedsLimit)
        {
            throw new InvalidOperationException("The normal scan has no angle above its limit to describe.");
        }

        return string.Format(CultureInfo.InvariantCulture,
            "Saved file normals exceed {0:R} degrees at instance {1}, vertex {2}, clip {3} '{4}', t = {5:R} s: " +
            "{6:0.######} degrees", LimitDegrees, WorstInstanceIndex, WorstVertexIndex, WorstClipIndex,
            clipName(WorstClipIndex), WorstTimeSeconds, WorstDegrees);
    }
}
