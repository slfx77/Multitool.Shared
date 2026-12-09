// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The pipeline stage a shader permutation is compiled for; with the shader model it forms the profile.</summary>
public enum ShaderStage
{
    /// <summary>A vertex shader, profile prefix <c>vs</c>.</summary>
    Vertex,

    /// <summary>A pixel shader, profile prefix <c>ps</c>.</summary>
    Pixel,

    /// <summary>A compute shader, profile prefix <c>cs</c>.</summary>
    Compute
}
