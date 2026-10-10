using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks the production single-use fallback request without constructing a view or playing media.</summary>
/// <remarks>
/// Reflection exposes only the existing internal request boundary. Windows admission, owning leases,
/// provider-origin rules, prepared sources and retryable retirement are their production implementations.
/// Controlled failures qualify that boundary, not late player events or Neversoft conversion fidelity.
/// </remarks>
/// <param name="fixtureDirectory">The existing unchanged tone.wav fixture directory.</param>
/// <param name="check">The terminal receipt writer, which rejects a failed observation.</param>
/// <param name="token">The bounded diagnostic lifetime.</param>
internal sealed class NativeMediaFinalDeclineProbe(
    string fixtureDirectory, Action<string, bool, JsonObject?> check, CancellationToken token)
{
#pragma warning disable S3011 // Fixed production type and internal boundary; no input controls reflection or access.
    private static readonly MethodInfo CreateRequest = typeof(PreparedMediaInput).GetMethod(
        "TryCreateFallbackRequest", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMethodException(typeof(PreparedMediaInput).FullName, "TryCreateFallbackRequest");
#pragma warning restore S3011

    private readonly string _path = Path.Combine(Path.GetFullPath(fixtureDirectory), "tone.wav");

    /// <summary>Runs independent lifecycle scenarios sequentially over the unchanged small WAV fixture.</summary>
    /// <returns>Completion after every admitted request and returned source has retired.</returns>
    internal async Task RunAsync()
    {
        await CheckRetainedSuccessAsync();
        await CheckNullAsync();
        await CheckCallbackFailureAsync();
        await CheckProviderFailureAsync();
        await CheckNestedDeclineAsync();
        await CheckCanceledCallbackAsync();
        await CheckPreCancellationAsync();
        await CheckUnusedAsync();
        await CheckRetryAsync();
    }

    /// <summary>Transfers the callback lease into a real prepared source and checks single-use admission.</summary>
    private async Task CheckRetainedSuccessAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        var calls = 0;
        var originalInput = new MediaDecoderInput(_path, "tone.wav");
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([]),
            (context, lease, cancellation) =>
            {
                try
                {
                    calls++;
                    cancellation.ThrowIfCancellationRequested();
                    Check("success-exact-context", ReferenceEquals(context.Input, originalInput) && context.Input.PreparedPath == _path &&
                        context.Input.OriginalFileName == "tone.wav" && context.Decline.IsFinalChainDecline &&
                        context.NativeTracks is null && context.NativeSelection is null);
                    Check("success-input-survives-native-retirement", owner.Disposals == 0 && Held());
                    return Task.FromResult<PreparedMediaInput?>(PreparedMediaInput.FromFile(_path, lease));
                }
                catch (Exception error) { return ReleaseAndFailAsync(lease, error); }
            }, originalInput);
        var prepared = await PrepareAsync(request, token);
        try
        {
            Check("success-callback-once", calls == 1);
            Check("success-no-recursive-registration", CreateRequest.Invoke(prepared, [null]) is null);
            await FailureAsync<InvalidOperationException>(() => PrepareAsync(request, token));
            Check("success-request-is-single-use", calls == 1);
            await request.DisposeAsync();
            Check("success-returned-source-retains-input", owner.Disposals == 0 && Held());
        }
        finally { await prepared.DisposeAsync(); }
        Check("success-last-lease-releases-once", owner.Disposals == 1);
        Released("success-original-file-reopens");
    }

    /// <summary>Requires a null callback result to propagate the exact direct decline after retirement.</summary>
    private async Task CheckNullAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        MediaDecoderProvidersDeclinedException? original = null;
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([]),
            async (context, lease, _) => { original = context.Decline; await lease.DisposeAsync(); return null; });
        var failure = await FailureAsync<MediaDecoderProvidersDeclinedException>(() => PrepareAsync(request, token));
        Check("null-preserves-exact-decline", ReferenceEquals(original, failure) && failure.IsFinalChainDecline);
        Check("null-releases-owner-once", owner.Disposals == 1);
        Released("null-original-file-reopens");
    }

    /// <summary>Preserves an application preparation failure without changing its identity into a decline.</summary>
    private async Task CheckCallbackFailureAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        var injected = new IOException("Injected application preparation failure; no operating-system fault is claimed.");
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([]),
            (_, lease, _) => ReleaseAndFailAsync(lease, injected));
        var failure = await FailureAsync<IOException>(() => PrepareAsync(request, token));
        Check("callback-error-retains-identity", ReferenceEquals(injected, failure));
        Check("callback-error-releases-owner-once", owner.Disposals == 1);
        Released("callback-error-original-file-reopens");
    }

    /// <summary>Requires ordinary provider errors to bypass the application final-decline hook.</summary>
    private async Task CheckProviderFailureAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        var injected = new IOException("Injected provider I/O error; no operating-system fault is claimed.");
        var provider = new NativeMediaFinalDeclineProbeProvider((_, _) => ValueTask.FromException<IDecodedMediaDecoder?>(injected));
        var calls = 0;
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([provider]),
            async (_, lease, _) => { calls++; await lease.DisposeAsync(); return null; });
        var failure = await FailureAsync<IOException>(() => PrepareAsync(request, token));
        Check("provider-error-never-recovers", ReferenceEquals(injected, failure) && calls == 0);
        Check("provider-error-releases-owner-once", owner.Disposals == 1);
        Released("provider-error-original-file-reopens");
    }

    /// <summary>Passes a real inner-chain marker through an outer provider and checks revoked recovery eligibility.</summary>
    private async Task CheckNestedDeclineAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        await using var nestedOwner = new NativeMediaProbeInputOwner(_path);
        MediaDecoderProvidersDeclinedException? original = null;
        var provider = new NativeMediaFinalDeclineProbeProvider(async (input, cancellation) =>
        {
            try { return await new DecodedMediaProviderChain([]).OpenAsync(input, new MediaInputOwner(nestedOwner), cancellation); }
            catch (MediaDecoderProvidersDeclinedException failure) { original = failure; throw; }
        });
        var calls = 0;
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([provider]),
            async (_, lease, _) => { calls++; await lease.DisposeAsync(); return null; });
        var failure = await FailureAsync<MediaDecoderProvidersDeclinedException>(() => PrepareAsync(request, token));
        Check("nested-marker-never-recovers", ReferenceEquals(original, failure) && !failure.IsFinalChainDecline && calls == 0);
        Check("nested-marker-releases-both-owners", owner.Disposals == 1 && nestedOwner.Disposals == 1);
        Released("nested-marker-original-file-reopens");
    }

    /// <summary>Cancels a gated callback and waits for its lease finally block and request retirement.</summary>
    private async Task CheckCanceledCallbackAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drained = false;
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([]), async (_, lease, cancellation) =>
        {
            entered.TrySetResult();
            try { await hold.Task.WaitAsync(cancellation); return null; }
            finally { await lease.DisposeAsync(); drained = true; }
        });
        var pending = PrepareAsync(request, lifetime.Token);
        try
        {
            await entered.Task.WaitAsync(token);
            Check("canceled-callback-retains-input-while-pending", owner.Disposals == 0 && Held());
            await lifetime.CancelAsync();
            var failure = await FailureAsync<OperationCanceledException>(() => pending);
            Check("canceled-callback-drains-with-exact-token", drained && failure.CancellationToken == lifetime.Token);
            Check("canceled-callback-releases-owner-once", owner.Disposals == 1);
            Released("canceled-callback-original-file-reopens");
        }
        finally
        {
            // Even a failed pending-state assertion must cancel and drain the real callback before leaving.
            await lifetime.CancelAsync();
            try { await using var unexpected = await pending; }
            catch (OperationCanceledException failure) when (failure.CancellationToken == lifetime.Token)
            {
                // The expected canceled task is now drained; it owns no remaining callback work.
            }
        }
    }

    /// <summary>Rejects a pre-canceled preparation without admitting its recovery callback.</summary>
    private async Task CheckPreCancellationAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var calls = 0;
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([]),
            async (_, lease, _) => { calls++; await lease.DisposeAsync(); return null; });
        await lifetime.CancelAsync();
        var failure = await FailureAsync<OperationCanceledException>(() => PrepareAsync(request, lifetime.Token));
        Check("pre-canceled-request-skips-recovery", calls == 0 && failure.CancellationToken == lifetime.Token);
        Check("pre-canceled-request-releases-owner-once", owner.Disposals == 1);
        Released("pre-canceled-request-original-file-reopens");
    }

    /// <summary>Closes an unused request before preparation and retains the original admission refusal.</summary>
    private async Task CheckUnusedAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        var calls = 0;
        await using var request = await RequestAsync(owner, new DecodedMediaProviderChain([]),
            async (_, lease, _) => { calls++; await lease.DisposeAsync(); return null; });
        Check("unused-request-retains-input", owner.Disposals == 0 && Held());
        await request.DisposeAsync();
        await FailureAsync<ObjectDisposedException>(() => PrepareAsync(request, token));
        Check("unused-request-closes-once-without-callback", owner.Disposals == 1 && calls == 0);
        Released("unused-request-original-file-reopens");
    }

    /// <summary>Preserves a null-result decline when final input retirement fails and retries its actual held owner.</summary>
    private async Task CheckRetryAsync()
    {
        var owner = new NativeMediaProbeInputOwner(_path);
        var injected = new IOException("Injected owner retirement failure before real handle close.");
        var retryOwner = new NativeMediaFinalDeclineProbeFailureOwner(owner, injected);
        MediaDecoderProvidersDeclinedException? original = null;
        await using var request = await RequestAsync(retryOwner, new DecodedMediaProviderChain([]),
            async (context, lease, _) => { original = context.Decline; await lease.DisposeAsync(); return null; });
        var failure = await FailureAsync<MediaDecoderProvidersDeclinedException>(() => PrepareAsync(request, token));
        Check("failed-retirement-keeps-primary-decline", ReferenceEquals(failure, original));
        Check("failed-retirement-keeps-injected-cleanup", ReferenceEquals(failure.Data[WindowsFirstMediaInput.CleanupFailureDataKey], injected));
        var retained = failure.Data[WindowsFirstMediaInput.RetirementDataKey] as IAsyncDisposable
            ?? throw new InvalidOperationException("Failed cleanup lost its retry owner.");
        Check("failed-retirement-holds-original-file", retryOwner.Attempts == 1 && owner.Disposals == 0 && Held());
        await retained.DisposeAsync();
        Check("failed-retirement-retry-closes-once", retryOwner.Attempts == 2 && owner.Disposals == 1);
        Released("failed-retirement-original-file-reopens");
    }

    /// <summary>Registers the new public hook through real Windows admission, then retires the original native source.</summary>
    /// <param name="owner">The transferred real input-handle owner.</param>
    /// <param name="providers">The actual chain used by the later internal request.</param>
    /// <param name="recovery">The controlled callback under test.</param>
    /// <param name="input">Optional exact input identity retained for the identity assertion.</param>
    /// <returns>The production request, still retaining the input after its original prepared source closes.</returns>
    private async Task<IAsyncDisposable> RequestAsync(IAsyncDisposable owner, DecodedMediaProviderChain providers,
        NativeMediaFinalDeclineRecovery recovery, MediaDecoderInput? input = null)
    {
        var prepared = await WindowsFirstMediaInput.CreateAsync(input ?? new MediaDecoderInput(_path, "tone.wav"),
            new MediaInputOwner(owner), providers, null, recovery, token);
        IAsyncDisposable? request = null;
        try
        {
            request = CreateRequest.Invoke(prepared, [null]) as IAsyncDisposable
                ?? throw new InvalidOperationException("Native admission did not register its owning fallback request.");
            await prepared.DisposeAsync();
            return request;
        }
        catch (Exception failure)
        {
            try { if (request is not null) await request.DisposeAsync(); }
            catch (Exception cleanup)
            {
                failure.Data["NativeMediaFinalDeclineProbe.RequestCleanup"] = cleanup;
                failure.Data["NativeMediaFinalDeclineProbe.RequestRetirement"] = request;
            }
            try { await prepared.DisposeAsync(); }
            catch (Exception cleanup)
            {
                failure.Data["NativeMediaFinalDeclineProbe.NativeCleanup"] = cleanup;
                failure.Data["NativeMediaFinalDeclineProbe.NativeRetirement"] = prepared;
            }
            throw;
        }
    }

    /// <summary>Calls the exact existing preparation boundary and unwraps only reflection's invocation wrapper.</summary>
    /// <param name="request">The actual owning request returned by native admission.</param>
    /// <param name="cancellation">Its existing source lifetime.</param>
    /// <returns>The production preparation task.</returns>
    private static Task<PreparedMediaInput> PrepareAsync(IAsyncDisposable request, CancellationToken cancellation)
    {
#pragma warning disable S3011 // Only the production request created above; the probe does not expose arbitrary private invocation.
        var method = request.GetType().GetMethod("PrepareAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(request.GetType().FullName, "PrepareAsync");
#pragma warning restore S3011
        try { return (Task<PreparedMediaInput>)method.Invoke(request, [cancellation])!; }
        catch (TargetInvocationException error) when (error.InnerException is { } inner)
        { ExceptionDispatchInfo.Capture(inner).Throw(); throw; }
    }

    /// <summary>Requires the actual operation to fail with the expected exception type.</summary>
    /// <typeparam name="T">The production or injected exception type required by this scenario.</typeparam>
    /// <param name="operation">The real asynchronous request operation.</param>
    /// <returns>The original observed exception for identity and retirement checks.</returns>
    private static async Task<T> FailureAsync<T>(Func<Task<PreparedMediaInput>> operation) where T : Exception
    {
        PreparedMediaInput prepared;
        try { prepared = await operation(); }
        catch (T failure) { return failure; }
        // Disposal is outside the expected preparation catch; its error cannot satisfy this scenario.
        await prepared.DisposeAsync();
        throw new InvalidOperationException("A final-decline probe unexpectedly succeeded: " + typeof(T).Name);
    }

    /// <summary>Releases a transferred callback lease before preserving its original preparation error.</summary>
    /// <param name="lease">The actual callback-owned input lease.</param>
    /// <param name="failure">The original error to propagate.</param>
    /// <returns>A failing task after lease retirement.</returns>
    private static async Task<PreparedMediaInput?> ReleaseAndFailAsync(MediaInputLease lease, Exception failure)
    {
        try { await lease.DisposeAsync(); }
        catch (Exception cleanup)
        {
            failure.Data[WindowsFirstMediaInput.CleanupFailureDataKey] = cleanup;
            failure.Data[WindowsFirstMediaInput.RetirementDataKey] = lease;
        }
        ExceptionDispatchInfo.Capture(failure).Throw();
        return null;
    }

    /// <summary>Checks an actual conflicting exclusive-open attempt without modifying the retained fixture.</summary>
    /// <returns>True only when the operating system reports the expected sharing violation.</returns>
    private bool Held()
    {
        try { using var unused = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
        catch (IOException failure) when ((failure.HResult & 0xffff) is 32 or 33) { return true; }
    }

    /// <summary>Verifies successful native and retained-owner retirement through actual exclusive reopening.</summary>
    /// <param name="name">The stable receipt identifier.</param>
    private void Released(string name)
    { using var input = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); Check(name, input.Length > 0); }

    /// <summary>Reports a measured condition through the existing terminal receipt writer.</summary>
    /// <param name="name">The invariant assertion name.</param>
    /// <param name="passed">The actual result.</param>
    private void Check(string name, bool passed) => check("final-decline-" + name, passed, null);
}
