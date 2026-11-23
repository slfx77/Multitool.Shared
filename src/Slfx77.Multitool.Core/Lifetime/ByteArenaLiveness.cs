// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Describes exact byte-range ownership without inferring native resource validity or GPU retirement.</summary>
public enum ByteArenaLiveness
{
    /// <summary>The supplied value is default and was never issued by an allocator.</summary>
    Untracked,

    /// <summary>The exact allocation still owns its range.</summary>
    Live,

    /// <summary>The allocation was returned and no live allocation starts at its old block and offset.</summary>
    NotLive,

    /// <summary>A different live allocation now starts at the same block and offset.</summary>
    Recycled
}
