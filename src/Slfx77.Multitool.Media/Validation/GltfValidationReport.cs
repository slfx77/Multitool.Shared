namespace Slfx77.Multitool.Media.Validation;

/// <summary>A strictly parsed Khronos glTF Validator report and the process status that produced it.</summary>
/// <param name="ExitCode">The validator's exit code; the validator exits nonzero exactly when it reports an error.</param>
/// <param name="NumErrors">The number of severity-0 issues.</param>
/// <param name="NumWarnings">The number of severity-1 issues.</param>
/// <param name="NumInfos">The number of severity-2 issues.</param>
/// <param name="NumHints">The number of severity-3 issues.</param>
/// <param name="Truncated">Whether the validator stopped recording issues at its configured limit.</param>
/// <param name="Messages">Every reported issue, in report order.</param>
/// <param name="ValidatorVersion">The version string the validator wrote into its report.</param>
/// <param name="StandardError">The bounded diagnostic text the validator wrote to stderr.</param>
public sealed record GltfValidationReport(
    int ExitCode,
    int NumErrors,
    int NumWarnings,
    int NumInfos,
    int NumHints,
    bool Truncated,
    IReadOnlyList<GltfValidationMessage> Messages,
    string ValidatorVersion,
    string StandardError)
{
    /// <summary>Applies the caller's policy; infos, hints and truncation never fail a policy.</summary>
    /// <param name="policy">The caller's rule for which issues fail validation.</param>
    /// <returns>Whether the report satisfies the policy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The policy is not a defined value.</exception>
    public bool Passes(GltfValidationPolicy policy)
    {
        return policy switch
        {
            GltfValidationPolicy.ErrorsFail => ExitCode == 0 && NumErrors == 0,
            GltfValidationPolicy.ErrorsAndWarningsFail => ExitCode == 0 && NumErrors == 0 && NumWarnings == 0,
            _ => throw new ArgumentOutOfRangeException(nameof(policy))
        };
    }
}
