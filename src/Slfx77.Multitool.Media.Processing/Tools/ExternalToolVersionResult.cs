namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Describes an external tool's version metadata without claiming that the executable was run.</summary>
/// <param name="Version">The unambiguous metadata version, or null when unknown.</param>
/// <param name="Evidence">The kind of metadata consulted.</param>
/// <param name="Detail">The metadata path and interpretation, including any failure or ambiguity.</param>
public sealed record ExternalToolVersionResult(Version? Version, ExternalToolVersionEvidence Evidence, string Detail)
{
    /// <summary>Gets whether the version was verified by launching the executable. Metadata probes always return false.</summary>
    public bool IsRuntimeVerified => false;
}
