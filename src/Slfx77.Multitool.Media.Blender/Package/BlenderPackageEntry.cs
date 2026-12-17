// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One planned archive entry: its path and the deferred write of its bytes from already owned document buffers.</summary>
/// <param name="Path">The archive entry path.</param>
/// <param name="Write">
///     Writes the entry's bytes to a borrowed stream; it neither closes the stream nor allocates a second
///     copy.
/// </param>
/// <param name="SourceDocument">The optional original source snapshot owner, used only for lossless fallback counting.</param>
/// <param name="EndsPrimitive">Whether this is the last stream of one primitive, for progress reporting.</param>
internal sealed record BlenderPackageEntry(
    string Path,
    Func<Stream, CancellationToken, ValueTask> Write,
    bool EndsPrimitive,
    ModelDocument? SourceDocument = null);
