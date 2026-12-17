// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Where a build's ordering table puts a face whose biased depth is negative.</summary>
public enum ScenePs1OrderingNegativeDepth
{
    /// <summary>The nearest entry, 0: the build clamps the biased depth.</summary>
    FirstEntry = 0,

    /// <summary>
    ///     The last (farthest) entry: the build skips the clamp, and an unsigned compare puts the negative depth past every
    ///     entry.
    /// </summary>
    LastEntry = 1
}
