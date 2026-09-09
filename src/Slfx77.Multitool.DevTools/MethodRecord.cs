namespace Slfx77.Multitool.DevTools;

/// <summary>Captures an authored callable and the exact source identity a review covers.</summary>
public sealed record MethodRecord(
    string Id,
    string Project,
    string Framework,
    string Symbol,
    string File,
    int Line,
    string Kind,
    string SourceHash,
    string FileHash,
    bool HasXmlDocumentation,
    int BranchPoints);
