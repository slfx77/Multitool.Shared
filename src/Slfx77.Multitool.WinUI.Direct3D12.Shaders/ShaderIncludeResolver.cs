using System.Text;
using SharpGen.Runtime;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Owns one compilation's COM include callback and all streams opened through it.</summary>
internal sealed class ShaderIncludeResolver : CallbackBase, Include
{
    private readonly IShaderSourceProvider? _provider;
    private readonly string _rootName;
    private readonly Dictionary<Stream, string> _sources = [];

    /// <summary>Creates an independent callback; it must never be shared between native compiler calls.</summary>
    /// <param name="provider">Borrowed source resolver, or null when includes are unsupported.</param>
    /// <param name="rootName">Canonical name used for direct includes of the root source.</param>
    internal ShaderIncludeResolver(IShaderSourceProvider? provider, string rootName)
    {
        _provider = provider;
        _rootName = rootName;
    }

    /// <summary>Gets the first managed source error, retained when the native compiler reports its HRESULT.</summary>
    internal Exception? Failure { get; private set; }

    /// <summary>Resolves an include and keeps its canonical identity until the native compiler closes its stream.</summary>
    /// <param name="type">Native include syntax; source interpretation remains the provider's policy.</param>
    /// <param name="fileName">Exact directive operand.</param>
    /// <param name="parentStream">An earlier include stream, or null for the root.</param>
    /// <returns>A compiler-owned borrowed stream released by Close or final compilation cleanup.</returns>
    public Stream Open(IncludeType type, string fileName, Stream? parentStream)
    {
        try
        {
            if (_provider is null)
            {
                throw new FileNotFoundException("No shader include provider was supplied.", fileName);
            }

            var parent = parentStream is null ? _rootName : _sources[parentStream];
            var source = _provider.Load(fileName, parent);
            ArgumentException.ThrowIfNullOrWhiteSpace(source.Name);
            ArgumentNullException.ThrowIfNull(source.Text);
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(source.Text), false);
            _sources.Add(stream, source.Name);
            return stream;
        }
        catch (Exception exception)
        {
            Failure ??= exception;
            throw;
        }
    }

    /// <summary>Releases one stream when the native compiler finishes reading the include.</summary>
    /// <param name="stream">The stream returned by this callback.</param>
    public void Close(Stream stream)
    {
        _sources.Remove(stream);
        stream.Dispose();
    }

    /// <summary>Releases any streams left open by a failed compiler call before retiring the COM callback.</summary>
    internal void CloseRemaining()
    {
        foreach (var stream in _sources.Keys)
        {
            stream.Dispose();
        }

        _sources.Clear();
    }
}
