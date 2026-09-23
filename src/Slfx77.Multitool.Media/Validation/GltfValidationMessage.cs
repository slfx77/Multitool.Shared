namespace Slfx77.Multitool.Media.Validation;

/// <summary>One issue from a Khronos glTF Validator report.</summary>
/// <param name="Code">The validator's stable issue code, such as NODE_EMPTY.</param>
/// <param name="Severity">The reported severity.</param>
/// <param name="Message">The validator's human-readable description.</param>
/// <param name="Pointer">The JSON pointer to the offending object, or null for issues located by byte offset.</param>
/// <param name="Offset">The byte offset in a GLB container, or null for issues located by JSON pointer.</param>
public readonly record struct GltfValidationMessage(
    string Code,
    GltfValidationSeverity Severity,
    string Message,
#pragma warning disable CA1720 // Matches the validator's JSON Pointer location field, not a CLR pointer type.
    string? Pointer,
#pragma warning restore CA1720
    long? Offset = null);
