namespace Slfx77.Multitool.Media.Validation;

/// <summary>The outcome of one Khronos glTF Validator search, including every location probed before it ended.</summary>
/// <param name="Status">How the search ended.</param>
/// <param name="Location">
///     The located executable when found, and the mismatching candidate for a version mismatch;
///     otherwise null.
/// </param>
/// <param name="Probed">One human-readable line per probed location, in search order.</param>
/// <param name="Problem">A user-facing explanation for every status other than found; null when found.</param>
public sealed record GltfValidatorLookup(
    GltfValidatorLookupStatus Status,
    GltfValidatorLocation? Location,
    IReadOnlyList<string> Probed,
    string? Problem);
