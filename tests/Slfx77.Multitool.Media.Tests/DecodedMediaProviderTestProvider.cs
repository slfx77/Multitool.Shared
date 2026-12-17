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
    /// <summary>
    ///     Invokes the test-authored admission callback with the exact input and token, without detecting or opening
    ///     media itself.
    /// </summary>
    /// <param name="input">The borrowed provider input passed unchanged to the callback.</param>
    /// <param name="cancellationToken">The token interpreted by the callback; no separate cancellation check is added.</param>
    /// <returns>The callback's decoder or null result; its failures propagate without replacement.</returns>
    public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default)
    {
        return _open(input, cancellationToken);
    }
}
