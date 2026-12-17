// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Defines how an authored animation clock maps time into its finite source interval.</summary>
public enum SceneAnimationCycle
{
    /// <summary>Repeats the interval, including its start and excluding its stop.</summary>
    Loop = 0,

    /// <summary>Alternates forward and backward traversal, including both turnaround endpoints.</summary>
    Reverse = 1,

    /// <summary>Holds the nearest endpoint outside the interval.</summary>
    Clamp = 2
}
