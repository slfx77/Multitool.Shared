// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>How an <see cref="IByteSource" /> reaches an offset, so a viewer can plan its reads.</summary>
public enum ByteSourceAccess
{
    /// <summary>Every offset costs the same: bytes in RAM, a mapped file or a seekable stream.</summary>
    RandomAccess,

    /// <summary>Reads move forward; moving backward reopens the source and skips to the offset.</summary>
    ForwardReplay
}
