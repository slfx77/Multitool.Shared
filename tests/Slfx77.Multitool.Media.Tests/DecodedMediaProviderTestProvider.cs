using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exposes one explicit provider result or failure without detecting real media.</summary>
internal sealed class DecodedMediaProviderTestProvider : IMediaDecoderProvider
{
    private readonly Func<MediaDecoderInput, CancellationToken, ValueTask<IDecodedMediaDecoder?>> _open;

    /// <summary>Retains the test-authored admission function.</summary>
    /// <param name="id">The stable test registration.</param>
    /// <param name="open">The admission callback.</param>
    internal DecodedMediaProviderTestProvider(string id,
        Func<MediaDecoderInput, CancellationToken, ValueTask<IDecodedMediaDecoder?>> open)
    {
        Id = id;
        _open = open;
    }

    /// <inheritdoc />
    public string Id { get; }

    /// <inheritdoc />
    public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default)
    {
        return _open(input, cancellationToken);
    }
}
