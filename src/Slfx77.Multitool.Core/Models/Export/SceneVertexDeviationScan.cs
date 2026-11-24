// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Keeps the largest distance between source and saved vertex positions over every sampled time and clip, with
///     where it occurred, so that a saved export is reported on one measured worst case.
/// </summary>
/// <remarks>
///     <para>
///         Feed one time at a time with the source positions (from
///         <see cref="ScenePoseWorkspace.GetWorldPositions" />) and the candidate positions read back from the saved
///         file, in the same vertex order. Distances are computed in binary64 from the Float32 components, so they do
///         not overflow and the comparison is not limited by Float32 rounding of the difference. Positions are in the
///         unit the caller samples in; the writers sample in metres.
///     </para>
///     <para>
///         The scan separates two results. A failure to measure is a scan that compared no vertex, or one that saw a
///         non-finite position on either side; <see cref="ThrowIfUnmeasured" /> refuses it, because no distance
///         exists to report. A miss is a measured distance above the limit (<see cref="ExceedsLimit" />); its place
///         is kept, so a caller can publish the file as degraded with <see cref="ExceedanceMessage" />, or refuse it
///         with <see cref="ThrowIfFailed" />.
///     </para>
///     <para>
///         A non-finite component is not a distance, so it never takes part in the maximum, and the first one seen is
///         kept with its place and side. Because no NaN ever enters a comparison, NaN ordering cannot make a sample
///         win or lose. On equal distances the earliest sample is kept, so the reported place depends on nothing but
///         feeding order.
///     </para>
///     <para>Observing allocates nothing; only the message and refusal members format text.</para>
/// </remarks>
public sealed class SceneVertexDeviationScan
{
    /// <summary>Creates an empty scan with the largest distance a saved vertex may be from its source.</summary>
    /// <param name="limit">The acceptance limit in the positions' unit, for example 0.0005 m times the scale.</param>
    /// <param name="unitsPerMetre">
    ///     How many of the positions' units make one metre (the export scale), used only to state distances in
    ///     millimetres in a refusal. 1 when the positions are in metres.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The limit is negative or not finite, or the scale is not a finite positive number.
    /// </exception>
    public SceneVertexDeviationScan(double limit, double unitsPerMetre = 1)
    {
        if (!double.IsFinite(limit) || limit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "The limit must be finite and nonnegative.");
        }

        if (!double.IsFinite(unitsPerMetre) || unitsPerMetre <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(unitsPerMetre), unitsPerMetre, "The scale must be finite and positive.");
        }

        Limit = limit;
        UnitsPerMetre = unitsPerMetre;
    }

    /// <summary>The acceptance limit: a finite distance above it fails the scan.</summary>
    public double Limit { get; }

    /// <summary>The positions' units in one metre, for stating distances in millimetres.</summary>
    public double UnitsPerMetre { get; }

    /// <summary>The number of vertex pairs compared so far, including non-finite ones.</summary>
    public long PairCount { get; private set; }

    /// <summary>Whether at least one finite pair has been compared, so the worst-case place is meaningful.</summary>
    public bool HasWorst { get; private set; }

    /// <summary>The largest finite distance seen, 0 before any finite pair.</summary>
    public double WorstDistance { get; private set; }

    /// <summary>The clip index (the document's animation index) of the largest distance, or -1 before any.</summary>
    public int WorstClipIndex { get; private set; } = -1;

    /// <summary>The clip-local time in seconds of the largest distance.</summary>
    public float WorstTimeSeconds { get; private set; }

    /// <summary>The mesh instance whose positions held the largest distance, or -1 before any.</summary>
    public int WorstInstanceIndex { get; private set; } = -1;

    /// <summary>The vertex index within that instance's positions, or -1 before any.</summary>
    public int WorstVertexIndex { get; private set; } = -1;

    /// <summary>Whether any compared position had a non-finite component on either side.</summary>
    public bool HasNonFinite { get; private set; }

    /// <summary>Whether the first non-finite position was on the candidate side (false: the source side).</summary>
    public bool NonFiniteInCandidate { get; private set; }

    /// <summary>The clip index of the first non-finite position, or -1 when there is none.</summary>
    public int NonFiniteClipIndex { get; private set; } = -1;

    /// <summary>The clip-local time in seconds of the first non-finite position.</summary>
    public float NonFiniteTimeSeconds { get; private set; }

    /// <summary>The mesh instance of the first non-finite position, or -1 when there is none.</summary>
    public int NonFiniteInstanceIndex { get; private set; } = -1;

    /// <summary>The vertex index of the first non-finite position, or -1 when there is none.</summary>
    public int NonFiniteVertexIndex { get; private set; } = -1;

    /// <summary>
    ///     Whether a measured distance is above the limit. A miss keeps its place in the worst-case properties, and
    ///     it is reportable: it is not a failure to measure.
    /// </summary>
    public bool ExceedsLimit => WorstDistance > Limit;

    /// <summary>
    ///     Whether the scan saw a non-finite position or a distance over the limit. A scan that compared nothing has
    ///     not failed by this test and is still no evidence: <see cref="ThrowIfUnmeasured" /> refuses it.
    /// </summary>
    public bool Failed => HasNonFinite || ExceedsLimit;

    /// <summary>Compares one instance's source and candidate positions at one time of one clip.</summary>
    /// <param name="clipIndex">The document's animation index; display names may repeat, indices do not.</param>
    /// <param name="timeSeconds">The clip-local time both sides were sampled at.</param>
    /// <param name="instanceIndex">The mesh instance the positions belong to, as passed to GetWorldPositions.</param>
    /// <param name="source">The source world positions.</param>
    /// <param name="candidate">The positions read back from the saved file, in the same vertex order.</param>
    /// <returns>
    ///     True when every pair of this call is finite and within <see cref="Limit" />; false when this call found a
    ///     non-finite position or a distance above the limit. <see cref="Failed" /> reports the whole scan.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The clip or instance index is negative.</exception>
    /// <exception cref="ArgumentException">The time is not finite, or the two spans differ in length.</exception>
    public bool Observe(int clipIndex, float timeSeconds, int instanceIndex, ReadOnlySpan<Vector3> source,
        ReadOnlySpan<Vector3> candidate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(instanceIndex);
        if (!float.IsFinite(timeSeconds))
        {
            throw new ArgumentException("The sample time is not finite.", nameof(timeSeconds));
        }

        if (source.Length != candidate.Length)
        {
            throw new ArgumentException(
                "The source and candidate position spans must have the same length.", nameof(candidate));
        }

        var within = true;
        for (var vertex = 0; vertex < source.Length; vertex++)
        {
            var from = source[vertex];
            var to = candidate[vertex];
            var sourceFinite = IsFinite(from);
            if (!sourceFinite || !IsFinite(to))
            {
                within = false;
                if (!HasNonFinite)
                {
                    HasNonFinite = true;
                    NonFiniteInCandidate = sourceFinite;
                    NonFiniteClipIndex = clipIndex;
                    NonFiniteTimeSeconds = timeSeconds;
                    NonFiniteInstanceIndex = instanceIndex;
                    NonFiniteVertexIndex = vertex;
                }

                continue;
            }

            var x = (double)to.X - from.X;
            var y = (double)to.Y - from.Y;
            var z = (double)to.Z - from.Z;
            var distance = Math.Sqrt(x * x + y * y + z * z);
            if (distance > Limit)
            {
                within = false;
            }

            // Strictly greater keeps the earliest of equal distances; the first finite pair is always recorded.
            if (!HasWorst || distance > WorstDistance)
            {
                HasWorst = true;
                WorstDistance = distance;
                WorstClipIndex = clipIndex;
                WorstTimeSeconds = timeSeconds;
                WorstInstanceIndex = instanceIndex;
                WorstVertexIndex = vertex;
            }
        }

        PairCount += source.Length;
        return within;
    }

    /// <summary>
    ///     Refuses a scan that did not measure the file: one that compared no vertex at all, or one that saw a
    ///     non-finite position on either side. A distance over the limit is a measurement and is not refused here.
    /// </summary>
    /// <param name="clipName">Optional display name for the reported clip index, used only in the message.</param>
    /// <exception cref="InvalidOperationException">
    ///     No vertex pair was compared, or a non-finite position was seen, naming its side and place.
    /// </exception>
    public void ThrowIfUnmeasured(Func<int, string>? clipName = null)
    {
        if (PairCount == 0)
        {
            throw new InvalidOperationException(
                "No vertex of the saved file was compared with its source, so the file is not accepted.");
        }

        if (HasNonFinite)
        {
            var side = NonFiniteInCandidate ? "saved file" : "source";
            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                "The {0} has a non-finite position at instance {1}, vertex {2}, clip {3}, t = {4} s.", side,
                NonFiniteInstanceIndex, NonFiniteVertexIndex, Clip(NonFiniteClipIndex, clipName),
                NonFiniteTimeSeconds));
        }
    }

    /// <summary>
    ///     States a miss with its measured place: the limit and the worst distance in millimetres, and the instance,
    ///     vertex, clip and time where it occurred.
    /// </summary>
    /// <param name="clipName">Optional display name for the reported clip index, used only in the message.</param>
    /// <returns>One sentence without a final full stop, so a caller can add the file's own context.</returns>
    /// <exception cref="InvalidOperationException">The worst distance does not exceed the limit.</exception>
    public string ExceedanceMessage(Func<int, string>? clipName = null)
    {
        if (!ExceedsLimit)
        {
            throw new InvalidOperationException("The scan has no distance above its limit to describe.");
        }

        return string.Format(CultureInfo.InvariantCulture,
            "Saved file exceeds {0:0.######} mm at instance {1}, vertex {2}, clip {3}, t = {4} s: {5:0.#########} mm",
            Limit / UnitsPerMetre * 1000, WorstInstanceIndex, WorstVertexIndex, Clip(WorstClipIndex, clipName),
            WorstTimeSeconds, WorstDistance / UnitsPerMetre * 1000);
    }

    /// <summary>
    ///     Refuses a scan that did not measure the file, and also a miss, for a caller that publishes nothing above
    ///     the limit.
    /// </summary>
    /// <param name="clipName">Optional display name for the reported clip index, used only in the message.</param>
    /// <exception cref="InvalidOperationException">
    ///     No vertex pair was compared, a non-finite position was seen, or the worst distance exceeds the limit.
    ///     Distances are stated in millimetres through <see cref="UnitsPerMetre" />.
    /// </exception>
    public void ThrowIfFailed(Func<int, string>? clipName = null)
    {
        ThrowIfUnmeasured(clipName);
        if (ExceedsLimit)
        {
            throw new InvalidOperationException(ExceedanceMessage(clipName));
        }
    }

    /// <summary>Names a clip by index, adding its display name when the caller supplies one.</summary>
    private static string Clip(int clipIndex, Func<int, string>? clipName)
    {
        return clipName is null
            ? clipIndex.ToString(CultureInfo.InvariantCulture)
            : string.Format(CultureInfo.InvariantCulture, "{0} '{1}'", clipIndex, clipName(clipIndex));
    }

    /// <summary>Whether all three components are finite.</summary>
    private static bool IsFinite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
