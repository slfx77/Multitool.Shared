// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The parts an application supplies to <see cref="AnalysisWorkspace" />.</summary>
public sealed class AnalysisWorkspaceParts
{
    /// <summary>Reads the title over the categories.</summary>
    public required Func<IStringCatalog, string> ListTitle { get; init; }

    /// <summary>Reads the title over the options.</summary>
    public required Func<IStringCatalog, string> Title { get; init; }

    /// <summary>The categories the analysis will fill.</summary>
    public required IReadOnlyList<RecordTypeFamily> Categories { get; init; }

    /// <summary>The choices, in display order.</summary>
    public required IReadOnlyList<AnalysisOption> Options { get; init; }

    /// <summary>What is analyzed, for example "FalloutNV.esm and its six BSAs".</summary>
    public string? Scope { get; init; }

    /// <summary>The other sources the results can be compared with, the first meaning none. Empty leaves the choice out.</summary>
    public IReadOnlyList<string> Comparisons { get; init; } = [];

    /// <summary>The comparison chosen at the start.</summary>
    public int Comparison { get; init; }
}

/// <summary>One choice before an analysis starts.</summary>
/// <param name="Id">The option's stable identity.</param>
/// <param name="Name">The option's name.</param>
/// <param name="Detail">One short line on what it covers.</param>
/// <param name="Cost">The time it adds, or null.</param>
/// <param name="IsOn">Whether it starts checked.</param>
/// <param name="IsEnabled">Whether the person can change it.</param>
public sealed record AnalysisOption(string Id, string Name, string Detail, string? Cost = null, bool IsOn = false, bool IsEnabled = true);
