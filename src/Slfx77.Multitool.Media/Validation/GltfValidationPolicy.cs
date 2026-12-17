namespace Slfx77.Multitool.Media.Validation;

/// <summary>The caller's rule for which reported issues make a validation fail.</summary>
/// <remarks>
///     Shared code never chooses a policy; each caller states its own. Infos, hints and truncation are
///     reported only and never fail a policy.
/// </remarks>
public enum GltfValidationPolicy
{
    /// <summary>Passes when the validator exited with code zero and reported no errors.</summary>
    ErrorsFail,

    /// <summary>Passes when the validator exited with code zero and reported neither errors nor warnings.</summary>
    ErrorsAndWarningsFail
}
