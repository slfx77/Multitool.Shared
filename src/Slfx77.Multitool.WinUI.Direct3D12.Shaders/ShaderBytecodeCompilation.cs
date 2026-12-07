// SPDX-License-Identifier: 0BSD

using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Runs one compilation, loading every include through the supplied provider.</summary>
/// <param name="source">The root text and its canonical name.</param>
/// <param name="entryPoint">The exact entry point.</param>
/// <param name="profile">The exact compiler profile.</param>
/// <param name="includes">The include provider, or null to disallow includes.</param>
/// <param name="macros">The definitions in caller order; the compilation does not change the array.</param>
/// <param name="flags">The exact compile flags.</param>
/// <param name="cancellationToken">Observed by the compilation.</param>
/// <returns>Bytecode owned by the caller.</returns>
internal delegate byte[] ShaderBytecodeCompilation(ShaderSource source, string entryPoint, string profile,
    IShaderSourceProvider? includes, ShaderMacro[] macros, ShaderFlags flags, CancellationToken cancellationToken);
