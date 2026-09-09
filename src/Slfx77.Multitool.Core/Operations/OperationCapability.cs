namespace Slfx77.Multitool.Core.Operations;

/// <summary>Describes an operation shared by GUI and CLI, including its actual platform requirements.</summary>
/// <param name="Id">An invariant operation identifier.</param>
/// <param name="DisplayNameKey">The resource key for a user-facing name.</param>
/// <param name="MediaKinds">The supported input media categories.</param>
/// <param name="Platforms">The supported operating systems.</param>
/// <param name="RequiredDependencies">External tools or data required to execute the operation.</param>
public sealed record OperationCapability(
    string Id,
    string DisplayNameKey,
    IReadOnlyList<string> MediaKinds,
    IReadOnlyList<string> Platforms,
    IReadOnlyList<string> RequiredDependencies);
