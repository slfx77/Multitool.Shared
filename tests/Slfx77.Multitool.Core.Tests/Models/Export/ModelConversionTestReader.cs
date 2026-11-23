using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Reads a real borrowed stream and produces independently classified model evidence for operation checks.</summary>
internal sealed class ModelConversionTestReader : IModelSourceReader
{
    private readonly ModelOutputTestReader _probe = new();

    /// <summary>The ordered exact item/context pairs dispatched for full reading.</summary>
    internal List<(ModelSourceItem Item, ModelReadContext Context)> Reads { get; } = [];

    /// <summary>A callback that asserts ownership, substitutes model results or introduces an item-specific failure.</summary>
    internal Func<ModelSourceItem, ModelReadContext, CancellationToken, ModelReadResult>? OnRead { get; set; }

    /// <summary>The same stable content identity used by the probe fixture.</summary>
    public string FormatId => _probe.FormatId;

    /// <summary>Whether this fixture admits full inspection without image pixel decoding.</summary>
    public bool SupportsInspectionWithoutPixelDecoding { get; set; }

    /// <summary>Recognizes only the fixture's supported and unsupported signatures.</summary>
    public ModelProbeResult Probe(ModelSourceCandidate candidate)
    {
        return _probe.Probe(candidate);
    }

    /// <summary>Records the exact borrowed context and invokes the configured full reader.</summary>
    public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
    {
        Reads.Add((item, context));
        return OnRead is null ? ReadModel(item, context, cancellationToken) : OnRead(item, context, cancellationToken);
    }

    /// <summary>Consumes the supported signature while leaving the stream open and retaining a complete independent census.</summary>
    internal static ModelReadResult ReadModel(ModelSourceItem item, ModelReadContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Span<byte> signature = stackalloc byte[4];
        context.Input.ReadExactly(signature);
        if (!signature.SequenceEqual("MDL1"u8))
        {
            throw new InvalidDataException("The fixture's full-read signature changed.");
        }

        var document = new ModelDocument("fixture.model", item.Reference.Path, [new SceneDefinition("root", [])], [],
            [],
            sourceIdentity: item.Reference.OccurrenceId);
        var coverage = new ModelSourceCoverage(item.Reference, "Independent header table: all three declared blocks.",
            [
                new ModelSourceElement("block:0", "Node"), new ModelSourceElement("block:1", "OpaqueExtension"),
                new ModelSourceElement("block:2", "UnusableRecord")
            ],
            [
                new ModelSourceClassification("block:0", ModelSourceCoverageKind.Typed),
                new ModelSourceClassification("block:1", ModelSourceCoverageKind.NativeOnly,
                    "Opaque extension retained verbatim."),
                new ModelSourceClassification("block:2", ModelSourceCoverageKind.Dropped,
                    "The source record is malformed.")
            ], cancellationToken);
        return new ModelReadResult(document, coverage);
    }
}
