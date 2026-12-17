// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Recognizes four bytes and reads one real triangle through the published source-reader boundary.</summary>
internal sealed class ModelPackageTestReader : IModelSourceReader
{
    /// <summary>The bounded recognition count.</summary>
    internal int ProbeCalls { get; private set; }

    /// <summary>The exact full-read calls retained for ownership assertions.</summary>
    internal List<(ModelSourceItem Item, ModelReadContext Context)> Reads { get; } = [];

    /// <summary>An optional assertion or failure at the beginning of the full read.</summary>
    internal Action<ModelSourceItem, ModelReadContext, CancellationToken>? OnRead { get; set; }

    /// <summary>The explicit namespaced identity of this synthetic source adapter.</summary>
    public string FormatId => "fixture.nif";

    /// <summary>Recognizes supported or unsupported content independently of the input suffix.</summary>
    public ModelProbeResult Probe(ModelSourceCandidate candidate)
    {
        ProbeCalls++;
        if (candidate.Content.StartsWith("MDL1"u8))
        {
            return new ModelProbeResult(ModelProbeKind.Supported, ModelProbeConfidence.Confirmed,
                new ModelProbeEvidence(0, 4, "MDL1 content signature"));
        }

        if (candidate.Content.StartsWith("UNS1"u8))
        {
            return new ModelProbeResult(ModelProbeKind.Unsupported, ModelProbeConfidence.Confirmed,
                new ModelProbeEvidence(0, 4, "UNS1 content signature"), "Fixture revision is unsupported.");
        }

        return ModelProbeResult.NotAModel;
    }

    /// <summary>Consumes the borrowed stream and returns exact occurrence coverage with the owned tiny document.</summary>
    public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
    {
        Reads.Add((item, context));
        OnRead?.Invoke(item, context, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        Span<byte> signature = stackalloc byte[4];
        context.Input.ReadExactly(signature);
        if (!signature.SequenceEqual("MDL1"u8))
        {
            throw new InvalidDataException("Fixture signature changed.");
        }

        var coverage = new ModelSourceCoverage(item.Reference, "Independent fixture record table.",
            [new ModelSourceElement("record:0", "Triangle")],
            [new ModelSourceClassification("record:0", ModelSourceCoverageKind.Typed)], cancellationToken);
        return new ModelReadResult(BlendTestScenes.Minimal(), coverage);
    }
}
