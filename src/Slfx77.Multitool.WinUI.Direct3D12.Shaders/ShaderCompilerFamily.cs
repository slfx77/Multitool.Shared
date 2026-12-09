// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The compiler that produces a permutation's bytecode, decided by its shader model and by nothing else.</summary>
/// <remarks>
///     Shader model 5.1 is compiled by FXC, the <c>d3dcompiler_47.dll</c> of Windows; shader model 6.0 and later by DXC.
///     There is no switch that selects a compiler: an entry moves to the other compiler by changing its shader model.
/// </remarks>
public enum ShaderCompilerFamily
{
    /// <summary>FXC, the Windows <c>d3dcompiler_47.dll</c>, for shader model 5.1; produces DXBC.</summary>
    Fxc,

    /// <summary>DXC, for shader model 6.0 and later; produces DXIL in the same container format.</summary>
    Dxc
}
