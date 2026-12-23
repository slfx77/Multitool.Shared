// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.ShaderPackTool;

/// <summary>The include callback DXC calls, <c>IDxcIncludeHandler</c> of <c>dxcapi.h</c>.</summary>
[GeneratedComInterface]
[Guid("7f61fc7d-950d-467f-b3e3-3c02fb49187c")]
internal partial interface IDxcIncludeHandler
{
    /// <summary>Supplies one included file.</summary>
    /// <param name="fileName">The candidate path: the including file's folder joined with the operand.</param>
    /// <param name="source">A new <c>IDxcBlob</c> the caller releases, or zero when there is no such file.</param>
    /// <returns>An HRESULT.</returns>
    [PreserveSig]
    int LoadSource([MarshalAs(UnmanagedType.LPWStr)] string fileName, out IntPtr source);
}

/// <summary>Resolves the includes of one DXC compilation through an inventory's source provider.</summary>
/// <remarks>
///     <para>
///         DXC asks for a path, never for the directive's operand and its including source, which are what a provider
///         resolves. So when a source is handed over, its own directives are read as the inventory reads them, resolved
///         through the provider, and kept under the paths DXC will ask for. A compilation then sees exactly the texts
///         the inventory's fingerprint covers, whatever naming rule the provider has.
///     </para>
///     <para>
///         A directive the provider cannot resolve is left out, because it may sit in a branch the preprocessor skips;
///         DXC reports the file as not found, with its line, when it does need it. DXC calls the handler on the thread
///         that compiles, so an instance serves one compilation.
///     </para>
/// </remarks>
[GeneratedComClass]
internal sealed partial class DxcIncludeHandler : IDxcIncludeHandler
{
    private const int FileNotFound = unchecked((int)0x80070002);

    private readonly Dictionary<string, ShaderSource> _byPath = new(StringComparer.Ordinal);
    private readonly IShaderSourceProvider _sources;

    /// <summary>Prepares the paths the root's own directives lead to.</summary>
    /// <param name="sources">The borrowed provider.</param>
    /// <param name="root">The root as it is compiled.</param>
    internal DxcIncludeHandler(IShaderSourceProvider sources, ShaderSource root)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(root);
        _sources = sources;
        AddIncludes(NormalizePath(root.Name), root);
    }

    /// <summary>Gets the first failure other than a missing file, which DXC reports only as an HRESULT.</summary>
    internal Exception? Failure { get; private set; }

    /// <inheritdoc />
    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "No exception may cross into DXC; the compilation rethrows it from Failure.")]
    public int LoadSource(string fileName, out IntPtr source)
    {
        source = IntPtr.Zero;
        try
        {
            var path = NormalizePath(fileName);
            if (!_byPath.TryGetValue(path, out var included))
            {
                return FileNotFound;
            }

            AddIncludes(path, included);
            source = DxcCompilation.CreateTextBlob(included.Text);
            return 0;
        }
        catch (Exception exception)
        {
            Failure ??= exception;
            return Marshal.GetHRForException(exception);
        }
    }

    /// <summary>Resolves a source's directives and keeps each result under the path DXC will ask for.</summary>
    /// <param name="path">The path DXC knows the source by.</param>
    /// <param name="source">The source.</param>
    /// <exception cref="InvalidDataException">One path leads to two different sources.</exception>
    private void AddIncludes(string path, ShaderSource source)
    {
        var folder = path[..(path.LastIndexOf('/') + 1)];
        foreach (var operand in ShaderInventorySources.ReadIncludes(source.Text))
        {
            ShaderSource included;
            try
            {
                included = _sources.Load(operand, source.Name);
            }
            catch (FileNotFoundException)
            {
                continue;
            }

            var includedPath = NormalizePath(folder + operand);
            if (!_byPath.TryAdd(includedPath, included) && _byPath[includedPath] != included)
            {
                throw new InvalidDataException(
                    $"The include path '{includedPath}' leads to both '{_byPath[includedPath].Name}' and " +
                    $"'{included.Name}', and DXC tells them apart by path only.");
            }
        }
    }

    /// <summary>Writes a path with forward slashes and without <c>.</c> and <c>..</c> segments.</summary>
    /// <param name="path">A path from DXC or from a directive.</param>
    /// <returns>The normalized path.</returns>
    private static string NormalizePath(string path)
    {
        var segments = new List<string>();
        foreach (var segment in path.Split('/', '\\'))
        {
            if (segment == ".." && segments.Count > 0 && segments[^1] != "..")
            {
                segments.RemoveAt(segments.Count - 1);
            }
            else if (segment is not ("" or "."))
            {
                segments.Add(segment);
            }
        }

        return string.Join('/', segments);
    }
}
