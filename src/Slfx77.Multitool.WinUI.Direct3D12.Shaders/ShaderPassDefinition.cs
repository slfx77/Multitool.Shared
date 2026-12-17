// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Declares one pass in caller-specified order; the plan snapshots both collections.</summary>
/// <param name="Name">Unique ordinal identity, retained for diagnostics rather than displayed as localized text.</param>
/// <param name="Uses">Each accessed subresource and its complete state, with no duplicate entries.</param>
/// <param name="Dependencies">
///     Earlier pass names that must complete before this pass; history from prior frames is
///     external.
/// </param>
public sealed record ShaderPassDefinition(
    string Name,
    IReadOnlyList<ShaderPassUse> Uses,
    IReadOnlyList<string> Dependencies);
