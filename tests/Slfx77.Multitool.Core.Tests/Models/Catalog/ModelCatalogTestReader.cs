// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Catalog;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes static source metadata while detecting unexpected source processing or live identity changes.</summary>
internal sealed class ModelCatalogTestReader : IModelSourceReader, IModelSourceFormatMetadataProvider
{
    /// <summary>Retains static fixture metadata without probing or opening a source.</summary>
    /// <param name="formatId">Exact mutable identity used to test registry correspondence.</param>
    /// <param name="metadata">Optional replacement metadata.</param>
    internal ModelCatalogTestReader(string formatId = "fixture.model", ModelSourceFormatMetadata? metadata = null)
    {
        FormatId = formatId;
        Metadata = metadata ?? new ModelSourceFormatMetadata("Fixture model", ["revision 1"], SceneUnits.Unknown,
            "The source does not establish physical units.",
            [
                new ModelStaticAdmissionRule("fixture/revision", "Revision is recognized.",
                    "Retain the source revision.")
            ]);
    }

    /// <summary>Static metadata returned unless a callback supplies a fault.</summary>
    internal ModelSourceFormatMetadata Metadata { get; set; }

    /// <summary>Optional callback introducing cancellation, a missing result or identity mutation.</summary>
    internal Func<ModelSourceFormatMetadata>? OnMetadata { get; set; }

    /// <summary>Number of source recognition calls, which catalog capture must leave at zero.</summary>
    internal int ProbeCalls { get; private set; }

    /// <summary>Number of source parsing calls, which catalog capture must leave at zero.</summary>
    internal int ReadCalls { get; private set; }

    /// <summary>Number of metadata property observations.</summary>
    internal int MetadataCalls { get; private set; }

    /// <summary>Returns the explicitly registered descriptive metadata without touching source data.</summary>
    public ModelSourceFormatMetadata FormatMetadata
    {
        get
        {
            MetadataCalls++;
            return OnMetadata is null ? Metadata : OnMetadata();
        }
    }

    /// <summary>Mutable implementation identity; registries retain the original registration.</summary>
    public string FormatId { get; set; }

    /// <summary>Declared pixel-free inspection capability, independent of metadata availability.</summary>
    public bool SupportsInspectionWithoutPixelDecoding { get; set; } = true;

    /// <summary>Detects forbidden recognition while producing a harmless non-model result.</summary>
    /// <param name="candidate">Unused candidate; the catalog should never create one.</param>
    /// <returns>A non-model result if a caller incorrectly invokes recognition.</returns>
    public ModelProbeResult Probe(ModelSourceCandidate candidate)
    {
        ProbeCalls++;
        return ModelProbeResult.NotAModel;
    }

    /// <summary>Rejects any attempt to parse source data during static catalog generation.</summary>
    /// <param name="item">Unexpected input item.</param>
    /// <param name="context">Unexpected parser context.</param>
    /// <param name="cancellationToken">Unexpected parsing cancellation token.</param>
    /// <returns>No result; static catalog capture cannot parse models.</returns>
    /// <exception cref="InvalidOperationException">Reading is forbidden in this fixture.</exception>
    public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
    {
        ReadCalls++;
        throw new InvalidOperationException("Static catalog capture must not read model data.");
    }
}
