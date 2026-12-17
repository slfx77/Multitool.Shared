// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Vortice.D3DCompiler;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Names the compiler that produced a pack's entries of one family: the compiler itself, not its wrapper.</summary>
/// <remarks>
///     <para>
///         For FXC the identity is the file version of the <c>d3dcompiler_47.dll</c> the process loaded; the version of
///         the managed wrapper package says nothing about the code generator. For DXC it will be the release and commit
///         the library reports and its full argument list, because pictures can differ between DXC releases.
///     </para>
///     <para>
///         A pack records the identity of every compiler it used, and its fingerprint covers them, so the build that
///         writes a pack can tell a changed compiler from an unchanged one. An application never loads a compiler: it
///         takes the identities a pack records and checks them against the fingerprint, and does not compare them with a
///         compiler of its own. Instances are immutable.
///     </para>
/// </remarks>
public sealed class ShaderCompilerIdentity
{
    /// <summary>The file name of the Windows HLSL compiler FXC.</summary>
    private const string FxcLibrary = "d3dcompiler_47.dll";

    /// <summary>Keeps an identity.</summary>
    /// <param name="family">The compiler family.</param>
    /// <param name="text">The compiler's own name and version, on one line.</param>
    /// <exception cref="ArgumentOutOfRangeException">The family is not defined.</exception>
    /// <exception cref="ArgumentException">The text is blank or holds a line break.</exception>
    public ShaderCompilerIdentity(ShaderCompilerFamily family, string text)
    {
        if (!Enum.IsDefined(family))
        {
            throw new ArgumentOutOfRangeException(nameof(family), family, "The compiler family is not defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.AsSpan().ContainsAny('\r', '\n'))
        {
            throw new ArgumentException("A compiler identity is one line.", nameof(text));
        }

        Family = family;
        Text = text;
    }

    /// <summary>Gets the compiler family.</summary>
    public ShaderCompilerFamily Family { get; }

    /// <summary>Gets the compiler's own name and version.</summary>
    public string Text { get; }

    /// <summary>Reads the identity of the FXC this process compiles with: the loaded library's file version.</summary>
    /// <returns>For example <c>d3dcompiler_47.dll 10.0.26100.1</c>.</returns>
    /// <exception cref="PlatformNotSupportedException">The host is not Windows.</exception>
    /// <exception cref="DllNotFoundException">The library cannot be loaded.</exception>
    /// <exception cref="InvalidOperationException">The loaded library is not among the process's modules.</exception>
    /// <remarks>
    ///     The library is resolved as the wrapper's own native calls resolve it, so an application-local copy is named
    ///     when one would be used. For build tools and compile tests only; an application never calls this.
    /// </remarks>
    public static ShaderCompilerIdentity ReadFxc()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("FXC is part of Windows.");
        }

        var handle = NativeLibrary.Load(FxcLibrary, typeof(Compiler).Assembly, null);
        try
        {
            using var process = Process.GetCurrentProcess();
            foreach (ProcessModule module in process.Modules)
            {
                if (module.BaseAddress == handle)
                {
                    return new ShaderCompilerIdentity(ShaderCompilerFamily.Fxc,
                        $"{FxcLibrary} {ReadFileVersion(module.FileName)}");
                }
            }
        }
        finally
        {
            NativeLibrary.Free(handle);
        }

        throw new InvalidOperationException($"The loaded {FxcLibrary} is not among the process's modules.");
    }

    /// <summary>The file version recorded in the library's own version resource.</summary>
    /// <remarks>
    ///     Not <see cref="FileVersionInfo" />: Windows answers its version query for one of its own files with major and
    ///     minor version 6.2 when the asking process has no Windows 10 manifest (an xUnit test host has none), so the same
    ///     compiler would be named two ways, and a pack's fingerprint would change with the program that reads it.
    /// </remarks>
    private static string ReadFileVersion(string path)
    {
        var image = File.ReadAllBytes(path);
        var at = image.AsSpan().IndexOf(Encoding.Unicode.GetBytes("VS_VERSION_INFO\0"));

        // VS_VERSIONINFO: three 16-bit fields, the key above, then VS_FIXEDFILEINFO 40 bytes from its start.
        var fixedInfo = at - 6 + 40;
        if (at >= 6 && fixedInfo + 16 <= image.Length
            && BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(fixedInfo)) == 0xFEEF04BD)
        {
            var high = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(fixedInfo + 8));
            var low = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(fixedInfo + 12));
            return string.Create(CultureInfo.InvariantCulture, $"{high >> 16}.{high & 0xFFFF}.{low >> 16}.{low & 0xFFFF}");
        }

        throw new InvalidOperationException($"{path} carries no version resource.");
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Family}: {Text}";
    }
}
