namespace Slfx77.Multitool.DevTools;

/// <summary>Contains evaluated framework-specific source and dependency inputs.</summary>
internal sealed record EvaluatedProject(
    string Path,
    string Framework,
    string[] Sources,
    string[] ProjectReferences,
    EvaluatedPackage[] Packages,
    string[] Constants,
    bool ImplicitUsings);
