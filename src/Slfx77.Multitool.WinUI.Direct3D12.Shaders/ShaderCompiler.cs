using System.Globalization;
using System.Text;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Compiles caller-provided HLSL with explicit flags and per-call include/blob ownership.</summary>
/// <remarks>
///     Compilation uses Windows D3DCompiler. Bytecode-pack reading and fingerprinting remain portable.
///     No global cache, logging, filesystem lookup, game selection or rendering fallback is imposed.
/// </remarks>
public static class ShaderCompiler
{
    /// <summary>D3DCOMPILE_ENABLE_UNBOUNDED_DESCRIPTOR_TABLES, permitted for every BMT shader including nested headers.</summary>
    public const ShaderFlags AllowUnboundedDescriptorTables = (ShaderFlags)0x00100000;

    /// <summary>Describes the exact compiler API and flags used for shipped-pack compatibility.</summary>
    /// <param name="flags">The flags passed to compilation, with BMT's existing default.</param>
    /// <returns>A compiler contract that distinguishes explicit UTF-8 input from the donor's ANSI string overload.</returns>
    public static string GetCompilerContract(ShaderFlags flags = AllowUnboundedDescriptorTables)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Vortice.D3DCompiler={typeof(Compiler).Assembly.GetName().Version};Compiler.Compile/v2;SourceEncoding=UTF8;ShaderFlags={(int)flags};EffectFlags={(int)EffectFlags.None}");
    }

    /// <summary>Resolves and compiles a root shader through the same caller-owned provider used by nested includes.</summary>
    /// <param name="provider">Borrowed resolver whose sources remain stable throughout this call.</param>
    /// <param name="sourceName">Root source name interpreted by the provider.</param>
    /// <param name="entryPoint">Exact shader entry point.</param>
    /// <param name="profile">Compiler target, such as vs_5_1, ps_5_1 or cs_5_1.</param>
    /// <param name="macros">Caller-selected definitions copied before entering the native compiler.</param>
    /// <param name="flags">Exact compile flags; no source-text heuristics change them.</param>
    /// <param name="cancellationToken">Checked before source resolution and before/after native compilation.</param>
    /// <returns>A caller-owned DXBC array with no remaining native blob dependency.</returns>
    /// <exception cref="PlatformNotSupportedException">The host is not Windows.</exception>
    /// <exception cref="InvalidOperationException">Compilation fails; native and include diagnostics are retained.</exception>
    public static byte[] Compile(IShaderSourceProvider provider, string sourceName, string entryPoint,
        string profile, IReadOnlyList<ShaderMacro>? macros = null, ShaderFlags flags = AllowUnboundedDescriptorTables,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        cancellationToken.ThrowIfCancellationRequested();
        return CompileSource(provider.Load(sourceName, null), entryPoint, profile, provider, macros, flags,
            cancellationToken);
    }

    /// <summary>
    ///     Compiles supplied root text, retaining caller-defined includes and the same settings as provider-based
    ///     compilation.
    /// </summary>
    /// <param name="source">Immutable text and canonical name, including independently prepared source variants.</param>
    /// <param name="entryPoint">Exact shader entry point.</param>
    /// <param name="profile">Native compiler profile.</param>
    /// <param name="includes">Borrowed include provider, or null to disallow includes.</param>
    /// <param name="macros">Definitions copied before compilation; order and values are preserved.</param>
    /// <param name="flags">Exact flags used by the donor or caller.</param>
    /// <param name="cancellationToken">Cancellation discards completed native work; it cannot interrupt the native compiler.</param>
    /// <returns>Independently owned bytecode. All compiler blobs and include streams are released before return.</returns>
    /// <exception cref="PlatformNotSupportedException">The host is not Windows.</exception>
    /// <exception cref="InvalidOperationException">The native compiler fails or produces no bytecode.</exception>
    public static unsafe byte[] CompileSource(ShaderSource source, string entryPoint, string profile,
        IShaderSourceProvider? includes = null, IReadOnlyList<ShaderMacro>? macros = null,
        ShaderFlags flags = AllowUnboundedDescriptorTables, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(source.Name);
        ArgumentNullException.ThrowIfNull(source.Text);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryPoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile);
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("HLSL compilation requires Windows D3DCompiler.");
        }

        var definitions = macros?.ToArray() ?? [];
        using var include = new ShaderIncludeResolver(includes, source.Name);
        Blob? bytecode = null;
        Blob? errors = null;
        try
        {
            var bytes = Encoding.UTF8.GetBytes(source.Text);
            fixed (byte* pointer = bytes)
            {
                var result = Compiler.Compile(pointer, checked((nuint)bytes.Length), source.Name,
                    definitions, include, entryPoint, profile, flags, EffectFlags.None, out bytecode, out errors);
                cancellationToken.ThrowIfCancellationRequested();
                if (result.Failure || bytecode is null)
                {
                    throw new InvalidOperationException(
                        $"HLSL compile failed for {source.Name} [{entryPoint}/{profile}]: {errors?.AsString() ?? "No compiler diagnostic blob was returned."}",
                        include.Failure);
                }
            }

            return bytecode.AsBytes().ToArray();
        }
        finally
        {
            try
            {
                errors?.Dispose();
            }
            finally
            {
                try
                {
                    bytecode?.Dispose();
                }
                finally
                {
                    include.CloseRemaining();
                }
            }
        }
    }
}
