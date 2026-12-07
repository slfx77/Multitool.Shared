// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>One include that a compilation loaded: the request, the canonical name returned and the returned text.</summary>
/// <param name="Name">The exact include directive operand passed to the provider.</param>
/// <param name="IncludingSource">The canonical name of the including source passed to the provider.</param>
/// <param name="LoadedName">The canonical name the provider returned, used for nested includes and diagnostics.</param>
/// <param name="Text">The digest of the returned text's UTF-8 bytes.</param>
internal readonly record struct ShaderIncludeRecord(
    string Name,
    string? IncludingSource,
    string LoadedName,
    ShaderTextDigest Text);
