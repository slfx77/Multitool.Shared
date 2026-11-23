// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Test seam data, diagnostic only: selects the path that publishes a refused native write as labelled
///     UNVERIFIED output through a tool-only importer wrapper.
/// </summary>
/// <remarks>
///     Product code never constructs this record; it is set only through
///     <see cref="ModelBlendWriter.UnverifiedDiagnostic" />.
///     The constructor is public on this internal type so a reflection harness can create it. The wrapper runs instead of
///     the shipped import script only for a refused native proof, and only with the unchanged importer arguments.
/// </remarks>
internal sealed record BlendUnverifiedDiagnostic
{
    /// <summary>Retains the wrapper path after checking that it names an existing file.</summary>
    /// <param name="importerWrapperPath">The fully qualified path of the existing importer wrapper script.</param>
    /// <exception cref="ArgumentException">The path is blank, not fully qualified, or does not name an existing file.</exception>
    public BlendUnverifiedDiagnostic(string importerWrapperPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(importerWrapperPath);
        if (!Path.IsPathFullyQualified(importerWrapperPath) || !File.Exists(importerWrapperPath))
        {
            throw new ArgumentException(
                "The unverified diagnostic importer wrapper must be a fully qualified existing file.",
                nameof(importerWrapperPath));
        }

        ImporterWrapperPath = Path.GetFullPath(importerWrapperPath);
    }

    /// <summary>The fully qualified importer wrapper Blender runs instead of the shipped import script.</summary>
    public string ImporterWrapperPath { get; }
}
