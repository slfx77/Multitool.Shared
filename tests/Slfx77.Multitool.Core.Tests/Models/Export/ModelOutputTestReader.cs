using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Recognizes small content signatures while detecting forbidden full reads during output planning.</summary>
internal sealed class ModelOutputTestReader : IModelSourceReader
{
    /// <summary>Creates an independently registered content recognizer.</summary>
    /// <param name="formatId">The application-qualified format identity.</param>
    internal ModelOutputTestReader(string formatId = "fixture.model")
    {
        FormatId = formatId;
    }

    /// <summary>The number of bounded recognition calls.</summary>
    internal int ProbeCalls { get; private set; }

    /// <summary>The number of prohibited full-read calls.</summary>
    internal int ReadCalls { get; private set; }

    /// <summary>The stable registry identity.</summary>
    public string FormatId { get; }

    /// <summary>Recognizes supported and unsupported content without consulting suffixes.</summary>
    /// <param name="candidate">The bounded owned content prefix.</param>
    /// <returns>A result supported by the actual four-byte signature, or no recognition.</returns>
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
                new ModelProbeEvidence(0, 4, "UNS1 content signature"), "Revision UNS1 is unsupported.");
        }

        return ModelProbeResult.NotAModel;
    }

    /// <summary>Rejects a planner that begins conversion before all output and dependency checks finish.</summary>
    /// <param name="item">The borrowed input.</param>
    /// <param name="context">The reader's item-scoped context.</param>
    /// <param name="cancellationToken">The caller token.</param>
    /// <returns>No result; reading is forbidden in planning.</returns>
    public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
    {
        ReadCalls++;
        throw new InvalidOperationException("Output planning must not read a model document.");
    }
}
