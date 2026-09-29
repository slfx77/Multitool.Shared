namespace Slfx77.Multitool.DevTools;

/// <summary>Captures SDK assembly identity inputs without running assembly-info or key-resolution targets.</summary>
/// <param name="AssemblyVersion">Explicit assembly-version override, or empty for the SDK package-version default.</param>
/// <param name="Version">Evaluated package version used only when SDK assembly-version generation is enabled.</param>
/// <param name="GenerateVersion">Whether both SDK assembly-info and version-attribute generation are enabled.</param>
/// <param name="SignAssembly">Whether the evaluated build selects its declared originator key.</param>
/// <param name="PublicSign">Whether the compiler's public-sign option is enabled.</param>
/// <param name="DelaySign">The explicit compiler delay-sign option, or null when unspecified.</param>
/// <param name="KeyFile">Evaluated compiler/originator key file, resolved against its project.</param>
/// <param name="KeyContainer">A machine key container that this source-only analyzer does not access.</param>
/// <param name="Unsupported">Any evaluated flag or conflicting key configuration that cannot be reproduced.</param>
internal sealed record EvaluatedAssemblyIdentity(
    string AssemblyVersion,
    string Version,
    bool GenerateVersion,
    bool SignAssembly,
    bool PublicSign,
    bool? DelaySign,
    string KeyFile,
    string KeyContainer,
    string? Unsupported);
