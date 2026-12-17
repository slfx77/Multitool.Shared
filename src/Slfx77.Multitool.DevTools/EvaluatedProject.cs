namespace Slfx77.Multitool.DevTools;

/// <summary>Contains evaluated framework-specific source and dependency inputs.</summary>
/// <param name="Path">Absolute project path selected by the inventory policy.</param>
/// <param name="Framework">The individual evaluated target framework.</param>
/// <param name="Sources">Evaluated Compile items, before inventory exclusions.</param>
/// <param name="ProjectReferences">Declared references and relevant evaluated binding metadata.</param>
/// <param name="Packages">Declared package identities and versions.</param>
/// <param name="Constants">Conditional compilation symbols from this framework evaluation.</param>
/// <param name="ImplicitUsings">Whether the standard SDK global namespaces are enabled.</param>
/// <param name="AssemblyName">Evaluated assembly identity used by the source compilation.</param>
/// <param name="OutputType">Evaluated Library, Exe or WinExe output kind.</param>
/// <param name="FrameworkIdentifier">Evaluated framework family used for bounded compatibility checks.</param>
/// <param name="FrameworkVersion">Evaluated framework version; comparison never infers a lower version.</param>
/// <param name="PlatformIdentifier">Optional target platform; empty identifies a portable framework.</param>
/// <param name="PlatformVersion">Evaluated target-platform API version; missing values are never inferred from the TFM.</param>
/// <param name="DisableTransitiveProjectReferences">Whether only direct source references may enter this compilation.</param>
/// <param name="AssetsFile">Evaluated path of an existing assets file; inventory never creates it.</param>
internal sealed record EvaluatedProject(
    string Path,
    string Framework,
    string[] Sources,
    EvaluatedProjectReference[] ProjectReferences,
    EvaluatedPackage[] Packages,
    string[] Constants,
    bool ImplicitUsings,
    string AssemblyName,
    string OutputType,
    string FrameworkIdentifier,
    string FrameworkVersion,
    string PlatformIdentifier,
    string PlatformVersion,
    bool DisableTransitiveProjectReferences,
    string AssetsFile)
{
    /// <summary>Gets the evaluated SDK identity/signing contract used for current source references.</summary>
    internal EvaluatedAssemblyIdentity? AssemblyIdentity { get; init; }
}
