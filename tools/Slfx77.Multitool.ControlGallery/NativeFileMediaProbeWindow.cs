using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using Windows.Foundation;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks real native file metadata, timed video posters and input retirement with tiny owned fixtures.</summary>
/// <remarks>The launcher must enforce a process deadline; a timeout never substitutes for successful native drain.</remarks>
internal sealed class NativeFileMediaProbeWindow : Window, IAsyncDisposable
{
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private readonly string _reportPath;
    private readonly string _fixtureDirectory;
    private readonly bool _audioArtworkOnly;
    private readonly ContentControl _root = new() { Padding = new Thickness(16) };
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(90));
    private readonly JsonArray _checks = [];
    private readonly List<string> _failures = [];
    private Task? _run;
    private bool _completed;
    private bool _released;
    private bool _ffmpegFallbackRequested;
    private bool _ffmpegFallbackCompleted;
    private bool _lateFallbackCompleted;

    /// <summary>Reserves fresh evidence and starts the opt-in checks after the native dispatcher mounts.</summary>
    /// <param name="reportPath">A new JSON receipt in an existing output directory.</param>
    /// <param name="fixtureDirectory">The small owned WAV and changing-color MP4 fixture directory.</param>
    /// <param name="audioArtworkOnly">Runs the embedded audio artwork fixture route instead of the existing video checks.</param>
    internal NativeFileMediaProbeWindow(string reportPath, string fixtureDirectory, bool audioArtworkOnly = false)
    {
        _reportPath = Path.GetFullPath(reportPath);
        _fixtureDirectory = Path.GetFullPath(fixtureDirectory);
        _audioArtworkOnly = audioArtworkOnly;
        using (File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _root.Content = new TextBlock { Text = audioArtworkOnly
            ? "Checking native audio artwork, caching and input retirement."
            : "Checking native media metadata and bounded video posters." };
        Content = _root;
        Title = "Native file media probe";
        AppWindow.Resize(new SizeInt32(560, 180));
        _lifetime = new(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs once and uses the production lifetime to close after all native work returns.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The native loaded event.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Checks admitted tracks, bounded poster timing, explicit failures and pre-canceled requests.</summary>
    /// <returns>Completion of the focused observations before normal shutdown.</returns>
    private async Task RunAsync()
    {
        try
        {
            if (_audioArtworkOnly)
            {
                await new NativeAudioArtworkProbe(_reportPath, _fixtureDirectory, Check).RunAsync(_shutdown.Token);
                _completed = true;
                return;
            }
            await CheckMetadataAsync("tone.wav", 1.25, 1, 0);
            await CheckMetadataAsync("short.mp4", 4, 1, 1);
            await CheckMetadataAsync("capped.mp4", 20, 0, 1);
            await CheckPosterAsync("short.mp4", "ten-percent", 0.4);
            await CheckPosterAsync("capped.mp4", "one-second-cap", 1);
            var audioPath = Fixture("tone.wav");
            var audioPoster = await NativeFileVideoPoster.ReadAsync(audioPath, 64, _shutdown.Token);
            Check("audio-has-no-video-poster", audioPoster is null);
            CheckReleased(audioPath, "audio-poster-releases-input");
            await CheckFailureAsync("malformed.mp4");
            await CheckFailureAsync("unsupported.txt");
            await CheckCancellationAsync();
            await CheckWindowsFirstAsync("tone.wav");
            await CheckWindowsFirstAsync("short.mp4");
            await CheckWindowsFirstCancellationAsync();
            await CheckWindowsFirstMissingInputAsync();
            if (File.Exists(Fixture("unsupported-by-Windows.nut")))
            {
                await CheckFfmpegFallbackAsync();
                await NativeMediaLateFallbackProbe.RunAsync(_root, Fixture("tone.wav"), Check, _shutdown.Token);
                _lateFallbackCompleted = true;
            }
            _completed = true;
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Verifies independently authored duration, actual track count and source display dimensions.</summary>
    /// <param name="file">The exact fixture filename.</param>
    /// <param name="seconds">The synthetic source duration.</param>
    /// <param name="audioTracks">The authored audio track count.</param>
    /// <param name="videoTracks">The authored video track count.</param>
    /// <returns>Completion after the native metadata owner has returned and released its input.</returns>
    private async Task CheckMetadataAsync(string file, double seconds, int audioTracks, int videoTracks)
    {
        var path = Fixture(file);
        var metadata = await NativeFileMediaProbe.ReadAsync(path, _shutdown.Token);
        Check(file + "-tracks-and-duration", metadata.Duration is { } duration &&
            Math.Abs(duration.TotalSeconds - seconds) <= 0.1 && metadata.AudioTrackCount == audioTracks &&
            metadata.VideoTrackCount == videoTracks,
            new JsonObject { ["durationSeconds"] = metadata.Duration?.TotalSeconds,
                ["audioTracks"] = metadata.AudioTrackCount, ["videoTracks"] = metadata.VideoTrackCount,
                ["width"] = metadata.VideoWidth, ["height"] = metadata.VideoHeight });
        Check(file + "-display-geometry", videoTracks == 0
            ? metadata.VideoWidth is null && metadata.VideoHeight is null
            : metadata.VideoWidth == 160 && metadata.VideoHeight == 90);
        CheckReleased(path, file + "-metadata-releases-input");
    }

    /// <summary>Checks green pixels at the authored target while both the first and incorrectly late frames are different colors.</summary>
    /// <param name="file">The changing-color MP4 fixture.</param>
    /// <param name="label">The independently exercised poster-time policy.</param>
    /// <param name="expectedSeconds">The accepted default time derived from the known source duration.</param>
    /// <returns>Completion after bounded pixels are saved and the native input is released.</returns>
    private async Task CheckPosterAsync(string file, string label, double expectedSeconds)
    {
        var path = Fixture(file);
        var image = await NativeFileVideoPoster.ReadAsync(path, 64, _shutdown.Token);
        Check(label + "-poster-exists", image is not null);
        Check(label + "-bounded-pixels", image!.Width is > 0 and <= 64 && image.Height is > 0 and <= 64 &&
            image.Pixels.Length == image.Width * image.Height * 4 && Math.Abs(image.Width / (double)image.Height - 16.0 / 9) < 0.1,
            new JsonObject { ["width"] = image.Width, ["height"] = image.Height, ["bytes"] = image.Pixels.Length });
        var center = image.Pixels.Slice((image.Height / 2 * image.Width + image.Width / 2) * 4, 4).ToArray();
        Check(label + "-green-at-authored-time", center[0] < 60 && center[1] > 160 && center[2] < 60 && center[3] == 255,
            new JsonObject { ["expectedSeconds"] = expectedSeconds, ["red"] = center[0], ["green"] = center[1],
                ["blue"] = center[2], ["alpha"] = center[3], ["pixelsSha256"] = Convert.ToHexStringLower(SHA256.HashData(image.Pixels.Span)) });
        await PngExporter.SavePngAsync(image, Path.Combine(Path.GetDirectoryName(_reportPath)!, label + ".png"), false, _shutdown.Token);
        CheckReleased(path, label + "-poster-releases-input");
    }

    /// <summary>Requires malformed and unsupported media to report an explicit expected input failure and release native handles.</summary>
    /// <param name="file">The owned invalid media fixture.</param>
    /// <returns>Completion of metadata and poster failure observations.</returns>
    private async Task CheckFailureAsync(string file)
    {
        var path = Fixture(file);
        await ExpectInputFailureAsync(file + "-metadata-failure", async () => { _ = await NativeFileMediaProbe.ReadAsync(path, _shutdown.Token); });
        CheckReleased(path, file + "-metadata-failure-releases-input");
        await ExpectInputFailureAsync(file + "-poster-failure", async () => { _ = await NativeFileVideoPoster.ReadAsync(path, 64, _shutdown.Token); });
        CheckReleased(path, file + "-poster-failure-releases-input");
    }

    /// <summary>Checks cancellation before entry without claiming deterministic mid-decode cancellation coverage.</summary>
    /// <returns>Completion after both canceled operations have returned and the input can be exclusively opened.</returns>
    private async Task CheckCancellationAsync()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var path = Fixture("short.mp4");
        await ExpectCancellationAsync("metadata-pre-cancellation",
            async () => { _ = await NativeFileMediaProbe.ReadAsync(path, canceled.Token); }, canceled.Token);
        CheckReleased(path, "metadata-cancellation-releases-input");
        await ExpectCancellationAsync("poster-pre-cancellation",
            async () => { _ = await NativeFileVideoPoster.ReadAsync(path, 64, canceled.Token); }, canceled.Token);
        CheckReleased(path, "poster-cancellation-releases-input");
    }

    /// <summary>Uses actual Windows admission while a provider that throws on invocation proves that no fallback was consulted.</summary>
    /// <param name="file">An existing WAV or H.264 fixture already verified by the native probe.</param>
    /// <returns>Completion after prepared-source and input-owner retirement.</returns>
    private async Task CheckWindowsFirstAsync(string file)
    {
        var path = Fixture(file);
        var provider = new NativeMediaProbeDecoderProvider();
        var owner = new NativeMediaProbeInputOwner(path);
        await using (var prepared = await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(path, file), new MediaInputOwner(owner),
            new DecodedMediaProviderChain([provider]), _shutdown.Token))
        {
            Check(file + "-windows-first-retains-owner", owner.Disposals == 0);
            Check(file + "-windows-first-skips-decoders", provider.Calls == 0);
        }
        Check(file + "-windows-first-releases-owner-once", owner.Disposals == 1);
        CheckReleased(path, file + "-windows-first-releases-file");
    }

    /// <summary>Checks transferred ownership and provider isolation on cancellation before native opening.</summary>
    /// <returns>Completion after cancellation preserves its token and releases the real held input.</returns>
    private async Task CheckWindowsFirstCancellationAsync()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var path = Fixture("tone.wav");
        var provider = new NativeMediaProbeDecoderProvider();
        var owner = new NativeMediaProbeInputOwner(path);
        await ExpectCancellationAsync("windows-first-pre-cancellation", async () =>
        {
            await using var unexpected = await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(path, "tone.wav"),
                new MediaInputOwner(owner), new DecodedMediaProviderChain([provider]), canceled.Token);
        }, canceled.Token);
        Check("windows-first-cancellation-skips-decoders", provider.Calls == 0);
        Check("windows-first-cancellation-releases-owner-once", owner.Disposals == 1);
        CheckReleased(path, "windows-first-cancellation-releases-file");
    }

    /// <summary>Requires a missing native input to remain an operational error without invoking another codec provider.</summary>
    /// <returns>Completion after the independently retained source-owner handle is released.</returns>
    private async Task CheckWindowsFirstMissingInputAsync()
    {
        const string missingName = "missing-input.native-probe";
        var missing = Fixture(missingName);
        if (File.Exists(missing)) throw new InvalidOperationException("The missing-input fixture path unexpectedly exists.");
        var retainedPath = Fixture("tone.wav");
        var owner = new NativeMediaProbeInputOwner(retainedPath);
        var provider = new NativeMediaProbeDecoderProvider();
        try
        {
            await using var unexpected = await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(missing, missingName),
                new MediaInputOwner(owner), new DecodedMediaProviderChain([provider]), _shutdown.Token);
            Check("windows-first-missing-file-is-operational", false);
        }
        catch (Exception error) when (error is not NativeMediaUnsupportedException &&
            (error.HResult is unchecked((int)0x80070002) or unchecked((int)0x80070003) ||
             error.InnerException?.HResult is unchecked((int)0x80070002) or unchecked((int)0x80070003)))
        {
            Check("windows-first-missing-file-is-operational", true,
                new JsonObject { ["exception"] = error.GetType().FullName, ["hresult"] = error.HResult,
                    ["extendedHresult"] = error.InnerException?.HResult });
        }
        Check("windows-first-missing-file-skips-decoders", provider.Calls == 0);
        Check("windows-first-missing-file-releases-owner-once", owner.Disposals == 1);
        CheckReleased(retainedPath, "windows-first-missing-file-releases-held-owner");
    }

    /// <summary>Exercises real FFmpeg fallback only when the explicitly optional native-unsupported NUT fixture is supplied.</summary>
    /// <returns>Completion after a real native player opens the prepared decoded source and all input owners drain.</returns>
    private async Task CheckFfmpegFallbackAsync()
    {
        _ffmpegFallbackRequested = true;
        const string file = "unsupported-by-Windows.nut";
        var path = Fixture(file);
        var owner = new NativeMediaProbeInputOwner(path);
        var provider = new NativeMediaProbeDecoderProvider(new FfmpegDecoderProvider());
        await using (var prepared = await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(path, file), new MediaInputOwner(owner),
            new DecodedMediaProviderChain([provider]), _shutdown.Token))
        {
            Check("ffmpeg-fallback-provider-called-once", provider.Calls == 1);
            Check("ffmpeg-fallback-retains-input-owner", owner.Disposals == 0);
            await CheckPreparedDecodedSourceAsync(prepared);
        }
        Check("ffmpeg-fallback-releases-owner-once", owner.Disposals == 1);
        CheckReleased(path, "ffmpeg-fallback-releases-input");
        _ffmpegFallbackCompleted = true;
    }

    /// <summary>Opens a decoded prepared source through an actual muted MediaPlayer without inventing a substitute playback bridge.</summary>
    /// <param name="prepared">The source returned by Windows-first preparation after real fallback admission.</param>
    /// <returns>Completion after native opening and player detachment, before the caller releases the prepared bridge.</returns>
    private async Task CheckPreparedDecodedSourceAsync(PreparedMediaInput prepared)
    {
        using var player = new MediaPlayer { AutoPlay = false, IsMuted = true, Volume = 0 };
        player.CommandManager.IsEnabled = false;
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        TypedEventHandler<MediaPlayer, object> onOpened = (_, _) => opened.TrySetResult();
        TypedEventHandler<MediaPlayer, MediaPlayerFailedEventArgs> onFailed = (_, error) =>
            opened.TrySetException(new InvalidDataException("Prepared FFmpeg source failed native admission: " + error.ErrorMessage,
                error.ExtendedErrorCode));
        player.MediaOpened += onOpened;
        player.MediaFailed += onFailed;
        try
        {
            player.Source = prepared.Source;
            await opened.Task.WaitAsync(_shutdown.Token);
            Check("ffmpeg-fallback-native-bridge-opens", player.PlaybackSession.NaturalVideoWidth > 0 &&
                player.PlaybackSession.NaturalVideoHeight > 0,
                new JsonObject { ["width"] = player.PlaybackSession.NaturalVideoWidth,
                    ["height"] = player.PlaybackSession.NaturalVideoHeight });
        }
        finally
        {
            player.MediaOpened -= onOpened;
            player.MediaFailed -= onFailed;
            player.Source = null;
        }
    }

    /// <summary>Accepts only input/codec failures; programming and shutdown errors remain failures of the probe.</summary>
    /// <param name="label">The stable receipt identifier.</param>
    /// <param name="operation">One fully awaited native input operation.</param>
    /// <returns>Completion after recording the actual expected exception.</returns>
    private async Task ExpectInputFailureAsync(string label, Func<Task> operation)
    {
        try { await operation(); }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or COMException)
        {
            Check(label, true, new JsonObject { ["exception"] = error.GetType().FullName, ["hresult"] = error.HResult,
                ["message"] = error.Message });
            return;
        }
        Check(label, false);
    }

    /// <summary>Requires an awaited cancellation result instead of accepting missing output as cancellation.</summary>
    /// <param name="label">The stable receipt identifier.</param>
    /// <param name="token">The exact canceled caller token that must be preserved by the operation.</param>
    /// <param name="operation">One operation with an already canceled caller token.</param>
    /// <returns>Completion of the cancellation observation.</returns>
    private async Task ExpectCancellationAsync(string label, Func<Task> operation, CancellationToken token)
    {
        try { await operation(); }
        catch (OperationCanceledException error) { Check(label, error.CancellationToken == token); return; }
        Check(label, false);
    }

    /// <summary>Opens a fixture exclusively immediately after return, checking actual native handle retirement.</summary>
    /// <param name="path">The unchanged input file.</param>
    /// <param name="label">The retirement assertion identifier.</param>
    private void CheckReleased(string path, string label)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Check(label, stream.Length > 0);
    }

    /// <summary>Resolves one known fixture basename without creating or copying media payloads.</summary>
    /// <param name="file">A hard-coded fixture basename.</param>
    /// <returns>The local absolute fixture path.</returns>
    private string Fixture(string file) => Path.Combine(_fixtureDirectory, file);

    /// <summary>Records a measured condition and fails immediately if the native behavior differs.</summary>
    /// <param name="name">The stable assertion identifier.</param>
    /// <param name="passed">The actual condition.</param>
    /// <param name="details">Optional actual metadata, pixels or exception information.</param>
    private void Check(string name, bool passed, JsonObject? details = null)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed, ["details"] = details });
        if (!passed) throw new InvalidOperationException("Native file media probe failed: " + name);
    }

    /// <summary>Retains an unexpected runtime or cleanup error for final evidence.</summary>
    /// <param name="error">The actual failure.</param>
    private void ReportFailure(Exception error) => _failures.Add(error.ToString());

    /// <summary>Cancels observations and awaits every started operation before allowing normal window retirement.</summary>
    /// <returns>Completion only after all native calls have returned.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _root.Loaded -= OnLoaded;
        _shutdown.Cancel();
        if (_run is not null) await _run;
        _shutdown.Dispose();
        _released = true;
    }

    /// <summary>Writes terminal evidence only after actual native closure and owner retirement.</summary>
    /// <param name="sender">The closed probe window.</param>
    /// <param name="args">The real native close event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        var report = new { probe = _audioArtworkOnly ? "native-audio-artwork" : "native-file-media",
            completed = _completed, released = _released, windowClosed = true,
            passed = _completed && _released && _failures.Count == 0, checks = _checks, failures = _failures,
            optionalFfmpegFallback = new { requested = _ffmpegFallbackRequested, completed = _ffmpegFallbackCompleted },
            optionalLateFallback = new { requested = _ffmpegFallbackRequested, completed = _lateFallbackCompleted,
                failureDelivery = "opt-in reflection injection after real Windows opening" },
            limitations = _audioArtworkOnly
                ? ["Synthetic MP3 with PNG ID3v2.3 artwork only; installed Windows thumbnail handlers determine coverage",
                    "Pre-canceled requests; no deterministic mid-extraction cancellation injection",
                    "Persistent cache publication and repeated readback; native handler invocation count is not observed",
                    "No audible playback, broad codec, private corpus or consumer adoption claim"]
                : new[] { "Synthetic native PCM/H.264/AAC only", "Pre-canceled requests; no deterministic mid-decode cancellation injection",
                "Late native failures are explicitly injected; real FFmpeg/native replacement is observed when requested",
                "No broad codec, private corpus or consumer adoption claim" } };
        File.WriteAllText(_reportPath, JsonSerializer.Serialize(report, ReportOptions));
        if (_audioArtworkOnly && (!_completed || !_released || _failures.Count != 0)) Environment.ExitCode = 1;
    }

    /// <summary>Uses the same idempotent native window lifetime for explicit application retirement.</summary>
    /// <returns>The existing retained owner-cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
