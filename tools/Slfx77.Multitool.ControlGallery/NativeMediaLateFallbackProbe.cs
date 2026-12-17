using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Injects opt-in late native errors after real Windows opening and observes the production session's recovery.</summary>
/// <remarks>Failure injection uses reflection only here. Windows admission, FFmpeg decoding, native replacement,
/// presentation departure and retained-file ownership remain their real production implementations.</remarks>
internal static class NativeMediaLateFallbackProbe
{
    private static readonly MethodInfo HandleMediaFailure = typeof(NativeMediaSession).GetMethod(
        "HandleMediaFailure", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMethodException(typeof(NativeMediaSession).FullName, "HandleMediaFailure");

    /// <summary>Exercises replacement, pane departure and canceled preparation against the same small owned audio fixture.</summary>
    /// <param name="host">The existing mounted gallery content host.</param><param name="path">The unchanged tone.wav fixture.</param>
    /// <param name="check">The parent receipt writer, which throws on a failed measured condition.</param>
    /// <param name="token">The bounded opt-in probe lifetime.</param>
    /// <returns>Completion only after each session and its exact input owner have retired.</returns>
    internal static async Task RunAsync(ContentControl host, string path, Action<string, bool, JsonObject?> check,
        CancellationToken token)
    {
        await RunScenarioAsync(host, path, "recover", false, false, check, token);
        await RunScenarioAsync(host, path, "depart", true, false, check, token);
        await RunScenarioAsync(host, path, "cancel", true, true, check, token);
        await RunDiscardedCleanupRetryAsync(path, check, token);
    }

    /// <summary>Exercises public shutdown retry for a late unadopted real input with one declared cleanup fault.</summary>
    /// <param name="path">The existing unchanged tone fixture retained through a real read handle.</param>
    /// <param name="check">The enclosing native probe's assertion and receipt writer.</param>
    /// <param name="token">The bounded opt-in probe lifetime.</param>
    private static async Task RunDiscardedCleanupRetryAsync(string path, Action<string, bool, JsonObject?> check,
        CancellationToken token)
    {
        using var preview = new NativeMediaPreview { IsAudioOnly = true, Volume = 0 };
        var session = new NativeMediaSession(preview);
        var owner = new NativeMediaProbeInputOwner(path);
        var marker = new IOException("Declared unadopted-input cleanup failure; no operating-system fault is claimed.");
        var failing = new NativeMediaFinalDeclineProbeFailureOwner(owner, marker);
        PreparedMediaInput? local = null;
        var factoryCalls = 0;
        var returned = new TaskCompletionSource<PreparedMediaInput>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            local = PreparedMediaInput.FromFile(path, failing);
            var preparing = session.ReplaceAsync(_ =>
            {
                factoryCalls++;
                return returned.Task;
            }, cancellationToken: token);
            check("late-native-unadopted-factory-entered", factoryCalls == 1, null);
            var shutdown = session.DisposeAsync().AsTask();
            returned.SetResult(local);
            local = null;
            await ((Task)preparing).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                                                 ConfigureAwaitOptions.SuppressThrowing);
            await shutdown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                                          ConfigureAwaitOptions.SuppressThrowing);
            check("late-native-unadopted-cleanup-retained", preparing.IsFaulted && shutdown.IsFaulted &&
                preparing.Exception!.Flatten().InnerExceptions.Contains(marker) &&
                shutdown.Exception!.Flatten().InnerExceptions.Contains(marker) && failing.Attempts == 1 &&
                owner.Disposals == 0 && session.Player is null && IsHeld(path),
                new JsonObject { ["injectedCleanupFailure"] = true, ["realNativeFailureObserved"] = false });

            await session.RetryInputCleanupAsync().WaitAsync(token);
            check("late-native-unadopted-public-retry", failing.Attempts == 2 && owner.Disposals == 1 &&
                factoryCalls == 1 && session.Player is null && shutdown.IsFaulted &&
                ReferenceEquals(shutdown, session.DisposeAsync().AsTask()), null);
            await session.RetryInputCleanupAsync().WaitAsync(token);
            check("late-native-unadopted-no-cleanup-replay", failing.Attempts == 2 && owner.Disposals == 1, null);
            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            check("late-native-unadopted-file-reopens", exclusive.Length > 0, null);
        }
        finally
        {
            var shutdown = session.DisposeAsync().AsTask();
            try
            {
                if (local is not null && factoryCalls != 0)
                {
                    // A failed assertion must still settle the admitted factory before draining shutdown.
                    returned.TrySetResult(local);
                    local = null;
                }
                else
                {
                    returned.TrySetCanceled();
                }
                if (local is not null)
                {
                    try { await local.DisposeAsync(); }
                    catch (AggregateException error) when (error.Flatten().InnerExceptions.Contains(marker))
                    {
                        await local.DisposeAsync();
                    }
                }
                await shutdown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext |
                                              ConfigureAwaitOptions.SuppressThrowing);
                await session.RetryInputCleanupAsync();
            }
            finally { await owner.DisposeAsync(); }
        }
    }

    /// <summary>Runs one real native session with an explicit gate around a counted actual FFmpeg provider.</summary>
    /// <param name="host">The mounted content host.</param><param name="path">The same retained audio file.</param>
    /// <param name="scenario">A stable receipt suffix.</param><param name="depart">Whether to hide the pane during preparation.</param>
    /// <param name="cancel">Whether to cancel the source while the provider is gated.</param>
    /// <param name="check">The existing receipt writer.</param><param name="token">The outer probe deadline.</param>
    /// <returns>Completion after verified retirement, restoring the prior host content even on failure.</returns>
    private static async Task RunScenarioAsync(ContentControl host, string path, string scenario, bool depart, bool cancel,
        Action<string, bool, JsonObject?> check, CancellationToken token)
    {
        var prefix = "late-native-" + scenario + "-";
        using var sourceLifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var preview = new NativeMediaPreview { IsAudioOnly = true, Volume = 0 };
        await using var session = new NativeMediaSession(preview);
        var previousContent = host.Content;
        var owner = new NativeMediaProbeInputOwner(path);
        var inputOwner = new MediaInputOwner(owner);
        var ownsInput = true;
        PreparedMediaInput? prepared = null;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gateRetired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var actualFfmpeg = new NativeMediaProbeDecoderProvider(new FfmpegDecoderProvider());
        string? fallbackPath = null;
        var provider = new NativeMediaProbeDecoderProvider(actualFfmpeg, async (input, cancellation) =>
        {
            fallbackPath = input.PreparedPath;
            entered.TrySetResult();
            try { await release.Task.WaitAsync(cancellation).ConfigureAwait(false); }
            finally { gateRetired.TrySetResult(); }
        });
        var reported = new List<Exception>();
        EventHandler<Exception> onFailure = (_, error) => reported.Add(error);
        session.FailureReported += onFailure;
        try
        {
            host.Content = preview;
            await WaitUntilAsync(() => preview.IsLoaded && preview.IsPresentationActive, token);
            var mediaInput = new MediaDecoderInput(path, Path.GetFileName(path));
            ownsInput = false;
            prepared = await WindowsFirstMediaInput.CreateAsync(mediaInput,
                inputOwner, new DecodedMediaProviderChain([provider]), sourceLifetime.Token);
            await session.ReplaceAsync(_ =>
            {
                var input = prepared ?? throw new InvalidOperationException("Late-fallback fixture input already transferred.");
                prepared = null;
                return Task.FromResult(input);
            }, cancellationToken: sourceLifetime.Token);
            var original = session.Player ?? throw new InvalidOperationException("Real Windows input was not adopted.");
            await WaitUntilAsync(() => IsOpened(original), token);
            check(prefix + "windows-first-opens-without-provider", provider.Calls == 0 && actualFfmpeg.Calls == 0 &&
                owner.Disposals == 0 && IsHeld(path), new JsonObject { ["durationSeconds"] = original.PlaybackSession.NaturalDuration.TotalSeconds });

            Exception? operational = null;
            if (!depart)
            {
                operational = new IOException("Opt-in injected operational failure; no real Windows I/O failure is claimed.");
                Inject(session, original, operational);
                check(prefix + "operational-error-does-not-fallback", provider.Calls == 0 && reported.Contains(operational) &&
                    ReferenceEquals(original, session.Player), InjectionDetails("IOException"));
            }
            else
            {
                session.Play();
                await WaitUntilAsync(() => original.PlaybackSession.PlaybackState == MediaPlaybackState.Playing, token);
            }

            var unsupported = NativeMediaUnsupportedException.TryCreate(4,
                new NativeMediaProbeFailure("Opt-in injected missing codec.", unchecked((int)0xC00D5212)),
                "Opt-in injected late native codec failure; Windows admitted this same fixture successfully.")
                ?? throw new InvalidOperationException("The fixture's structured missing-codec injection was not classified.");
            Inject(session, original, unsupported);
            Inject(session, original, unsupported);
            await entered.Task.WaitAsync(token);
            check(prefix + "fallback-keeps-exact-input", provider.Calls == 1 && actualFfmpeg.Calls == 0 &&
                fallbackPath == path && owner.Disposals == 0 && IsHeld(path), InjectionDetails("NativeMediaUnsupportedException"));

            if (depart)
            {
                preview.Visibility = Visibility.Collapsed;
                await WaitUntilAsync(() => !preview.IsPresentationActive, token);
            }
            if (cancel)
            {
                await sourceLifetime.CancelAsync();
                await session.ClearAsync();
                await gateRetired.Task.WaitAsync(token);
                preview.Visibility = Visibility.Visible;
                await WaitUntilAsync(() => preview.IsPresentationActive, token);
                Inject(session, original, unsupported);
                check(prefix + "canceled-gate-drains-without-adoption", session.Player is null && provider.Calls == 1 &&
                    actualFfmpeg.Calls == 0 && gateRetired.Task.IsCompleted, new JsonObject { ["providerCalls"] = provider.Calls });
            }
            else
            {
                release.TrySetResult();
                await WaitUntilAsync(() => session.Player is { } player && !ReferenceEquals(player, original) && IsOpened(player), token);
                var replacement = session.Player!;
                check(prefix + "real-decoded-native-player-opens", actualFfmpeg.Calls == 1 && owner.Disposals == 0 &&
                    IsHeld(path), new JsonObject { ["durationSeconds"] = replacement.PlaybackSession.NaturalDuration.TotalSeconds,
                        ["providerCalls"] = provider.Calls, ["ffmpegCalls"] = actualFfmpeg.Calls });
                if (depart)
                {
                    preview.Visibility = Visibility.Visible;
                    await WaitUntilAsync(() => preview.IsPresentationActive, token);
                    // Observe beyond queued restoration callbacks rather than treating initial Paused as sufficient.
                    await Task.Delay(250, token);
                    check(prefix + "return-does-not-resurrect-playback", replacement.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
                        replacement.PlaybackSession.Position == TimeSpan.Zero, new JsonObject { ["observationMilliseconds"] = 250,
                            ["positionSeconds"] = replacement.PlaybackSession.Position.TotalSeconds,
                            ["state"] = replacement.PlaybackSession.PlaybackState.ToString() });
                }
                Inject(session, original, unsupported);
                check(prefix + "duplicate-and-stale-errors-do-not-repeat-provider", provider.Calls == 1 && actualFfmpeg.Calls == 1 &&
                    ReferenceEquals(session.Player, replacement), null);
                await session.ClearAsync();
            }
            await session.ClearAsync();
            var unexpectedFailures = reported.Where(error => !ReferenceEquals(error, operational) && !ReferenceEquals(error, unsupported)).ToArray();
            if (unexpectedFailures.Length > 0) throw new AggregateException("Unexpected native failure during late-fallback fixture.", unexpectedFailures);
            check(prefix + "final-owner-released-once", owner.Disposals == 1 && session.Player is null, null);
            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            check(prefix + "file-reopens-exclusively", exclusive.Length > 0, null);
        }
        finally
        {
            session.FailureReported -= onFailure;
            await sourceLifetime.CancelAsync();
            try { await session.ClearAsync(); }
            finally
            {
                try
                {
                    if (prepared is not null) await prepared.DisposeAsync();
                    if (ownsInput) await inputOwner.DisposeAsync();
                }
                finally { host.Content = previousContent; }
            }
        }
    }

    /// <summary>Invokes only the existing private production failure handler, without adding a test-only playback entry point.</summary>
    /// <param name="session">The real owning native session.</param><param name="player">The exact original or stale native player.</param>
    /// <param name="failure">The explicitly injected structured error.</param>
    internal static void Inject(NativeMediaSession session, MediaPlayer player, Exception failure)
    {
        try { HandleMediaFailure.Invoke(session, [player, failure]); }
        catch (TargetInvocationException error) when (error.InnerException is { } inner)
        { ExceptionDispatchInfo.Capture(inner).Throw(); throw; }
    }

    /// <summary>Requires a settled actual native session with the known positive fixture duration.</summary>
    /// <param name="player">The borrowed real player.</param><returns>Whether native opening completed.</returns>
    private static bool IsOpened(MediaPlayer player) => player.PlaybackSession.NaturalDuration > TimeSpan.Zero &&
        player.PlaybackSession.PlaybackState is MediaPlaybackState.Paused or MediaPlaybackState.Playing;

    /// <summary>Checks that a real read-only owner still prevents exclusive replacement of the same fixture.</summary>
    /// <param name="path">The unchanged fixture path.</param><returns>True only while an incompatible native/owner handle remains.</returns>
    private static bool IsHeld(string path)
    {
        try { using var unexpected = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
        catch (IOException error) when (error.HResult == unchecked((int)0x80070020)) { return true; }
    }

    /// <summary>Lets native dispatcher events settle while retaining the caller's bounded overall fixture deadline.</summary>
    /// <param name="condition">An observation made only on the owning dispatcher.</param><param name="token">The overall deadline.</param>
    /// <returns>Completion after the condition is actually observed.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken token)
    {
        while (!condition()) await Task.Delay(20, token);
    }

    /// <summary>Makes the receipt distinguish injected failure delivery from real codec absence on this machine.</summary>
    /// <param name="failureType">The injected exception category.</param><returns>Explicit evidence limitations for this check.</returns>
    private static JsonObject InjectionDetails(string failureType) => new()
    {
        ["injectedFailureType"] = failureType,
        ["delivery"] = "reflection:NativeMediaSession.HandleMediaFailure after real Windows opening",
        ["realNativeFailureObserved"] = false
    };
}
