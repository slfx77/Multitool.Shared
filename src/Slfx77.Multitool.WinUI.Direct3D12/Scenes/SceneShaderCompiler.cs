using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Supplies the default scene backend's embedded programs and exact policy to the shared shader compiler.</summary>
internal static class SceneShaderCompiler
{
    /// <summary>The exact manifest resource; no application asset path participates in loading.</summary>
    private const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.Scene.hlsl";

    /// <summary>Reads the complete owned shader text from this optional renderer assembly.</summary>
    /// <returns>The embedded HLSL source as managed text.</returns>
    /// <exception cref="InvalidOperationException">The compiled assembly lacks its required shader resource.</exception>
    internal static string ReadSource()
    {
        return ReadSource(ResourceName);
    }

    /// <summary>Reads another complete owned program embedded beside the scene shader.</summary>
    /// <param name="resourceName">The exact manifest resource name of the program.</param>
    /// <returns>The embedded HLSL source as managed text.</returns>
    /// <exception cref="InvalidOperationException">The compiled assembly lacks the named shader resource.</exception>
    internal static string ReadSource(string resourceName)
    {
        using var stream = typeof(SceneShaderCompiler).Assembly.GetManifestResourceStream(resourceName)
                           ?? throw new InvalidOperationException("The native scene shader resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Compiles a default scene entry with its existing strict IEEE, optimization and warning policy.</summary>
    /// <param name="source">Complete shader text; includes are deliberately unsupported.</param>
    /// <param name="entryPoint">Exact vertex or pixel shader entry point.</param>
    /// <param name="profile">Explicit shader-model target, such as vs_5_1 or ps_5_1.</param>
    /// <returns>Owned managed bytecode with no remaining compiler blob dependency.</returns>
    /// <exception cref="ArgumentNullException">A compiler input is null.</exception>
    /// <exception cref="InvalidOperationException">Compilation fails or returns no bytecode; native diagnostics are included.</exception>
    internal static byte[] Compile(string source, string entryPoint, string profile)
    {
        return Compile(ResourceName, source, entryPoint, profile);
    }

    /// <summary>Compiles an entry of another embedded program under the same strict policy and its own diagnostic name.</summary>
    /// <param name="resourceName">The program's manifest resource name, reported by compiler diagnostics.</param>
    /// <param name="source">Complete shader text; includes are deliberately unsupported.</param>
    /// <param name="entryPoint">Exact vertex or pixel shader entry point.</param>
    /// <param name="profile">Explicit shader-model target, such as vs_5_1 or ps_5_1.</param>
    /// <returns>Owned managed bytecode with no remaining compiler blob dependency.</returns>
    /// <exception cref="ArgumentNullException">A compiler input is null.</exception>
    /// <exception cref="InvalidOperationException">Compilation fails or returns no bytecode; native diagnostics are included.</exception>
    internal static byte[] Compile(string resourceName, string source, string entryPoint, string profile)
    {
        return ShaderCompiler.CompileSource(new ShaderSource(resourceName, source), entryPoint, profile,
            flags: ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                   ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors);
    }
}
