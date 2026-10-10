using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Runs real Windows admission and input-retirement checks without constructing a view or graphics surface.</summary>
/// <remarks>The caller owns cancellation, report storage and application lifetime; these checks borrow that context.</remarks>
internal sealed class NativeMediaAdmissionChecks
{
    private readonly string _fixtureDirectory;
    private readonly Action<string, bool, JsonObject?> _check;
    private readonly CancellationToken _token;

    /// <summary>Borrows the existing fixture directory and measured-check sink without starting native work.</summary>
    /// <param name="fixtureDirectory">The existing owned media fixtures, never copied or regenerated here.</param>
    /// <param name="check">The existing receipt callback, which throws when an observed condition fails.</param>
    /// <param name="cancellationToken">The caller's bounded operation lifetime.</param>
    internal NativeMediaAdmissionChecks(string fixtureDirectory, Action<string, bool, JsonObject?> check,
        CancellationToken cancellationToken)
    {
        _fixtureDirectory = Path.GetFullPath(fixtureDirectory);
        ArgumentNullException.ThrowIfNull(check);
        _check = check;
        _token = cancellationToken;
    }

    /// <summary>Uses actual Windows admission while a provider that throws on invocation proves that no fallback was consulted.</summary>
    /// <param name="file">An existing WAV or H.264 fixture already verified by the native probe.</param>
    /// <returns>Completion after prepared-source and input-owner retirement.</returns>
    internal async Task CheckWindowsFirstAsync(string file)
    {
        var path = Fixture(file);
        var provider = new NativeMediaProbeDecoderProvider();
        var owner = new NativeMediaProbeInputOwner(path);
        await using (var prepared = await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(path, file), new MediaInputOwner(owner),
            new DecodedMediaProviderChain([provider]), _token))
        {
            Check(file + "-windows-first-retains-owner", owner.Disposals == 0);
            Check(file + "-windows-first-skips-decoders", provider.Calls == 0);
        }
        Check(file + "-windows-first-releases-owner-once", owner.Disposals == 1);
        CheckReleased(path, file + "-windows-first-releases-file");
    }

    /// <summary>Checks transferred ownership and provider isolation on cancellation before native opening.</summary>
    /// <returns>Completion after cancellation preserves its token and releases the real held input.</returns>
    internal async Task CheckWindowsFirstCancellationAsync()
    {
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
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
    internal async Task CheckWindowsFirstMissingInputAsync()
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
                new MediaInputOwner(owner), new DecodedMediaProviderChain([provider]), _token);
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

    /// <summary>Requires the real Windows-unsupported fixture to reach an empty decoded chain's exact terminal marker.</summary>
    /// <returns>Completion after the transferred input owner closes and the original file reopens exclusively.</returns>
    /// <remarks>A Windows installation admitting this fixture fails this check; no filename or synthetic native result substitutes.</remarks>
    internal async Task CheckCleanDeclineAsync()
    {
        const string file = "unsupported-by-Windows.nut";
        var path = Fixture(file);
        var owner = new NativeMediaProbeInputOwner(path);
        try
        {
            await using var unexpected = await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(path, file),
                new MediaInputOwner(owner), new DecodedMediaProviderChain([]), _token);
            Check("windows-first-clean-decline-required", false);
        }
        catch (MediaDecoderProvidersDeclinedException failure)
            when (failure.IsFinalChainDecline &&
                  !failure.Data.Contains(DecodedMediaProviderChain.CleanupFailureDataKey) &&
                  !failure.Data.Contains(DecodedMediaProviderChain.RetirementDataKey) &&
                  !failure.Data.Contains(WindowsFirstMediaInput.CleanupFailureDataKey) &&
                  !failure.Data.Contains(WindowsFirstMediaInput.RetirementDataKey))
        {
            Check("windows-first-clean-decline-exact-marker", failure.Message == "No registered media decoder is available for 'unsupported-by-Windows.nut'.",
                new JsonObject { ["exception"] = failure.GetType().FullName, ["message"] = failure.Message,
                    ["isFinalChainDecline"] = failure.IsFinalChainDecline });
        }
        Check("windows-first-clean-decline-releases-owner-once", owner.Disposals == 1);
        CheckReleased(path, "windows-first-clean-decline-releases-file");
    }

    /// <summary>Requires awaited cancellation with the exact caller token rather than treating missing output as success.</summary>
    /// <param name="label">The existing stable receipt identifier.</param>
    /// <param name="operation">The actual admission operation using a pre-canceled token.</param>
    /// <param name="token">The exact token which must remain on the cancellation exception.</param>
    /// <returns>Completion after recording the measured cancellation outcome.</returns>
    private async Task ExpectCancellationAsync(string label, Func<Task> operation, CancellationToken token)
    {
        try { await operation(); }
        catch (OperationCanceledException error) { Check(label, error.CancellationToken == token); return; }
        Check(label, false);
    }

    /// <summary>Reopens the original fixture exclusively only after its native operation and owner have returned.</summary>
    /// <param name="path">The unchanged input fixture.</param>
    /// <param name="label">The existing or new retirement assertion identifier.</param>
    private void CheckReleased(string path, string label)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Check(label, stream.Length > 0);
    }

    /// <summary>Resolves only a known fixture basename without preparing or copying media.</summary>
    /// <param name="file">The hard-coded fixture basename.</param>
    /// <returns>The absolute original fixture path.</returns>
    private string Fixture(string file) => Path.Combine(_fixtureDirectory, file);

    /// <summary>Forwards measured conditions to the caller's existing receipt context.</summary>
    /// <param name="name">The invariant assertion identifier.</param>
    /// <param name="passed">The observed condition.</param>
    /// <param name="details">Actual native metadata or failure details, when available.</param>
    private void Check(string name, bool passed, JsonObject? details = null) => _check(name, passed, details);
}
