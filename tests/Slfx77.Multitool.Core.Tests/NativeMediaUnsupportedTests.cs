using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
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
        var cause = new NativeHResultTestException("native message", unchecked((int)code));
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
        Assert.Null(NativeMediaUnsupportedException.TryCreate(4,
            new NativeHResultTestException("error", unchecked((int)code)),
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

    /// <summary>Original operational exception types override broad native category, track and profile refusals.</summary>
    /// <param name="kind">An existing excluded operational failure type.</param>
    [Theory]
    [InlineData("io")]
    [InlineData("corrupt")]
    [InlineData("canceled")]
    [InlineData("denied")]
    [InlineData("memory")]
    public void OperationalExceptionTypesDoNotAdmitFallback(string kind)
    {
        var original = OperationalFailure(kind, TestContext.Current.CancellationToken);

        Assert.Null(NativeMediaUnsupportedException.TryCreate(4, original, "native category"));
        Assert.Null(NativeMediaUnsupportedException.FromTrackStatus(1, original, "unsupported subtype"));
        Assert.Null(NativeMediaUnsupportedException.FromTrackStatus(2, original, "unsupported properties"));
        Assert.Null(NativeMediaUnsupportedException.FromProfileConstraint("output-profile", "profile", original));
    }

    /// <summary>
    ///     Existing path, permission, abort and memory HRESULT exclusions apply to both explicit unsupported track
    ///     statuses.
    /// </summary>
    /// <param name="code">An established operational HRESULT.</param>
    [Theory]
    [InlineData(0x80070002u)]
    [InlineData(0x80070003u)]
    [InlineData(0x80070005u)]
    [InlineData(0x80004004u)]
    [InlineData(0x8007000Eu)]
    public void OperationalHResultsDoNotAdmitTrackStatusFallback(uint code)
    {
        var original = new NativeHResultTestException("original operation failed", unchecked((int)code));

        Assert.Null(NativeMediaUnsupportedException.FromTrackStatus(1, original, "unsupported subtype"));
        Assert.Null(NativeMediaUnsupportedException.FromTrackStatus(2, original, "unsupported properties"));
    }

    /// <summary>
    ///     Explicit unsupported track statuses retain absent or ambiguous native context without fabricating
    ///     missing-codec evidence.
    /// </summary>
    /// <param name="status">The exact unsupported decoder status.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void UnsupportedTrackStatusesRetainStructuredFailure(int status)
    {
        var original =
            new NativeHResultTestException("native media type negotiation failed", unchecked((int)0xC00D36B4));
        var failure = NativeMediaUnsupportedException.FromTrackStatus(status, original, "display");

        Assert.NotNull(failure);
        Assert.Equal(4, failure.NativeErrorCode);
        Assert.Equal(original.HResult, failure.ExtendedErrorCode);
        Assert.Same(original, failure.InnerException);
        Assert.False(failure.IsMissingCodec);
        Assert.Null(failure.ProfileConstraint);
        var withoutContext = NativeMediaUnsupportedException.FromTrackStatus(status, null, "display");
        Assert.NotNull(withoutContext);
        Assert.Equal(4, withoutContext.NativeErrorCode);
        Assert.Null(withoutContext.ExtendedErrorCode);
        Assert.Null(withoutContext.InnerException);
    }

    /// <summary>Contextual inner errors are not promoted into the supplied error's native classification.</summary>
    /// <param name="aggregate">Whether the original outer error groups rather than wraps its contextual cause.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedUnsupportedErrorsDoNotReplaceTheSuppliedFailure(bool aggregate)
    {
        var cause = new NativeHResultTestException("contextual missing codec", unchecked((int)0xC00D5212));
        Exception original = aggregate
            ? new AggregateException("original aggregate", cause)
            : new InvalidOperationException("original operation failed", cause);

        Assert.Null(NativeMediaUnsupportedException.TryCreate(0, original, "display"));
        Assert.Null(NativeMediaUnsupportedException.FromProfileConstraint("output-profile", "profile", original));
        Assert.Same(cause, original.InnerException);
    }

    /// <summary>
    ///     Rejected native errors retain their exact object and cancellation token across the real fallback boundary
    ///     without opening a provider.
    /// </summary>
    /// <param name="kind">An I/O, malformed-input or cancellation failure.</param>
    /// <param name="status">Zero selects the broad native category; one and two select explicit unsupported track statuses.</param>
    [Theory]
    [InlineData("io", 0)]
    [InlineData("io", 1)]
    [InlineData("io", 2)]
    [InlineData("corrupt", 0)]
    [InlineData("corrupt", 1)]
    [InlineData("corrupt", 2)]
    [InlineData("canceled", 0)]
    [InlineData("canceled", 1)]
    [InlineData("canceled", 2)]
    public async Task OperationalClassificationPreservesOriginalFailureAtFallbackBoundary(string kind, int status)
    {
        var token = TestContext.Current.CancellationToken;
        var original = OperationalFailure(kind, token);
        await using var owner = new MediaInputOwner(new NativeMediaRetirementTestResource());
        var provider = new CountingDecliningProvider();
        var providers = new DecodedMediaProviderChain([provider]);
        var input = new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "native-failure.bin"), "original.media");
        var track = new DecodedMediaTrack("native-audio", DecodedMediaKind.Audio, "AAC", true,
            Audio: new DecodedAudioFormat(1000, 1));
        var pending = NativeWaveformDecoderFallback.OpenAsync(input, owner, providers, track, [track],
            async (lease, _) =>
            {
                await lease.DisposeAsync();
                var unsupported = status == 0
                    ? NativeMediaUnsupportedException.TryCreate(4, original, "native category")
                    : NativeMediaUnsupportedException.FromTrackStatus(status, original, "unsupported track");
                throw (Exception?)unsupported ?? original;
            }, token).AsTask();

        var failure = await Record.ExceptionAsync(() => pending);

        Assert.Same(original, failure);
        Assert.Equal(0, provider.OpenCalls);
        if (failure is OperationCanceledException canceled)
        {
            Assert.Equal(token, canceled.CancellationToken);
        }
    }

    /// <summary>Win32 input failures remain the original errors at the actual native-to-provider boundary.</summary>
    /// <param name="code">A documented read, sharing, locking, space, corrupt-file, invalid-data or CRC failure.</param>
    /// <param name="status">Zero selects the broad native category; one and two select explicit unsupported track statuses.</param>
    [Theory]
    [InlineData(0x8007001Eu, 0)]
    [InlineData(0x8007001Eu, 1)]
    [InlineData(0x8007001Eu, 2)]
    [InlineData(0x80070020u, 0)]
    [InlineData(0x80070020u, 1)]
    [InlineData(0x80070020u, 2)]
    [InlineData(0x80070021u, 0)]
    [InlineData(0x80070021u, 1)]
    [InlineData(0x80070021u, 2)]
    [InlineData(0x80070070u, 0)]
    [InlineData(0x80070070u, 1)]
    [InlineData(0x80070070u, 2)]
    [InlineData(0x80070570u, 0)]
    [InlineData(0x80070570u, 1)]
    [InlineData(0x80070570u, 2)]
    [InlineData(0x8007000Du, 0)]
    [InlineData(0x8007000Du, 1)]
    [InlineData(0x8007000Du, 2)]
    [InlineData(0x80070017u, 0)]
    [InlineData(0x80070017u, 1)]
    [InlineData(0x80070017u, 2)]
    public async Task Win32FailuresPreserveOriginalErrorWithoutOpeningProviders(uint code, int status)
    {
        var token = TestContext.Current.CancellationToken;
        var original = new NativeHResultTestException("Original Windows input operation failed.", unchecked((int)code));
        await using var owner = new MediaInputOwner(new NativeMediaRetirementTestResource());
        var provider = new CountingDecliningProvider();
        var providers = new DecodedMediaProviderChain([provider]);
        var input = new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "win32-failure.bin"), "original.media");
        var track = new DecodedMediaTrack("native-audio", DecodedMediaKind.Audio, "AAC", true,
            Audio: new DecodedAudioFormat(1000, 1));
        var pending = NativeWaveformDecoderFallback.OpenAsync(input, owner, providers, track, [track],
            async (lease, _) =>
            {
                await lease.DisposeAsync();
                var unsupported = status == 0
                    ? NativeMediaUnsupportedException.TryCreate(4, original, "native category")
                    : NativeMediaUnsupportedException.FromTrackStatus(status, original, "unsupported track");
                throw (Exception?)unsupported ?? original;
            }, token).AsTask();

        var failure = await Record.ExceptionAsync(() => pending);

        Assert.NotNull(failure);
        Assert.Same(original, failure);
        Assert.Equal(unchecked((int)code), failure.HResult);
        Assert.Equal(0, provider.OpenCalls);
    }

    /// <summary>
    ///     Only failed Win32-facility errors are excluded by the family check, without swallowing adjacent facilities or
    ///     success.
    /// </summary>
    /// <param name="code">A neighboring facility, success-severity value or distinct NT-mapped facility.</param>
    [Theory]
    [InlineData(0x80060020u)]
    [InlineData(0x80080020u)]
    [InlineData(0x00070020u)]
    [InlineData(0x90070020u)]
    public void Win32FamilyMaskRetainsOtherNativeCapabilitySignals(uint code)
    {
        var original = new NativeHResultTestException("Distinct severity or facility.", unchecked((int)code));
        NativeMediaUnsupportedException?[] failures =
        [
            NativeMediaUnsupportedException.TryCreate(4, original, "native category"),
            NativeMediaUnsupportedException.FromTrackStatus(1, original, "unsupported subtype"),
            NativeMediaUnsupportedException.FromTrackStatus(2, original, "unsupported properties")
        ];

        Assert.All(failures, failure =>
        {
            Assert.NotNull(failure);
            Assert.Same(original, failure.InnerException);
            Assert.Equal(original.HResult, failure.ExtendedErrorCode);
            Assert.False(failure.IsMissingCodec);
        });
    }

#pragma warning disable CA2201 // Actual excluded exception types exercise the native classifier rather than substitute HRESULTs.
    /// <summary>Creates the original operational errors already excluded by the contextual profile factory.</summary>
    /// <param name="kind">The concrete original failure type.</param>
    /// <param name="token">The original cancellation identity.</param>
    /// <returns>An unchanged operational exception for classification and fallback-boundary checks.</returns>
    private static Exception OperationalFailure(string kind, CancellationToken token)
    {
        return kind switch
        {
            "io" => new IOException("Original input read failed."),
            "corrupt" => new InvalidDataException("Original media is corrupt."),
            "canceled" => new OperationCanceledException("Original native operation canceled.", token),
            "denied" => new UnauthorizedAccessException("Original input access denied."),
            "memory" => new OutOfMemoryException("Original native resource allocation failed."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
#pragma warning restore CA2201

    /// <summary>Supplies native HRESULTs without constructing exception types reserved for runtime failures.</summary>
    [SuppressMessage("Design", "RCS1194:Implement exception constructors",
        Justification =
            "This private fixture requires an exact message and HRESULT; ordinary constructors are outside its test contract.")]
    [SuppressMessage("Design", "S3871:Exception types should be public",
        Justification =
            "This exception is an implementation detail of one test class and must not become a public API.")]
    private sealed class NativeHResultTestException : Exception
    {
        /// <summary>Retains the exact fixture message and native code for classification and identity assertions.</summary>
        /// <param name="message">The unchanged diagnostic text.</param>
        /// <param name="hresult">The exact native code being classified.</param>
        internal NativeHResultTestException(string message, int hresult) : base(message)
        {
            HResult = hresult;
        }
    }

    /// <summary>Records actual fallback-provider admission while declining without acquiring any decoder or external resource.</summary>
    private sealed class CountingDecliningProvider : IMediaDecoderProvider
    {
        /// <summary>Gets the number of actual fallback admissions.</summary>
        internal int OpenCalls { get; private set; }

        /// <summary>Gets the stable fixture registration identity.</summary>
        public string Id => "must-not-open";

        /// <summary>Records unexpected fallback without opening a decoder or retaining input.</summary>
        /// <param name="input">The existing prepared input, never opened by this fixture.</param>
        /// <param name="cancellationToken">The existing caller token.</param>
        /// <returns>An explicit decline after recording the admission.</returns>
        public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
            CancellationToken cancellationToken = default)
        {
            OpenCalls++;
            return ValueTask.FromResult<IDecodedMediaDecoder?>(null);
        }
    }
}
