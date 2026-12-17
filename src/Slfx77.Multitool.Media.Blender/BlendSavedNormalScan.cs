// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Holds one sampled clip's normal comparison: the largest angle between a saved corner normal and the normal of
///     its source vertex, with its place, and the counts of compared and skipped corners.
/// </summary>
/// <remarks>
///     <para>
///         Only the running worst case is kept; on equal angles the earliest observation stays the worst. A corner
///         whose source vertex has no direction at the sampled time (a zero or non-finite transported normal) is not
///         compared and is counted. A saved normal that is zero or not finite is compared as 180 degrees, so it can
///         never pass, but it is a measurement, not a refusal.
///     </para>
///     <para>
///         The limit is <see cref="BlendFidelityBounds.AngleMaximumDegrees" />, the normal-direction limit of every
///         Blender and GLB normal row.
///     </para>
/// </remarks>
internal sealed class BlendSavedNormalScan
{
    /// <summary>The largest accepted angle between a saved and a source normal, in degrees.</summary>
    internal const double LimitDegrees = BlendFidelityBounds.AngleMaximumDegrees;

    /// <summary>The number of corners compared over every sampled time of the clip.</summary>
    internal long ComparedCount { get; private set; }

    /// <summary>The number of corners not compared because their source vertex had no direction.</summary>
    internal long UndefinedSourceCount { get; private set; }

    /// <summary>Whether at least one corner was compared.</summary>
    internal bool HasWorst => ComparedCount > 0;

    /// <summary>The largest angle observed, in degrees; zero before the first comparison.</summary>
    internal double WorstDegrees { get; private set; }

    /// <summary>The clip time of the worst corner.</summary>
    internal float WorstTimeSeconds { get; private set; }

    /// <summary>The source workspace instance of the worst corner, or -1.</summary>
    internal int WorstInstanceIndex { get; private set; } = -1;

    /// <summary>The worst corner within its Blender mesh object, or -1.</summary>
    internal int WorstCorner { get; private set; } = -1;

    /// <summary>The source vertex of the worst corner, or -1.</summary>
    internal int WorstVertex { get; private set; } = -1;

    /// <summary>Whether the worst angle exceeds <see cref="LimitDegrees" />.</summary>
    internal bool ExceedsLimit => HasWorst && WorstDegrees > LimitDegrees;

    /// <summary>Records one compared corner.</summary>
    /// <param name="seconds">The clip time.</param>
    /// <param name="instance">The source workspace instance.</param>
    /// <param name="corner">The corner within its Blender mesh object.</param>
    /// <param name="vertex">The corner's source vertex.</param>
    /// <param name="degrees">The finite angle between the saved and the source normal.</param>
    internal void Observe(float seconds, int instance, int corner, int vertex, double degrees)
    {
        if (!HasWorst || degrees > WorstDegrees)
        {
            WorstDegrees = degrees;
            WorstTimeSeconds = seconds;
            WorstInstanceIndex = instance;
            WorstCorner = corner;
            WorstVertex = vertex;
        }

        ComparedCount++;
    }

    /// <summary>Counts one corner whose source vertex had no direction at the sampled time.</summary>
    internal void SkipUndefinedSource()
    {
        UndefinedSourceCount++;
    }

    /// <summary>States the worst place and angle, naming the clip by index and display name.</summary>
    /// <param name="clipIndex">The document's animation index.</param>
    /// <param name="clipName">The clip's display name, bounded in length.</param>
    /// <returns>One sentence without a final period, or an empty string when nothing was compared.</returns>
    internal string Message(int clipIndex, string clipName)
    {
        if (!HasWorst)
        {
            return string.Empty;
        }

        var lead = ExceedsLimit ? "Saved file normals exceed 0.1 degrees" : "Within 0.1 degrees: the worst normal is";
        return string.Format(CultureInfo.InvariantCulture,
            "{0} at instance {1}, Blender corner {2} (source vertex {3}), clip {4} '{5}', t = {6:R} s: {7:R} degrees " +
            "from its source normal", lead, WorstInstanceIndex, WorstCorner, WorstVertex, clipIndex, clipName,
            WorstTimeSeconds, WorstDegrees);
    }
}
