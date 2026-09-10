using System.Text;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Compiles owned embedded HLSL without application logging, include callbacks or filesystem writes.</summary>
internal static class SceneShaderCompiler
{
    /// <summary>The exact manifest resource; no application asset path participates in loading.</summary>
    private const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.Scene.hlsl";

    /// <summary>Reads the complete owned shader text from this optional renderer assembly.</summary>
    /// <returns>The embedded HLSL source as managed text.</returns>
    /// <exception cref="InvalidOperationException">The compiled assembly lacks its required shader resource.</exception>
    internal static string ReadSource()
    {
        using var stream = typeof(SceneShaderCompiler).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The native scene shader resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Compiles a specified entry and copies its bytecode before independently releasing both native blobs.</summary>
    /// <param name="source">Complete shader text; includes are deliberately unsupported.</param>
    /// <param name="entryPoint">Exact vertex or pixel shader entry point.</param>
    /// <param name="profile">Explicit shader-model target, such as vs_5_1 or ps_5_1.</param>
    /// <returns>Owned managed bytecode with no remaining compiler blob dependency.</returns>
    /// <exception cref="ArgumentNullException">A compiler input is null.</exception>
    /// <exception cref="InvalidOperationException">Compilation fails or returns no bytecode; native diagnostics are included.</exception>
    internal static unsafe byte[] Compile(string source, string entryPoint, string profile)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(entryPoint);
        ArgumentNullException.ThrowIfNull(profile);
        Blob? bytecode = null;
        Blob? errors = null;
        try
        {
            var bytes = Encoding.UTF8.GetBytes(source);
            fixed (byte* sourcePointer = bytes)
            {
                var result = Compiler.Compile(sourcePointer, checked((nuint)bytes.Length), ResourceName,
                    null, null, entryPoint, profile,
                    ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                    ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors,
                    EffectFlags.None, out bytecode, out errors);
                if (result.Failure || bytecode is null)
                {
                    var details = errors?.AsString() ?? "No compiler diagnostic blob was returned.";
                    throw new InvalidOperationException(
                        $"Native scene shader compilation failed ({entryPoint}/{profile}, {result}): {details}");
                }
            }
            return bytecode.AsBytes().ToArray();
        }
        finally
        {
            try { errors?.Dispose(); }
            finally { bytecode?.Dispose(); }
        }
    }
}
