namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Reads one native source directly into exact shared model state.</summary>
/// <remarks>Register readers explicitly in an application's composition root. A reader never owns the retained
/// source, context input or companion sources. Probing examines bounded content; an extension alone is not evidence.
/// Reading resolves companions once, preserves authored semantics, and throws for corrupt input.</remarks>
public interface IModelSourceReader
{
    /// <summary>The stable application-namespaced identifier, such as bmt.nif.</summary>
    string FormatId { get; }

    /// <summary>Examines only the candidate's bounded content and metadata without opening payloads.</summary>
    /// <param name="candidate">An owned content prefix of at most 64 KiB.</param>
    /// <returns>Content recognition, confidence and evidence, including explicit recognized-but-unsupported results.</returns>
    ModelProbeResult Probe(ModelSourceCandidate candidate);

    /// <summary>Parses the borrowed input once and declares an independent census of every source element.</summary>
    /// <param name="item">The exact retained source occurrence; must be the context's item.</param>
    /// <param name="context">Borrowed input, companion resolution, per-item cache scope and immutable options.</param>
    /// <param name="cancellationToken">Cancels parsing and companion work.</param>
    /// <returns>An owned model and separate complete source coverage, with no live parser or source handles.</returns>
    /// <exception cref="InvalidDataException">The source is corrupt or cannot produce consistent exact state.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the read.</exception>
    ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken);
}
