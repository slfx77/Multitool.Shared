namespace Slfx77.Multitool.Media.Validation;

/// <summary>A located Khronos glTF Validator executable and how it was identified.</summary>
/// <param name="ExecutablePath">The fully qualified executable path passed to the process runner.</param>
/// <param name="Source">The search step that supplied the executable.</param>
/// <param name="Version">The version reported by its banner, or the pinned version for the hash-identified user payload.</param>
/// <param name="Sha256">The executable's lowercase hexadecimal SHA-256, suitable for a receipt.</param>
/// <param name="MatchesPin">Whether <paramref name="Version" /> equals the embedded pin's version.</param>
public sealed record GltfValidatorLocation(
    string ExecutablePath,
    GltfValidatorSource Source,
    string Version,
    string Sha256,
    bool MatchesPin);
