using System.Globalization;
using System.Text;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Compiles caller-provided HLSL with explicit flags and per-call include/blob ownership.</summary>
/// <remarks>
///     Compilation uses Windows D3DCompiler. Bytecode-pack reading and fingerprinting remain portable.
///     Successful compilations are kept in process memory, never on disk. A later request with the same root text and
///     canonical name, entry point, profile, macros and flags, whose includes load again with the same canonical names
///     and text, receives a new copy of the kept bytes without running the native compiler, which would produce the
///     same bytes from the same input. No logging, filesystem lookup, game selection or rendering fallback is imposed.
/// </remarks>
public static class ShaderCompiler
{
    /// <summary>D3DCOMPILE_ENABLE_UNBOUNDED_DESCRIPTOR_TABLES, permitted for every BMT shader including nested headers.</summary>
    public const ShaderFlags AllowUnboundedDescriptorTables = (ShaderFlags)0x00100000;

    /// <summary>Gets the process-wide bytecode kept from earlier successful compilations.</summary>
    internal static ShaderBytecodeCache Bytecode { get; } = new(CompileNative);

    /// <summary>Gets how many compilations ran, how many requests were answered from memory and what is kept now.</summary>
    /// <remarks>Counts only grow; compare readings taken around an operation. Safe from any thread.</remarks>
    public static ShaderBytecodeCacheStatistics CacheStatistics => Bytecode.Statistics;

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
    /// <remarks>
    ///     A request identical to an earlier successful one returns a new copy of the kept bytes. The provider is still
    ///     asked, once per distinct request, for every include that compilation loaded, to prove that the canonical
    ///     names and text are unchanged; any difference compiles again. Failures are never kept.
    /// </remarks>
    public static byte[] CompileSource(ShaderSource source, string entryPoint, string profile,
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

        return Bytecode.GetOrCompile(source, entryPoint, profile, includes, macros?.ToArray() ?? [], flags,
            cancellationToken);
    }

    /// <summary>Runs the native compiler once, with its own include callback and blob ownership.</summary>
    /// <param name="source">Validated root text and canonical name.</param>
    /// <param name="entryPoint">Exact shader entry point.</param>
    /// <param name="profile">Native compiler profile.</param>
    /// <param name="includes">The include provider, or null to disallow includes.</param>
    /// <param name="definitions">Definitions in caller order.</param>
    /// <param name="flags">Exact compile flags.</param>
    /// <param name="cancellationToken">Checked after the native call; it cannot interrupt the native compiler.</param>
    /// <returns>Independently owned bytecode. All compiler blobs and include streams are released before return.</returns>
    /// <exception cref="PlatformNotSupportedException">The host is not Windows.</exception>
    /// <exception cref="InvalidOperationException">The native compiler fails or produces no bytecode.</exception>
    private static unsafe byte[] CompileNative(ShaderSource source, string entryPoint, string profile,
        IShaderSourceProvider? includes, ShaderMacro[] definitions, ShaderFlags flags,
        CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("HLSL compilation requires Windows D3DCompiler.");
        }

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
