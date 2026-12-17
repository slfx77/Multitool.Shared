// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Optionally describes a registered writer's conditional admission without planning a document.</summary>
public interface IModelWriterFormatMetadataProvider
{
    /// <summary>Gets immutable static descriptions without preflight, dependency discovery or source preparation.</summary>
    ModelWriterFormatMetadata FormatMetadata { get; }
}
