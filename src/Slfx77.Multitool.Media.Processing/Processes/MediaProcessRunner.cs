using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns one media process, its diagnostic pipe and optional bounded binary stdout capture.</summary>
/// <remarks>
///     The compatibility entry leaves inputs and outputs caller-owned; the owning entry accepts input lifetime.
///     By default quiet execution has no overall deadline;
///     optional execution limits add a deadline, memory admission and observation, and a Windows job. Completion
///     grace begins after an output pipe reaches EOF or the parent exits. The compatibility entry does not accept
///     redirected stdin; the owning diagnostic-pipe entry accepts one borrowed streaming producer.
/// </remarks>
public static class MediaProcessRunner
{
    /// <summary>The retained diagnostic character budget, divided equally between prefix and suffix.</summary>
    public const int MaximumRetainedErrorCharacters = 1024 * 1024;

    private static readonly TimeSpan CleanupGrace = TimeSpan.FromSeconds(2);
    private static readonly MediaProcessOptions DefaultOptions = new();

    /// <summary>Runs a stderr-only conversion with retained process, job and prepared-input retirement.</summary>
    /// <param name="startInfo">Hidden executable with literal ArgumentList entries and only stderr redirected.</param>
    /// <param name="inputOwner">Input lifetime transferred after validation and the initial cancellation check.</param>
    /// <param name="completionGrace">Grace after parent exit or stderr EOF; null selects thirty seconds.</param>
    /// <param name="diagnosticName">Nonblank diagnostic context for process failures.</param>
    /// <param name="cancellationToken">Original caller cancellation, also initiating ordered retirement.</param>
    /// <returns>The original exit code and bounded diagnostics after process and input retirement.</returns>
    /// <exception cref="ArgumentException">Launch settings or diagnostic context violate the owning profile.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The completion grace is outside its supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the original token is retained.</exception>
    /// <exception cref="TimeoutException">Output does not complete after parent exit or stderr EOF.</exception>
    /// <exception cref="IOException">Retirement fails; exception data retains the owner for explicit retry.</exception>
    /// <remarks>
    ///     Nonzero exits remain results. No whole-run deadline is added. Windows owns assigned descendants;
    ///     the launch-to-assignment interval and non-Windows exited-parent orphans remain unsupported.
    ///     Output publication remains caller-owned and must wait for this call. If retirement fails, retain
    ///     output stages and other prerequisites until the owner in StreamingMediaProcess.Retirement retires.
    ///     Transferred-input cleanup exceptions preserve their original type and carry the same retirement marker.
    /// </remarks>
    public static async Task<MediaProcessResult> RunOwnedAsync(ProcessStartInfo startInfo,
        IAsyncDisposable? inputOwner = null, TimeSpan? completionGrace = null, string diagnosticName = "Media",
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = new StreamingMediaProcessOptions(completionGrace, diagnosticName: diagnosticName);
        var owner = await StreamingMediaProcess.StartConversionAsync(startInfo, options, inputOwner, cancellationToken)
            .ConfigureAwait(false);
        return await CompleteOwnedAsync(owner, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a stderr-reporting conversion with optional binary input and sequential borrowed progress callbacks.</summary>
    /// <param name="startInfo">
    ///     Hidden executable using literal ArgumentList entries, redirected stderr, no redirected stdout,
    ///     and stdin redirected exactly when a producer is supplied.
    /// </param>
    /// <param name="produceStandardInput">
    ///     Optional producer borrowing binary stdin until its task completes. Return promptly,
    ///     honor cancellation and retain neither the pipe nor input buffers; the owner closes stdin.
    /// </param>
    /// <param name="consumeStandardError">
    ///     Optional sequential consumer of borrowed diagnostic chunks, valid only until its
    ///     ValueTask completes. Awaited callbacks apply bounded pipe backpressure and must honor cancellation.
    /// </param>
    /// <param name="completeStandardError">
    ///     Optional callback after actual stderr EOF and all preceding chunks; failures and
    ///     cancellation never synthesize EOF.
    /// </param>
    /// <param name="inputOwner">
    ///     Input lifetime transferred after launch-policy validation and the initial cancellation check;
    ///     it remains retained until process and callbacks retire.
    /// </param>
    /// <param name="completionGrace">
    ///     Grace after stderr EOF/parser completion or parent exit; null selects thirty seconds.
    ///     Finishing stdin alone does not start the grace.
    /// </param>
    /// <param name="diagnosticName">Stable nonblank context for process and retirement failures.</param>
    /// <param name="cancellationToken">Original conversion cancellation, also initiating ordered retirement.</param>
    /// <returns>
    ///     The original exit code and bounded stderr after producer, callbacks, process and transferred input retire;
    ///     stdout is not captured.
    /// </returns>
    /// <exception cref="ArgumentException">Launch settings or diagnostic context violate the owning conversion profile.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Completion grace is outside its supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the original token is retained.</exception>
    /// <exception cref="TimeoutException">Process or callbacks do not finish within the completion grace.</exception>
    /// <exception cref="IOException">Retirement fails; the exact owner remains marked for explicit retry.</exception>
    /// <remarks>
    ///     Nonzero exits remain results. No whole-run deadline runs while a conversion remains quietly active.
    ///     Diagnostic retention uses the existing bounded prefix/suffix budget independently of callback delivery;
    ///     callbacks must not retain borrowed memory or queue unbounded work. Callback errors remain the original
    ///     primary failure even when retirement also fails. The existing StreamingMediaProcess.Retirement marker
    ///     retains unresolved input ownership; callers keep dependent stages until that owner retires.
    ///     Windows owns assigned descendants; the launch-to-assignment interval and non-Windows exited-parent
    ///     orphans remain unsupported. Synchronous producers must supply their existing worker boundary.
    /// </remarks>
    public static async Task<MediaProcessResult> RunOwnedConversionAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task>? produceStandardInput = null,
        Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consumeStandardError = null,
        Func<CancellationToken, ValueTask>? completeStandardError = null, IAsyncDisposable? inputOwner = null,
        TimeSpan? completionGrace = null, string diagnosticName = "Media",
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = new StreamingMediaProcessOptions(completionGrace, diagnosticName: diagnosticName);
        var owner = await StreamingMediaProcess.StartConversionAsync(startInfo, produceStandardInput, options,
            inputOwner, consumeStandardError, completeStandardError, cancellationToken).ConfigureAwait(false);
        return await CompleteOwnedAsync(owner, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a streamed conversion whose completion grace starts after stdin closes or the parent exits.</summary>
    /// <param name="startInfo">Hidden literal-argument launch with stderr and stdin redirected and stdout unredirected.</param>
    /// <param name="produceStandardInput">
    ///     Required cancellable producer borrowing binary stdin; return a task promptly and
    ///     retain neither the pipe nor buffers after completion.
    /// </param>
    /// <param name="consumeStandardError">Optional sequential consumer of chunks borrowed until its ValueTask completes.</param>
    /// <param name="completeStandardError">Optional callback after actual stderr EOF and all preceding chunks.</param>
    /// <param name="inputOwner">Transferred input retained until the process, producer and callbacks retire.</param>
    /// <param name="completionGrace">
    ///     Grace after producer completion and stdin closure, or parent exit; null selects thirty
    ///     seconds.
    /// </param>
    /// <param name="diagnosticName">Nonblank diagnostic context without changing executable arguments.</param>
    /// <param name="cancellationToken">Original cancellation token, also initiating ordered retirement.</param>
    /// <returns>Original exit status and bounded stderr after successful retirement, including nonzero conversion results.</returns>
    /// <exception cref="ArgumentNullException">The input producer is null.</exception>
    /// <exception cref="ArgumentException">Launch settings or diagnostic context violate the conversion profile.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Completion grace is outside its supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; its original token is preserved.</exception>
    /// <exception cref="TimeoutException">Completion exceeds the grace after its input or exit trigger.</exception>
    /// <exception cref="IOException">Retirement fails; exception data retains the owner for explicit retry.</exception>
    /// <remarks>
    ///     Stderr EOF alone never starts this profile's grace. Producer or diagnostic callback failures abort
    ///     immediately through the existing owner. Diagnostic delivery, bounded retention, backpressure and
    ///     source-last retry semantics match RunOwnedConversionAsync; synchronous producers supply their existing
    ///     worker boundary. This is not a whole-run deadline. Windows descendant ownership retains the existing
    ///     launch-to-assignment limitation; non-Windows exited-parent orphans remain unsupported.
    /// </remarks>
    public static async Task<MediaProcessResult> RunOwnedConversionAfterInputAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task> produceStandardInput,
        Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consumeStandardError = null,
        Func<CancellationToken, ValueTask>? completeStandardError = null, IAsyncDisposable? inputOwner = null,
        TimeSpan? completionGrace = null, string diagnosticName = "Media",
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(produceStandardInput);
        var options = new StreamingMediaProcessOptions(completionGrace, diagnosticName: diagnosticName);
        var owner = await StreamingMediaProcess.StartConversionAsync(startInfo, produceStandardInput, options,
            inputOwner, consumeStandardError, completeStandardError, cancellationToken).ConfigureAwait(false);
        return await CompleteOwnedAsync(owner, () => owner.CompleteConversionAfterInputAsync(cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a streamed-input conversion while retaining bounded stdout and stderr diagnostics and input retirement.</summary>
    /// <param name="startInfo">Hidden executable with literal ArgumentList entries and stdin, stdout and stderr redirected.</param>
    /// <param name="produceStandardInput">
    ///     Produces the complete binary input through a borrowed pipe and returns a task promptly. The callback must honor
    ///     cancellation and retain neither the pipe nor input buffers after completion; this owner closes stdin afterward.
    /// </param>
    /// <param name="inputOwner">Input lifetime transferred after validation and the initial cancellation check.</param>
    /// <param name="completionGrace">Grace after parent exit or actual diagnostic EOF; null selects thirty seconds.</param>
    /// <param name="diagnosticName">Nonblank context for process failures; it does not change executable arguments.</param>
    /// <param name="cancellationToken">Original caller cancellation, also initiating ordered retirement.</param>
    /// <returns>The original exit code and bounded text diagnostics after producer, readers, process and input retire.</returns>
    /// <exception cref="ArgumentNullException">The input producer is null.</exception>
    /// <exception cref="ArgumentException">Launch settings or diagnostic context violate the owning pipe profile.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The completion grace is outside its supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the original token is retained.</exception>
    /// <exception cref="TimeoutException">Output does not complete after parent exit or diagnostic EOF.</exception>
    /// <exception cref="IOException">Retirement fails; exception data retains the owner for explicit retry.</exception>
    /// <remarks>
    ///     Nonzero exits remain results for the application to interpret. Each diagnostic stream uses the existing
    ///     prefix and suffix retention budget; StandardOutputText contains text and StandardOutput remains empty.
    ///     There is no whole-run timer, including after the producer finishes while the process remains quietly active.
    ///     Windows owns assigned descendants; the launch-to-assignment interval and non-Windows exited-parent orphans
    ///     remain unsupported.
    ///     Output publication must wait for retirement; failures carrying StreamingMediaProcess.Retirement retain output
    ///     stages and other prerequisites until that owner retires. Synchronous producers must supply their existing
    ///     worker boundary so launch can return and diagnostics can drain under backpressure.
    /// </remarks>
    public static async Task<MediaProcessResult> RunOwnedWithInputAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task> produceStandardInput,
        IAsyncDisposable? inputOwner = null, TimeSpan? completionGrace = null, string diagnosticName = "Media",
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(produceStandardInput);
        var options = new StreamingMediaProcessOptions(completionGrace, diagnosticName: diagnosticName);
        var owner = await StreamingMediaProcess.StartDiagnosticConversionAsync(startInfo, produceStandardInput,
            options, inputOwner, cancellationToken).ConfigureAwait(false);
        return await CompleteOwnedAsync(owner, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     Captures complete bounded binary stdout while retaining the process, optional streamed input and input
    ///     lifetime.
    /// </summary>
    /// <param name="startInfo">
    ///     Hidden executable with literal ArgumentList entries and redirected stdout/stderr; stdin is
    ///     redirected exactly when a producer is supplied.
    /// </param>
    /// <param name="maximumStandardOutputBytes">
    ///     Inclusive capture limit from one byte through
    ///     <see cref="MediaProcessOptions.MaximumCapturedOutputBytes" />; overflow fails without returning partial output.
    /// </param>
    /// <param name="produceStandardInput">
    ///     Optional producer borrowing stdin until its task completes. It must return promptly,
    ///     honor cancellation and retain neither the pipe nor input buffers afterward; the owner closes stdin.
    /// </param>
    /// <param name="inputOwner">
    ///     Input lifetime transferred only after policy and launch validation and the initial
    ///     cancellation check.
    /// </param>
    /// <param name="completionGrace">Grace after parent exit, input completion or output EOF; null selects thirty seconds.</param>
    /// <param name="diagnosticName">Stable nonblank context for process failures and capture overflow.</param>
    /// <param name="cancellationToken">Original lifetime cancellation; callers supply any overall deadline through this token.</param>
    /// <returns>
    ///     A zero exit result with independently owned complete binary stdout and bounded stderr, after every process
    ///     resource and transferred input retires.
    /// </returns>
    /// <exception cref="ArgumentException">Launch settings or diagnostic context violate the owning streaming profile.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The capture limit or completion grace is outside its supported range.</exception>
    /// <exception cref="InvalidDataException">Stdout exceeds the limit or the process exits unsuccessfully.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the original token is retained.</exception>
    /// <exception cref="TimeoutException">The process or its pipes do not complete within the completion grace.</exception>
    /// <exception cref="IOException">
    ///     Process or transferred-input retirement fails; the exact owner remains available for
    ///     explicit retry.
    /// </exception>
    /// <remarks>
    ///     Captured bytes are never replaced by diagnostic prefix/suffix truncation. No whole-run deadline is added.
    ///     Stderr drains concurrently with stdout and any input producer. A producer may explicitly tolerate a child's
    ///     early stdin closure when its format permits that; other producer failures abort the process.
    ///     Processing failure takes precedence over cleanup failure. Failed cleanup carries the existing
    ///     StreamingMediaProcess.Retirement marker; callers retain other prerequisites until that owner retires.
    ///     Windows owns assigned descendants; the launch-to-assignment interval and non-Windows exited-parent
    ///     orphans remain unsupported. Synchronous producers must supply their existing worker boundary.
    /// </remarks>
    public static async Task<MediaProcessResult> RunOwnedCaptureAsync(ProcessStartInfo startInfo,
        int maximumStandardOutputBytes, Func<Stream, CancellationToken, Task>? produceStandardInput = null,
        IAsyncDisposable? inputOwner = null, TimeSpan? completionGrace = null, string diagnosticName = "Media",
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var captureOptions = new MediaProcessOptions(maximumStandardOutputBytes, completionGrace, diagnosticName);
        var options = new StreamingMediaProcessOptions(captureOptions.CompletionGrace,
            diagnosticName: captureOptions.DiagnosticName);
        var owner = await StreamingMediaProcess.StartAsync(startInfo, produceStandardInput, options, inputOwner,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return await CompleteOwnedAsync(owner, async () =>
        {
            var bytes = await ProcessStandardOutput.CaptureAsync(owner.StandardOutput, maximumStandardOutputBytes,
                diagnosticName, cancellationToken).ConfigureAwait(false);
            var result = await owner.CompleteAsync(cancellationToken).ConfigureAwait(false);
            return new MediaProcessResult(result.ExitCode, result.StandardError, bytes)
                { MemoryUsage = result.MemoryUsage };
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a file-input conversion with bounded diagnostic stdout and stderr and confirmed process retirement.</summary>
    /// <param name="startInfo">Hidden executable with literal arguments, redirected stdout/stderr and no redirected stdin.</param>
    /// <param name="inputOwner">
    ///     Input lifetime transferred after policy validation, initial cancellation and optional memory
    ///     admission.
    /// </param>
    /// <param name="executionLimits">Optional whole-run deadline and memory policy; null retains untimed quiet conversion.</param>
    /// <param name="completionGrace">Grace after parent exit or diagnostic EOF; null selects thirty seconds.</param>
    /// <param name="diagnosticName">Stable nonblank failure context.</param>
    /// <param name="cancellationToken">Original caller cancellation, preserved on failure.</param>
    /// <returns>The original exit code, bounded diagnostic text and optional actual memory evidence after retirement.</returns>
    /// <exception cref="ArgumentException">The launch or diagnostic policy is invalid.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <exception cref="TimeoutException">The explicit deadline or output-completion grace expires.</exception>
    /// <exception cref="ProcessMemoryLimitException">Memory admission or observation rejects the operation.</exception>
    /// <exception cref="IOException">Retirement failed; exception data retains the same process owner for retry.</exception>
    /// <remarks>
    ///     Nonzero exit remains a result. StandardOutput stays empty; StandardOutputText holds bounded text.
    ///     One streaming owner assigns and confirms drainage of the Windows job before releasing inputs. Playback and
    ///     legacy runner APIs remain unchanged. The launch-assignment gap and non-Windows exited-parent orphans remain
    ///     unsupported.
    /// </remarks>
    public static async Task<MediaProcessResult> RunOwnedDiagnosticsAsync(ProcessStartInfo startInfo,
        IAsyncDisposable? inputOwner = null, MediaProcessExecutionLimits? executionLimits = null,
        TimeSpan? completionGrace = null, string diagnosticName = "Media",
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = new StreamingMediaProcessOptions(completionGrace, diagnosticName: diagnosticName)
        {
            ExecutionLimits = executionLimits
        };
        var owner = await StreamingMediaProcess.StartDiagnosticConversionAsync(startInfo, options, inputOwner,
            cancellationToken).ConfigureAwait(false);
        return await CompleteOwnedAsync(owner, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Completes an owning process profile and preserves its original failure behind retryable retirement.</summary>
    /// <param name="owner">The single existing process owner with its published producer and reader tasks.</param>
    /// <param name="complete">Optional profile-specific output completion; null retains the existing conversion-result policy.</param>
    /// <param name="cancellationToken">The original conversion token forwarded without replacement.</param>
    /// <returns>The original conversion result only after all owned process and input retirement succeeds.</returns>
    /// <remarks>Processing failure takes precedence over cleanup failure; the same owner is attached before it escapes.</remarks>
    private static async Task<MediaProcessResult> CompleteOwnedAsync(StreamingMediaProcess owner,
        Func<Task<MediaProcessResult>>? complete = null, CancellationToken cancellationToken = default)
    {
        ExceptionDispatchInfo? primaryFailure = null;
        MediaProcessResult? result = null;
        try
        {
            result = complete is null
                ? await owner.CompleteConversionAsync(cancellationToken).ConfigureAwait(false)
                : await complete().ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            primaryFailure = ExceptionDispatchInfo.Capture(failure);
        }

        try
        {
            await owner.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception cleanupFailure)
        {
            var retainedFailure = primaryFailure?.SourceException ?? cleanupFailure;
            retainedFailure.Data[StreamingMediaProcess.RetirementDataKey] = owner;
            if (primaryFailure is null)
            {
                throw;
            }

            retainedFailure.Data["StreamingMediaProcess.CleanupFailure"] = cleanupFailure;
        }

        primaryFailure?.Throw();
        return result!;
    }

    /// <summary>Runs one owned process while draining diagnostics and any explicitly admitted binary output.</summary>
    /// <param name="startInfo">Caller-owned immutable-for-the-call executable and literal arguments.</param>
    /// <param name="options">Immutable limits and diagnostic context, or null for stderr-only defaults.</param>
    /// <param name="cancellationToken">Caller cancellation, whose original identity is preserved on failure.</param>
    /// <returns>The original exit code and independently owned bounded output after all active output pipes complete.</returns>
    /// <exception cref="ArgumentException">Redirection, shell or window settings violate the selected profile.</exception>
    /// <exception cref="InvalidDataException">Captured stdout exceeds its explicit limit.</exception>
    /// <exception cref="TimeoutException">The selected deadline or output-completion grace expires.</exception>
    /// <exception cref="ProcessMemoryLimitException">Selected memory admission or observation rejects execution.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the exception retains the original caller token.</exception>
    public static async Task<MediaProcessResult> RunAsync(ProcessStartInfo startInfo,
        MediaProcessOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(startInfo);
        options ??= DefaultOptions;
        ValidateStartInfo(startInfo, options);
        var completionGrace = options.CompletionGrace ?? TimeSpan.FromSeconds(30);
        await using var execution = options.ExecutionLimits is { } limits
            ? new MediaProcessExecution(limits, options.DiagnosticName, cancellationToken)
            : null;
        var executionToken = execution?.Token ?? cancellationToken;
        using var ioCancellation = CancellationTokenSource.CreateLinkedTokenSource(executionToken);
        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        var exit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pipeFailure = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler exited = (_, _) => exit.TrySetResult();
        process.Exited += exited;
        var diagnostics = new ProcessDiagnosticBuffer();
        var started = false;
        StreamReader? errorReader = null;
        Stream? outputReader = null;
        var drains = new List<Task>(2);
        Task<byte[]>? outputDrain = null;
        Task? completion = null;
        try
        {
            executionToken.ThrowIfCancellationRequested();
            started = process.Start();
            if (!started)
            {
                throw new InvalidOperationException($"{options.DiagnosticName} process could not be started.");
            }

            execution?.Attach(process);

            // Parent exit remains independent of pipe EOF; inherited write handles can outlive it.
            if (process.HasExited)
            {
                exit.TrySetResult();
            }

            errorReader = process.StandardError;
            var errorDrain = DrainStandardErrorAsync(errorReader, diagnostics, ioCancellation.Token);
            drains.Add(errorDrain);
            MonitorPipeFailure(errorDrain, pipeFailure);
            if (options.MaximumStandardOutputBytes is { } maximumBytes)
            {
                outputReader = process.StandardOutput.BaseStream;
                outputDrain = ProcessStandardOutput.CaptureAsync(outputReader, maximumBytes, options.DiagnosticName,
                    ioCancellation.Token);
                drains.Add(outputDrain);
                MonitorPipeFailure(outputDrain, pipeFailure);
            }

            var all = drains.Append(exit.Task).ToArray();
            completion = Task.WhenAll(all);
            var observed = execution is null ? all : all.Append(execution.Failure).ToArray();
            var first = await Task.WhenAny(observed).WaitAsync(executionToken).ConfigureAwait(false);
            await first.ConfigureAwait(false);
            try
            {
                // Watch faults independently: WhenAll can otherwise hide a failed pipe behind a held peer.
                var pending = execution is null
                    ? [completion, pipeFailure.Task]
                    : new[] { completion, pipeFailure.Task, execution.Failure };
                var finished = await Task.WhenAny(pending)
                    .WaitAsync(completionGrace, executionToken).ConfigureAwait(false);
                await finished.ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                var trigger = outputDrain is null ? "stderr EOF or parent exit" : "output pipe EOF or parent exit";
                throw new TimeoutException(
                    $"{options.DiagnosticName} process timed out while completing after {trigger}. " +
                    diagnostics.GetText(), ex);
            }

            executionToken.ThrowIfCancellationRequested();
            var bytes = outputDrain is null ? Array.Empty<byte>() : await outputDrain.ConfigureAwait(false);
            var standardError = diagnostics.GetText();
            var memory = execution is null ? null : await execution.CompleteObservationsAsync().ConfigureAwait(false);
            executionToken.ThrowIfCancellationRequested();
            return new MediaProcessResult(process.ExitCode, standardError, bytes) { MemoryUsage = memory };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (OperationCanceledException error) when (execution?.DeadlineExpired == true)
        {
            throw new TimeoutException($"{options.DiagnosticName} process exceeded its whole-run deadline. " +
                                       diagnostics.GetText(), error);
        }
        finally
        {
            await ioCancellation.CancelAsync().ConfigureAwait(false);
            if (execution is not null)
            {
                await execution.StopAsync().ConfigureAwait(false);
            }

            if (started)
            {
                try
                {
                    // Target only the exact owned live tree; an exited parent's orphaned descendants are not rediscovered.
                    if (!process.HasExited)
                    {
                        process.Kill(true);
                    }
                    else
                    {
                        exit.TrySetResult();
                    }

                    await exit.Task.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or TimeoutException
                                               or NotSupportedException)
                {
                    // Preserve the caller's original failure when the process is gone or cannot be signaled.
                }
            }

            CloseReader(errorReader);
            CloseReader(outputReader);
            foreach (var drain in drains)
            {
                try
                {
                    await drain.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                    ObserveLaterFault(drain);
                }
            }

            if (completion != null)
            {
                ObserveLaterFault(completion);
            }

            ObserveLaterFault(pipeFailure.Task);
            process.Exited -= exited;
        }
    }

    /// <summary>Validates pipe ownership before launch while retaining the legacy stderr-only error wording.</summary>
    /// <param name="startInfo">The caller's process configuration.</param>
    /// <param name="options">The selected capture policy and diagnostic label.</param>
    /// <exception cref="ArgumentException">Settings do not match the selected output profile.</exception>
    private static void ValidateStartInfo(ProcessStartInfo startInfo, MediaProcessOptions options)
    {
        var capture = options.MaximumStandardOutputBytes.HasValue;
        if (!startInfo.UseShellExecute && startInfo.RedirectStandardError && startInfo.CreateNoWindow &&
            !startInfo.RedirectStandardInput && startInfo.RedirectStandardOutput == capture)
        {
            return;
        }

        var pipes = capture ? "redirected stdout, and no redirected stdin." : "and no redirected stdin or stdout.";
        throw new ArgumentException(
            $"{options.DiagnosticName} processes require UseShellExecute=false, CreateNoWindow=true, redirected stderr, " +
            pipes, nameof(startInfo));
    }

    /// <summary>Drains decoded stderr through a fixed buffer even after retained diagnostics reach their limit.</summary>
    /// <param name="reader">The runner-owned stderr reader.</param>
    /// <param name="diagnostics">The bounded prefix/suffix sink.</param>
    /// <param name="cancellationToken">Cancels pipe reads during execution and cleanup.</param>
    private static async Task DrainStandardErrorAsync(StreamReader reader, ProcessDiagnosticBuffer diagnostics,
        CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return;
            }

            diagnostics.Append(buffer.AsSpan(0, read));
        }
    }

    /// <summary>Publishes the first pipe failure independently of other pipe EOF and parent-exit completion.</summary>
    /// <param name="drain">An active output drain.</param>
    /// <param name="failure">The shared failure signal observed throughout completion grace.</param>
    private static void MonitorPipeFailure(Task drain, TaskCompletionSource failure)
    {
        _ = drain.ContinueWith(completed => failure.TrySetException(completed.Exception!.InnerExceptions),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>Closes one owned pipe read end without replacing the operation's original failure.</summary>
    /// <param name="reader">An owned reader, or null when launch never provided one.</param>
    private static void CloseReader(IDisposable? reader)
    {
        try
        {
            reader?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // The pipe can already have been torn down with the process.
        }
    }

    /// <summary>Observes a task fault that may arrive after bounded cleanup has returned.</summary>
    /// <param name="task">The task whose eventual exception must be observed.</param>
    private static void ObserveLaterFault(Task task)
    {
        _ = task.ContinueWith(completed => { _ = completed.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
