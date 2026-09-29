// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Records one aligned free interval within a stable byte-arena block.</summary>
/// <param name="Offset">Nonnegative byte offset within the block.</param>
/// <param name="Length">Positive length of the available interval.</param>
internal readonly record struct ByteArenaFreeSpan(long Offset, long Length);
