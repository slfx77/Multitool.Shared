// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Stands in for the native compiler: it reads the same inputs and spells them out as its output.</summary>
/// <remarks>
///     It reads root name and text, entry point, profile, flags, macros in order, and every include it asks the provider
///     for, with the canonical name and text returned; the parent of an include is the canonical name of the source
///     that includes it. Two requests give equal bytes only when every one of these is equal.
/// </remarks>
internal sealed class ShaderBytecodeFakeCompiler
{
    private const string IncludePrefix = "#include \"";
    private int _calls;

    /// <summary>Gets how many compilations ran, including failed ones.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>Gets an action run inside every compilation, before any include is loaded.</summary>
    internal Action? OnCompile { get; init; }

    /// <summary>Compiles one request; output containing FAIL fails, as does an include without a provider.</summary>
    /// <param name="source">Root name and text.</param>
    /// <param name="entryPoint">Entry point.</param>
    /// <param name="profile">Compiler profile.</param>
    /// <param name="includes">The provider, or null to disallow includes.</param>
    /// <param name="macros">Definitions in order.</param>
    /// <param name="flags">Compile flags.</param>
    /// <param name="cancellationToken">Checked before compiling.</param>
    /// <returns>A new array naming every input read.</returns>
    internal byte[] Compile(ShaderSource source, string entryPoint, string profile, IShaderSourceProvider? includes,
        ShaderMacro[] macros, ShaderFlags flags, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        cancellationToken.ThrowIfCancellationRequested();
        OnCompile?.Invoke();
        var output = new StringBuilder();
        output.Append(CultureInfo.InvariantCulture, $"{source.Name}|{entryPoint}|{profile}|{(long)flags}");
        foreach (var macro in macros)
        {
            output.Append(CultureInfo.InvariantCulture, $"|{macro.Name}={macro.Definition}");
        }

        Expand(source, includes, output);
        var text = output.ToString();
        if (text.Contains("FAIL", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Fixture compilation failed.");
        }

        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Copies a source's lines, replacing each include line with the canonical name and text it loads.</summary>
    /// <param name="source">The source being read.</param>
    /// <param name="includes">The provider, or null.</param>
    /// <param name="output">The program being written.</param>
    private static void Expand(ShaderSource source, IShaderSourceProvider? includes, StringBuilder output)
    {
        foreach (var line in source.Text.Split('\n'))
        {
            if (!line.StartsWith(IncludePrefix, StringComparison.Ordinal))
            {
                output.Append('|').Append(line);
                continue;
            }

            if (includes is null)
            {
                throw new InvalidOperationException("Includes are not allowed without a provider.");
            }

            var loaded = includes.Load(line[IncludePrefix.Length..].TrimEnd('"'), source.Name);
            output.Append("|<").Append(loaded.Name).Append('>');
            Expand(loaded, includes, output);
        }
    }
}
