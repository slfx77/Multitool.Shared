// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;
using Slfx77.Multitool.Media.Processing.Tools;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender writer's preflight result: validated options, the located executable and the job limits.</summary>
/// <remarks>
///     A null <see cref="ModelWriterEnvironment.ExecutablePath" /> means Blender was not located; planning still
///     succeeds, and writing fails before any file is staged. The metadata version is evidence only: the import script's
///     own <c>bpy.app.version</c> check is authoritative at run time.
/// </remarks>
internal sealed class BlendWriterEnvironment : ModelWriterEnvironment
{
    /// <summary>The registered writer format.</summary>
    public const string BlendFormat = "blend";

    /// <summary>Retains the validated options and, when located, the executable and its metadata version.</summary>
    /// <param name="options">The validated writer options.</param>
    /// <param name="location">The located executable, or null when discovery found nothing.</param>
    /// <exception cref="ArgumentNullException">The options are null.</exception>
    public BlendWriterEnvironment(BlendWriterOptions options, ExternalToolLocation? location)
        : base(BlendFormat, Validated(options).ToValidatedBag(location?.ExecutablePath),
            location?.ExecutablePath, location?.Version?.Version, true)
    {
        WriterOptions = options;
        ToolSource = location?.Source;
        ExecutionLimits = new MediaProcessExecutionLimits(options.JobTimeout,
            options.JobMemoryLimitBytes);
    }

    /// <summary>The validated writer options this environment was built from.</summary>
    public BlendWriterOptions WriterOptions { get; }

    /// <summary>The Blender job memory ceiling in bytes.</summary>
    public long JobMemoryLimitBytes => WriterOptions.JobMemoryLimitBytes;

    /// <summary>The deadline for a complete Blender export, including managed preparation and native processes.</summary>
    public TimeSpan JobTimeout => WriterOptions.JobTimeout;

    /// <summary>Where the executable selection originated, or null when Blender was not located.</summary>
    public ExternalToolSource? ToolSource { get; }

    /// <summary>The process limits built once from the options; the runner owns admission, deadline and watchdog.</summary>
    public MediaProcessExecutionLimits ExecutionLimits { get; }

    /// <summary>The published admission floor: max(4 GiB, ceiling + reserve) of available physical memory.</summary>
    /// <remarks>
    ///     Seam for gap G3: the Core planner has no hook to read a writer's floor without referencing
    ///     Processing; this member is where that hook would bind.
    /// </remarks>
    public long RequiredAvailablePhysicalMemoryBytes => ExecutionLimits.RequiredAvailablePhysicalMemoryBytes;

    /// <summary>Whether Blender was located, so a write can be attempted.</summary>
    public bool IsLocated => ExecutablePath is not null;

    /// <summary>Rejects a null options record before the base constructor consumes it.</summary>
    /// <param name="options">The options to validate.</param>
    /// <returns>The same options.</returns>
    /// <exception cref="ArgumentNullException">The options are null.</exception>
    private static BlendWriterOptions Validated(BlendWriterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options;
    }
}
