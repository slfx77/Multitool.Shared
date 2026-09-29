using System.Runtime.InteropServices;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks native codec fallback admission without depending on localized text or installed codecs.</summary>
public sealed class NativeMediaUnsupportedTests
{
    /// <summary>Missing codecs and unsupported byte-stream/media formats retain their original HRESULT and exception.</summary>
    /// <param name="code">One documented Media Foundation unsupported admission code.</param>
    /// <param name="missingCodec">Whether the code specifically identifies a missing decoder.</param>
    [Theory]
    [InlineData(0xC00D5212u, true)]
    [InlineData(0xC00D36C4u, false)]
    [InlineData(0xC00D3E98u, false)]
    public void UnsupportedCodesRetainStructuredFailure(uint code, bool missingCodec)
    {
        var cause = new ExternalException("native message", unchecked((int)code));
        var failure = NativeMediaUnsupportedException.TryCreate(3, cause, "display");
        Assert.NotNull(failure);
        Assert.Equal(cause.HResult, failure.ExtendedErrorCode);
        Assert.Equal(3, failure.NativeErrorCode);
        Assert.Equal(missingCodec, failure.IsMissingCodec);
        Assert.Same(cause, failure.InnerException);
    }

    /// <summary>Noncodec failures remain failures even when a broad native source error accompanies them.</summary>
    /// <param name="code">A path, access, cancellation, memory or ambiguous-invalid-media failure.</param>
    [Theory]
    [InlineData(0x80070002u)]
    [InlineData(0x80070003u)]
    [InlineData(0x80070005u)]
    [InlineData(0x80004004u)]
    [InlineData(0x8007000Eu)]
    [InlineData(0xC00D36B4u)]
    public void OperationalFailuresDoNotAdmitFallback(uint code)
    {
        Assert.Null(NativeMediaUnsupportedException.TryCreate(4, new ExternalException("error", unchecked((int)code)),
            "display"));
    }

    /// <summary>The source-not-supported category can admit fallback while generic decoding and network errors cannot.</summary>
    [Fact]
    public void NativeCategoryDoesNotTreatEveryFailureAsMissingCodec()
    {
        Assert.NotNull(NativeMediaUnsupportedException.TryCreate(4, null, "unsupported"));
        Assert.Null(NativeMediaUnsupportedException.TryCreate(3, null, "decoder failed"));
        Assert.Null(NativeMediaUnsupportedException.TryCreate(2, null, "network failed"));
        Assert.Null(NativeMediaUnsupportedException.TryCreate(1, null, "aborted"));
    }
}
