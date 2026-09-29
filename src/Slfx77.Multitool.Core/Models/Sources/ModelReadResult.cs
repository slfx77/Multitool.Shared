namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Returns an owned immutable model and separate complete source coverage without live reader handles.</summary>
public sealed record ModelReadResult
{
    /// <summary>Pairs successfully read model state with its independently checked source census.</summary>
    /// <param name="document">The model in its exact source domain, with companions already resolved.</param>
    /// <param name="coverage">One classification for every independently declared source element.</param>
    public ModelReadResult(ModelDocument document, ModelSourceCoverage coverage)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(coverage);
        Document = document;
        Coverage = coverage;
    }

    /// <summary>The owned model; it does not retain this coverage or any live input.</summary>
    public ModelDocument Document { get; }

    /// <summary>The independent source census and complete classifications, outside the document.</summary>
    public ModelSourceCoverage Coverage { get; }
}
