// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>One complete compile request apart from its include provider, for the bytecode cache tests.</summary>
/// <param name="Source">Root name and text.</param>
/// <param name="EntryPoint">Entry point.</param>
/// <param name="Profile">Compiler profile.</param>
/// <param name="Macros">Definitions in order.</param>
/// <param name="Flags">Compile flags.</param>
internal sealed record ShaderBytecodeRequest(ShaderSource Source, string EntryPoint, string Profile,
    ShaderMacro[] Macros, ShaderFlags Flags)
{
    /// <summary>The baseline root's canonical name, which its first include names as its parent.</summary>
    internal const string RootName = "virtual/root.hlsl";

    /// <summary>Gets the request every test starts from: a root with a nested include and two macros.</summary>
    internal static ShaderBytecodeRequest Baseline => new(
        new ShaderSource(RootName, "#include \"outer.hlsli\"\nfloat4 main() : SV_Target { return Shade(); }"),
        "main", "ps_5_1", [new ShaderMacro("A", "1"), new ShaderMacro("B", "2")],
        ShaderCompiler.AllowUnboundedDescriptorTables);

    /// <summary>Asks the cache.</summary>
    /// <param name="cache">The cache under test.</param>
    /// <param name="includes">The provider, or null.</param>
    /// <param name="token">The test's cancellation.</param>
    /// <returns>The bytes the cache returned.</returns>
    internal byte[] Run(ShaderBytecodeCache cache, IShaderSourceProvider? includes, CancellationToken token)
    {
        return cache.GetOrCompile(Source, EntryPoint, Profile, includes, Macros, Flags, token);
    }

    /// <summary>Compiles with a new stand-in compiler and no cache.</summary>
    /// <param name="includes">The provider, or null.</param>
    /// <returns>The bytes a fresh compilation gives.</returns>
    internal byte[] Fresh(IShaderSourceProvider? includes)
    {
        return new ShaderBytecodeFakeCompiler().Compile(Source, EntryPoint, Profile, includes, Macros, Flags,
            CancellationToken.None);
    }
}
