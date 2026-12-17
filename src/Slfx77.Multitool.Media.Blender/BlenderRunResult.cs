// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>What one successful Blender process left behind besides its staged output file.</summary>
/// <param name="StandardError">The runner's bounded stderr prefix and suffix.</param>
/// <param name="StandardOutput">The bounded stdout text; the import script prints one compact JSON summary line.</param>
/// <param name="MemoryUsage">The runner's memory observations when execution limits were selected, otherwise null.</param>
internal sealed record BlenderRunResult(
    string StandardError,
    string StandardOutput,
    MediaProcessMemoryUsage? MemoryUsage);
