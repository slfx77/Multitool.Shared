using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Represents an application source whose decoder and private payload must retire with its thumbnail session.</summary>
internal sealed class ThumbnailCacheTestDecoder
{
    private readonly byte[] _sourcePayload = new byte[4];

    /// <summary>Returns a fitted image while retaining a private source buffer through the decoder instance.</summary>
    /// <param name="reference">The test's occurrence identifier.</param>
    /// <param name="cellPixels">The requested cell size, unused by this fixed one-pixel producer.</param>
    /// <param name="cancellationToken">The production session's cancellation token.</param>
    /// <returns>One pixel with source-owned storage, sufficient to detect an accidentally retained source.</returns>
    public ThumbnailContent Decode(int reference, int cellPixels, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _sourcePayload[0] = unchecked((byte)reference);
        return new ThumbnailContent(new DecodedImage(1, 1, _sourcePayload));
    }
}
