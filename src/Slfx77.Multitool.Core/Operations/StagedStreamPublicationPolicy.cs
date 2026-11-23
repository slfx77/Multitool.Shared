// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Selects how one complete staged export is installed at its caller-planned destination.</summary>
/// <remarks>This is per-operation filesystem policy; it does not change buffering, validation or source ownership.</remarks>
public enum StagedStreamPublicationPolicy
{
    /// <summary>
    ///     Uses replacement for an existing overwritten destination, retaining its metadata; this is the existing
    ///     default.
    /// </summary>
    PreserveDestinationMetadata = 0,

    /// <summary>Uses File.Move with the caller's overwrite value, installing the temporary file's identity and metadata.</summary>
    Move = 1
}
