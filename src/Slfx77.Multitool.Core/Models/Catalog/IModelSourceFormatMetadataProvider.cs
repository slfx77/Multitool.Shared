// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Optionally describes a registered reader without opening sources or changing recognition behavior.</summary>
/// <remarks>
///     Metadata is a static declaration of implemented conditions, not evidence that any particular input is
///     supported.
/// </remarks>
public interface IModelSourceFormatMetadataProvider
{
    /// <summary>Gets immutable format, unit-policy and admission descriptions without probing or reading any source.</summary>
    ModelSourceFormatMetadata FormatMetadata { get; }
}
