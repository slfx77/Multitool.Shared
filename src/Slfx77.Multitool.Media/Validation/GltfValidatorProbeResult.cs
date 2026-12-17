namespace Slfx77.Multitool.Media.Validation;

/// <summary>The outcome of running one candidate's --version probe.</summary>
/// <param name="Failure">
///     Why the probe could not complete (it could not start, missed its deadline or overflowed its
///     output limit), phrased to follow the candidate path; null when the process ran to completion.
/// </param>
/// <param name="Version">The version parsed from the banner, or null when the completed probe printed none.</param>
internal sealed record GltfValidatorProbeResult(string? Failure, string? Version);
