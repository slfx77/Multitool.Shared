using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns a media process, bounded diagnostics, optional streamed input and optional prepared-input lease.</summary>
/// <remarks>
///     Streaming stdout is never captured or prefetched: caller reads provide operating-system pipe backpressure.
///     The owning diagnostic conversion profile drains stdout as bounded text instead of retaining binary payloads.
///     Managed storage excludes the caller's read buffer, optional callback queues and external native allocations.
///     By default no deadline runs while the consumer is paused; explicit execution limits opt into bounded conversion.
///     Windows retains an assigned job until its active process
///     count reaches zero, including descendants after root exit. Assignment follows launch, so earlier children
///     are not retroactively captured. Other platforms target the exact live tree; exited-parent orphans are not
///     rediscovered.
/// </remarks>
public sealed class StreamingMediaProcess : IAsyncDisposable
{
    /// <summary>Exception-data key retaining this owner when failed cleanup must be retried.</summary>
    public const string RetirementDataKey = "StreamingMediaProcess.Retirement";

    private static readonly TimeSpan CleanupGrace = TimeSpan.FromSeconds(2);
    private readonly CancellationToken _callerCancellation;
    private readonly bool _capturesOutputDiagnostics;
    private readonly ProcessDiagnosticBuffer _diagnostics = new();
    private readonly MediaProcessExecution? _execution;
    private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _gate = new();
    private readonly IAsyncDisposable? _inputOwner;
    private readonly CancellationTokenSource _ioCancellation;
    private readonly CancellationToken _ioToken;
    private readonly StreamingMediaProcessOptions _options;
    private readonly StreamingMediaProcessOutput _output;
    private readonly ProcessDiagnosticBuffer _outputDiagnostics = new("stdout");
    private readonly TaskCompletionSource _pipeFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Process _process;
    private Task? _cancellationCallbacks;
    private Task<MediaProcessResult>? _completion;
    private Task? _disposal;
    private bool _eof;
    private StreamReader? _errorReader;
    private Task _executionCompletion = Task.CompletedTask;
    private Task _executionObservation = Task.CompletedTask;
    private Task? _executionStop;
    private ExceptionDispatchInfo? _failure;
    private Stream? _inputPipe;
    private bool _inputRetired;
    private WindowsJobObject? _job;
    private Task _outputCompletion = Task.CompletedTask;
    private Stream? _outputPipe;
    private StreamReader? _outputReader;
    private Task<int>? _pendingRead;
    private bool _processRetired;

    /// <summary>Retains a native process-handle wait until completion, including across cleanup retries.</summary>
    private Task<bool>? _processSignalWait;

    private int _reading;
    private CancellationTokenRegistration _registration;
    private bool _started;

    /// <summary>Retains validated process configuration and ownership before launch.</summary>
    /// <param name="startInfo">Caller-configured immutable launch arguments.</param>
    /// <param name="options">Demand-driven policies.</param>
    /// <param name="inputOwner">The transferred input lifetime, if any.</param>
    /// <param name="capturesOutputDiagnostics">Whether stdout is drained as bounded text by the owning conversion profile.</param>
    /// <param name="execution">Optional already-admitted observation, borrowing this owner's process and job.</param>
    /// <param name="cancellationToken">The original lifetime token.</param>
    private StreamingMediaProcess(ProcessStartInfo startInfo, StreamingMediaProcessOptions options,
        IAsyncDisposable? inputOwner, bool capturesOutputDiagnostics, MediaProcessExecution? execution,
        CancellationToken cancellationToken)
    {
        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.Exited += OnExited;
        _options = options;
        _execution = execution;
        _inputOwner = inputOwner;
        _capturesOutputDiagnostics = capturesOutputDiagnostics;
        _callerCancellation = cancellationToken;
        // Only disposal starts cancellation, so its tracked task includes every internal callback.
        _ioCancellation = new CancellationTokenSource();
        _ioToken = _ioCancellation.Token;
        _output = new StreamingMediaProcessOutput(this);
    }

    /// <summary>The borrowed async-only stdout stream; disposing this facade does not close the owned process pipe.</summary>
    public Stream StandardOutput => _output;

    /// <summary>A bounded snapshot of retained diagnostic prefix and suffix, including an omission marker if needed.</summary>
    public string StandardError => _diagnostics.GetText();

    /// <summary>Observes actual stderr EOF/parser completion or failure without consuming stdout or owning its lifetime.</summary>
    /// <remarks>Metadata consumers may use faults to unblock header/packet waits; success does not imply process success.</remarks>
    public Task StandardErrorCompletion { get; private set; } = Task.CompletedTask;

    /// <summary>Observes producer completion and stdin closure, or a producer failure; completed when no producer exists.</summary>
    /// <remarks>Success does not establish process success. The owner still retains the input until disposal.</remarks>
    public Task StandardInputCompletion { get; private set; } = Task.CompletedTask;

    /// <summary>Shares one cleanup operation across explicit disposal, cancellation and parser failure.</summary>
    /// <returns>Completion after the live owned tree, readers and transferred input retire.</returns>
    /// <remarks>
    ///     If a live process cannot be terminated or a callback ignores cancellation, cleanup fails and retains
    ///     the input owner instead of releasing files while a decoder may still use them. Failed cleanup is retryable.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposal is null || _disposal.IsFaulted || _disposal.IsCanceled)
            {
                _disposal = DisposeCoreAsync();
            }

            return new ValueTask(_disposal);
        }
    }

    /// <summary>Starts a hidden owned process without redirected stdin, preserving the original calling contract.</summary>
    /// <param name="startInfo">Literal arguments and redirected stdout/stderr, with no shell, window or stdin.</param>
    /// <param name="options">Demand-driven completion policies, or defaults.</param>
    /// <param name="inputOwner">Input lifetime transferred after validation and the initial cancellation check.</param>
    /// <param name="consumeStandardError">Optional sequential consumer of borrowed diagnostic chunks.</param>
    /// <param name="completeStandardError">Optional callback after actual diagnostic EOF.</param>
    /// <param name="cancellationToken">Original caller cancellation, also initiating ordered retirement.</param>
    /// <returns>The exclusive process owner, which the caller must dispose.</returns>
    public static Task<StreamingMediaProcess> StartAsync(ProcessStartInfo startInfo,
        StreamingMediaProcessOptions? options = null, IAsyncDisposable? inputOwner = null,
        Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consumeStandardError = null,
        Func<CancellationToken, ValueTask>? completeStandardError = null,
        CancellationToken cancellationToken = default)
    {
        return StartAsync(startInfo, null, options, inputOwner, consumeStandardError, completeStandardError,
            cancellationToken);
    }

    /// <summary>Starts a hidden owned process with optional streamed stdin, streamed stdout and bounded diagnostics.</summary>
    /// <param name="startInfo">
    ///     Immutable-for-launch configuration using ArgumentList, redirected stdout/stderr, no shell and
    ///     stdin redirected exactly when a producer is supplied.
    /// </param>
    /// <param name="options">Completion and active-read policy, or defaults without an idle deadline.</param>
    /// <param name="inputOwner">
    ///     Ownership transfers after argument validation and the initial cancellation check; launch
    ///     failures also release it.
    /// </param>
    /// <param name="consumeStandardError">
    ///     Optional sequential consumer of borrowed chunks, valid only until its ValueTask
    ///     completes; bounded backpressure is allowed.
    /// </param>
    /// <param name="completeStandardError">Optional parser completion callback at actual stderr EOF; faults abort the process.</param>
    /// <param name="cancellationToken">Lifetime cancellation; cleanup runs even when no stdout read is active.</param>
    /// <param name="produceStandardInput">
    ///     Optional producer of binary input through a borrowed pipe, with operating-system backpressure.
    ///     The owner closes the pipe when this task completes. Honor cancellation and do not retain the pipe
    ///     or input buffers after completion. Producer failure aborts the process.
    /// </param>
    /// <returns>The exclusive process owner. Dispose it after consuming output or abandoning decoding.</returns>
    /// <exception cref="ArgumentException">The launch configuration violates pipe, argument or window ownership.</exception>
    /// <exception cref="OperationCanceledException">The original caller token was canceled.</exception>
    /// <remarks>
    ///     Callback tokens also cancel on disposal so blocked bounded queues can retire. Callback cancellation must be
    ///     honored.
    ///     Callers must not mutate startInfo during launch or release the transferred input separately.
    /// </remarks>
    public static Task<StreamingMediaProcess> StartAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task>? produceStandardInput,
        StreamingMediaProcessOptions? options = null, IAsyncDisposable? inputOwner = null,
        Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consumeStandardError = null,
        Func<CancellationToken, ValueTask>? completeStandardError = null,
        CancellationToken cancellationToken = default)
    {
        return StartCoreAsync(startInfo, produceStandardInput, options, inputOwner,
            consumeStandardError, completeStandardError, true, false, cancellationToken);
    }

    /// <summary>Starts a stderr-only conversion through the same retained process and input owner.</summary>
    /// <param name="startInfo">Hidden launch with literal arguments and only stderr redirected.</param>
    /// <param name="options">Completion grace and diagnostic context; no whole-run deadline.</param>
    /// <param name="inputOwner">Input lifetime transferred after validation and the initial cancellation check.</param>
    /// <param name="cancellationToken">Original caller cancellation.</param>
    /// <returns>The existing lifecycle owner, whose conversion result is completed separately.</returns>
    internal static Task<StreamingMediaProcess> StartConversionAsync(ProcessStartInfo startInfo,
        StreamingMediaProcessOptions options, IAsyncDisposable? inputOwner, CancellationToken cancellationToken)
    {
        return StartCoreAsync(startInfo, null, options, inputOwner, null, null, false, false, cancellationToken);
    }

    /// <summary>Starts a stderr-reporting conversion with optional binary input through the existing lifecycle owner.</summary>
    /// <param name="startInfo">
    ///     Hidden literal-argument launch with stderr redirected, stdout unredirected and optional
    ///     matching stdin.
    /// </param>
    /// <param name="produceStandardInput">Optional cancellable producer borrowing stdin until completion.</param>
    /// <param name="options">Existing completion grace and diagnostic context, without a whole-run deadline.</param>
    /// <param name="inputOwner">Transferred input retained behind every process and callback prerequisite.</param>
    /// <param name="consumeStandardError">Optional sequential consumer of chunks borrowed until its ValueTask completes.</param>
    /// <param name="completeStandardError">Optional callback after actual stderr EOF and preceding chunks.</param>
    /// <param name="cancellationToken">Original caller cancellation, also initiating ordered retirement.</param>
    /// <returns>The existing owner, completed with nonzero-exit result policy and retired by the common owning runner.</returns>
    internal static Task<StreamingMediaProcess> StartConversionAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task>? produceStandardInput, StreamingMediaProcessOptions options,
        IAsyncDisposable? inputOwner, Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consumeStandardError,
        Func<CancellationToken, ValueTask>? completeStandardError, CancellationToken cancellationToken)
    {
        return StartCoreAsync(startInfo, produceStandardInput, options, inputOwner, consumeStandardError,
            completeStandardError, false, false, cancellationToken);
    }

    /// <summary>Starts an owning streamed-input conversion whose stdout and stderr are bounded text diagnostics.</summary>
    /// <param name="startInfo">Hidden launch with literal arguments and stdin, stdout and stderr redirected.</param>
    /// <param name="produceStandardInput">The cancellable input producer which returns a task promptly.</param>
    /// <param name="options">Completion grace and diagnostic context; no whole-run deadline.</param>
    /// <param name="inputOwner">Input lifetime transferred after validation and the initial cancellation check.</param>
    /// <param name="cancellationToken">Original caller cancellation.</param>
    /// <returns>The existing process owner, completed and retired by the common owning runner.</returns>
    /// <exception cref="ArgumentNullException">The input producer is null.</exception>
    /// <remarks>The original nonzero exit status remains a result; text readers and producer are owned until retirement.</remarks>
    internal static Task<StreamingMediaProcess> StartDiagnosticConversionAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task> produceStandardInput, StreamingMediaProcessOptions options,
        IAsyncDisposable? inputOwner, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(produceStandardInput);
        return StartCoreAsync(startInfo, produceStandardInput, options, inputOwner, null, null, false, true,
            cancellationToken);
    }

    /// <summary>
    ///     Starts a file-input conversion with both output pipes drained as bounded diagnostic text and no stdin
    ///     producer.
    /// </summary>
    /// <param name="startInfo">Hidden literal-argument launch with stdout and stderr redirected, without redirected stdin.</param>
    /// <param name="options">Existing completion policy and optional explicit execution limits.</param>
    /// <param name="inputOwner">Input lifetime transferred after launch-policy validation and memory admission.</param>
    /// <param name="cancellationToken">The original caller cancellation token.</param>
    /// <returns>The existing streaming lifecycle owner, including its single retained process job.</returns>
    internal static Task<StreamingMediaProcess> StartDiagnosticConversionAsync(ProcessStartInfo startInfo,
        StreamingMediaProcessOptions options, IAsyncDisposable? inputOwner, CancellationToken cancellationToken)
    {
        return StartCoreAsync(startInfo, null, options, inputOwner, null, null, false, true, cancellationToken);
    }

    /// <summary>Validates and launches the streaming or owning conversion output profiles without duplicating retirement.</summary>
    /// <param name="startInfo">Immutable launch configuration.</param>
    /// <param name="produceStandardInput">Optional streaming input producer.</param>
    /// <param name="options">Completion and diagnostic policy.</param>
    /// <param name="inputOwner">Transferred prepared-input owner.</param>
    /// <param name="consumeStandardError">Optional streaming diagnostic parser.</param>
    /// <param name="completeStandardError">Optional streaming diagnostic EOF callback.</param>
    /// <param name="streamingOutput">Whether stdout is redirected and consumed through demand-driven reads.</param>
    /// <param name="diagnosticOutput">Whether stdout is redirected and drained as bounded text instead of streamed bytes.</param>
    /// <param name="cancellationToken">Original lifetime cancellation.</param>
    /// <returns>The launched exclusive owner.</returns>
    private static async Task<StreamingMediaProcess> StartCoreAsync(ProcessStartInfo startInfo,
        Func<Stream, CancellationToken, Task>? produceStandardInput,
        StreamingMediaProcessOptions? options, IAsyncDisposable? inputOwner,
        Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consumeStandardError,
        Func<CancellationToken, ValueTask>? completeStandardError, bool streamingOutput, bool diagnosticOutput,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(startInfo);
        options ??= new StreamingMediaProcessOptions();
        if (startInfo.UseShellExecute || !startInfo.CreateNoWindow ||
            startInfo.RedirectStandardOutput != (streamingOutput || diagnosticOutput) ||
            !startInfo.RedirectStandardError || startInfo.RedirectStandardInput != (produceStandardInput != null) ||
            !string.IsNullOrEmpty(startInfo.Arguments))
        {
            string profile;
            if (streamingOutput)
            {
                profile =
                    $"{options.DiagnosticName} streaming processes require ArgumentList, UseShellExecute=false, " +
                    "CreateNoWindow=true, redirected stdout/stderr, and stdin redirected exactly when a producer is supplied.";
            }
            else if (diagnosticOutput)
            {
                profile =
                    $"{options.DiagnosticName} owning diagnostic conversions require ArgumentList, UseShellExecute=false, " +
                    "CreateNoWindow=true, redirected stdout/stderr, and stdin redirected exactly when a producer is supplied.";
            }
            else
            {
                profile = produceStandardInput is null
                    ? $"{options.DiagnosticName} owning conversions require ArgumentList, UseShellExecute=false, " +
                      "CreateNoWindow=true, redirected stderr, and no redirected stdin or stdout."
                    : $"{options.DiagnosticName} owning conversions require ArgumentList, UseShellExecute=false, " +
                      "CreateNoWindow=true, redirected stderr/stdin, and no redirected stdout.";
            }

            throw new ArgumentException(profile, nameof(startInfo));
        }

        var execution = options.ExecutionLimits is { } limits
            ? new MediaProcessExecution(limits, options.DiagnosticName, cancellationToken)
            : null;
        var owner = new StreamingMediaProcess(startInfo, options, inputOwner, diagnosticOutput, execution,
            cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (execution?.DeadlineExpired == true)
            {
                throw owner.CreateDeadlineFailure();
            }

            owner._started = owner._process.Start();
            if (!owner._started)
            {
                throw new InvalidOperationException($"{options.DiagnosticName} process could not be started.");
            }

            if (OperatingSystem.IsWindows())
            {
                owner._job =
                    WindowsJobObject.AssignIfRunning(owner._process, options.ExecutionLimits?.MaximumMemoryBytes);
            }

            execution?.Attach(owner._process, owner._job);
            if (owner._process.HasExited)
            {
                owner._exit.TrySetResult();
            }

            if (streamingOutput)
            {
                owner._outputPipe = owner._process.StandardOutput.BaseStream;
            }

            owner._errorReader = owner._process.StandardError;
            owner.StandardErrorCompletion = owner.DrainErrorAsync(consumeStandardError, completeStandardError);
            if (diagnosticOutput)
            {
                owner._outputReader = owner._process.StandardOutput;
                owner._outputCompletion = owner.DrainOutputDiagnosticsAsync();
            }

            if (produceStandardInput != null)
            {
                owner._inputPipe = owner._process.StandardInput.BaseStream;
                owner.StandardInputCompletion = owner.ProduceInputAsync(produceStandardInput);
            }

            owner._registration = cancellationToken.UnsafeRegister(static state =>
            {
                var process = (StreamingMediaProcess)state!;
                ObserveInBackground(process.DisposeAsync().AsTask());
            }, owner);
            ObserveInBackground(owner.MonitorPipeAsync(owner.StandardErrorCompletion));
            ObserveInBackground(owner.MonitorPipeAsync(owner._outputCompletion));
            ObserveInBackground(owner.MonitorPipeAsync(owner.StandardInputCompletion));
            if (execution is not null)
            {
                owner._executionObservation = owner.MonitorExecutionAsync();
                ObserveInBackground(owner._executionObservation);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return owner;
        }
        catch (Exception failure)
        {
            await owner.CleanupPreservingFailureAsync(failure).ConfigureAwait(false);
            owner.ThrowCallerCancellation(failure, cancellationToken);
            throw;
        }
    }

    /// <summary>Returns either owning conversion profile's original exit code after bounded diagnostic completion.</summary>
    /// <param name="cancellationToken">The caller token whose identity is preserved during retirement.</param>
    /// <returns>Original exit status and bounded diagnostic text, including nonzero conversion results.</returns>
    /// <remarks>The caller still must retire this owner before publishing output or releasing prerequisites.</remarks>
    internal Task<MediaProcessResult> CompleteConversionAsync(CancellationToken cancellationToken)
    {
        return CompleteConversionCoreAsync(false, cancellationToken);
    }

    /// <summary>Completes conversion with grace triggered by producer completion or parent exit, excluding stderr EOF alone.</summary>
    /// <param name="cancellationToken">The original caller token preserved through failure and retirement.</param>
    /// <returns>Original exit status after the process, producer and diagnostic callbacks complete.</returns>
    /// <remarks>The owning runner must retire this owner before publishing output or releasing prerequisites.</remarks>
    internal Task<MediaProcessResult> CompleteConversionAfterInputAsync(CancellationToken cancellationToken)
    {
        return CompleteConversionCoreAsync(true, cancellationToken);
    }

    /// <summary>Publishes one conversion completion task using the caller-selected existing-owner trigger.</summary>
    /// <param name="afterInput">True starts grace after producer completion or exit; false retains diagnostic EOF or exit.</param>
    /// <param name="cancellationToken">The caller token whose original identity takes precedence over internal cancellation.</param>
    /// <returns>The shared completion result without releasing input ownership.</returns>
    private async Task<MediaProcessResult> CompleteConversionCoreAsync(bool afterInput,
        CancellationToken cancellationToken)
    {
        Task<MediaProcessResult> completion;
        lock (_gate)
        {
            ThrowIfUnavailable();
            completion = _completion ??= CompleteCoreAsync(false, afterInput);
        }

        try
        {
            return await completion.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            ThrowCallerCancellation(failure, cancellationToken);
            _failure?.Throw();
            throw;
        }
    }

    /// <summary>Validates a drained decoder's exit status and stderr completion without consuming or discarding output.</summary>
    /// <param name="cancellationToken">Cancellation aborts the owned decoder and retains this token's identity.</param>
    /// <returns>The zero exit code and bounded diagnostic text; StandardOutput is empty because bytes were streamed.</returns>
    /// <exception cref="InvalidOperationException">The consumer has not yet observed stdout EOF.</exception>
    /// <exception cref="InvalidDataException">The decoder exits with a nonzero code.</exception>
    /// <exception cref="TimeoutException">Exit or stderr does not complete within the configured EOF grace.</exception>
    public async Task<MediaProcessResult> CompleteAsync(CancellationToken cancellationToken = default)
    {
        Task<MediaProcessResult> completion;
        lock (_gate)
        {
            ThrowIfUnavailable();
            if (!_eof)
            {
                throw new InvalidOperationException("Read stdout to EOF before completing a streaming media process.");
            }

            completion = _completion ??= CompleteCoreAsync();
        }

        try
        {
            return await completion.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            await CleanupPreservingFailureAsync(failure).ConfigureAwait(false);
            ThrowCallerCancellation(failure, cancellationToken);
            _failure?.Throw();
            throw;
        }
    }

    /// <summary>Performs a single direct pipe read and verifies completion before exposing EOF.</summary>
    /// <param name="buffer">Borrowed destination storage.</param>
    /// <param name="cancellationToken">Cancellation aborts the entire decoder.</param>
    /// <returns>The read byte count, or verified EOF.</returns>
    /// <exception cref="InvalidOperationException">Another stdout read is already pending.</exception>
    internal async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
        {
            throw new InvalidOperationException("Only one streaming stdout read may be pending.");
        }

        try
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                Task<int> read;
                lock (_gate)
                {
                    ThrowIfUnavailable();
                    if (buffer.IsEmpty)
                    {
                        return 0;
                    }

                    if (_eof)
                    {
                        return 0;
                    }

                    read = _pendingRead = _outputPipe!.ReadAsync(buffer, _ioToken).AsTask();
                }

                using var readCancellation =
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _ioToken);
                var token = readCancellation.Token;
                var observed = AwaitReadAsync(read, token);
                ObserveInBackground(observed);
                var count = _options.ReadTimeout is { } timeout
                    ? await observed.WaitAsync(timeout, token).ConfigureAwait(false)
                    : await observed.ConfigureAwait(false);
                if (count != 0)
                {
                    return count;
                }

                lock (_gate)
                {
                    _eof = true;
                }

                await CompleteAsync(cancellationToken).ConfigureAwait(false);
                return 0;
            }
            catch (Exception failure)
            {
                await CleanupPreservingFailureAsync(failure).ConfigureAwait(false);
                ThrowCallerCancellation(failure, cancellationToken);
                _failure?.Throw();
                throw;
            }
        }
        finally
        {
            Volatile.Write(ref _reading, 0);
        }
    }

    /// <summary>Watches active demand for callback faults and bounds stalled output after parent exit or input EOF.</summary>
    /// <param name="read">The actual OS pipe read retained through cleanup.</param>
    /// <param name="token">Combined read/lifetime cancellation.</param>
    /// <returns>The completed direct read without copying its payload.</returns>
    private async Task<int> AwaitReadAsync(Task<int> read, CancellationToken token)
    {
        var first = await (_inputPipe is null
                ? Task.WhenAny(read, _pipeFailure.Task, _exit.Task)
                : Task.WhenAny(read, _pipeFailure.Task, _exit.Task, StandardInputCompletion))
            .WaitAsync(token).ConfigureAwait(false);
        if (first == _pipeFailure.Task)
        {
            await _pipeFailure.Task.ConfigureAwait(false);
        }

        if (first == read)
        {
            return await read.ConfigureAwait(false);
        }

        if (first == StandardInputCompletion)
        {
            await StandardInputCompletion.ConfigureAwait(false);
        }

        var remaining = await Task.WhenAny(read, _pipeFailure.Task)
            .WaitAsync(_options.CompletionGrace, token).ConfigureAwait(false);
        await remaining.ConfigureAwait(false);
        return await read.ConfigureAwait(false);
    }

    /// <summary>Completes the admitted output profile while observing pipe faults independently of a live process.</summary>
    /// <param name="requireSuccess">Streaming requires zero exit; conversion retains the original result.</param>
    /// <param name="afterInput">Conversion grace starts after producer completion or parent exit instead of diagnostic EOF.</param>
    /// <returns>Exit status after all owned output has completed.</returns>
    private async Task<MediaProcessResult> CompleteCoreAsync(bool requireSuccess = true, bool afterInput = false)
    {
        if (!requireSuccess)
        {
            // Each conversion profile waits for its explicit trigger before starting completion grace.
            Task<Task> trigger;
            if (afterInput)
            {
                trigger = Task.WhenAny(_exit.Task, StandardInputCompletion, _pipeFailure.Task);
            }
            else if (_capturesOutputDiagnostics)
            {
                trigger = Task.WhenAny(_exit.Task, StandardErrorCompletion, _outputCompletion, _pipeFailure.Task);
            }
            else
            {
                trigger = Task.WhenAny(_exit.Task, StandardErrorCompletion, _pipeFailure.Task);
            }

            var first = await trigger.WaitAsync(_ioToken).ConfigureAwait(false);
            await first.ConfigureAwait(false);
        }

        var all = Task.WhenAll(_exit.Task, StandardErrorCompletion, _outputCompletion, StandardInputCompletion);
        ObserveInBackground(all);
        var completed = await Task.WhenAny(all, _pipeFailure.Task)
            .WaitAsync(_options.CompletionGrace, _ioToken).ConfigureAwait(false);
        await completed.ConfigureAwait(false);
        _callerCancellation.ThrowIfCancellationRequested();
        MediaProcessMemoryUsage? memory = null;
        if (_execution is not null)
        {
            if (_execution.Failure.IsCompleted)
            {
                await _execution.Failure.ConfigureAwait(false);
            }

            if (_execution.DeadlineExpired)
            {
                throw CreateDeadlineFailure();
            }

            var observations = _execution.CompleteObservationsAsync();
            _executionCompletion = observations;
            ObserveInBackground(observations);
            try
            {
                memory = await observations.WaitAsync(_execution.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_execution.DeadlineExpired &&
                                                     !_callerCancellation.IsCancellationRequested)
            {
                if (_execution.Failure.IsCompleted)
                {
                    await _execution.Failure.ConfigureAwait(false);
                }

                throw CreateDeadlineFailure();
            }
        }

        if (requireSuccess && _process.ExitCode != 0)
        {
            throw new InvalidDataException($"{_options.DiagnosticName} process exited with code {_process.ExitCode}. " +
                                           StandardError);
        }

        return new MediaProcessResult(_process.ExitCode, StandardError, Array.Empty<byte>())
        {
            StandardOutputText = _outputDiagnostics.GetText(),
            MemoryUsage = memory
        };
    }

    /// <summary>Drains stdout diagnostic text in fixed chunks using the existing bounded prefix and suffix retention.</summary>
    /// <returns>Completion after actual stdout EOF; failure is monitored before process or input retirement.</returns>
    /// <remarks>This reader has no producer-EOF or idle timeout; quiet conversion work remains active until cancellation.</remarks>
    private async Task DrainOutputDiagnosticsAsync()
    {
        var buffer = new char[4096];
        while (true)
        {
            var count = await _outputReader!.ReadAsync(buffer.AsMemory(), _ioToken).ConfigureAwait(false);
            if (count == 0)
            {
                return;
            }

            _outputDiagnostics.Append(buffer.AsSpan(0, count));
        }
    }

    /// <summary>Drains stderr in fixed chunks, retaining bounded diagnostics before invoking an optional incremental parser.</summary>
    /// <param name="consume">The optional sequential bounded consumer.</param>
    /// <param name="complete">The optional actual-EOF callback.</param>
    private async Task DrainErrorAsync(Func<ReadOnlyMemory<char>, CancellationToken, ValueTask>? consume,
        Func<CancellationToken, ValueTask>? complete)
    {
        var buffer = new char[4096];
        var token = _ioToken;
        while (true)
        {
            var count = await _errorReader!.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
            if (count == 0)
            {
                if (complete != null)
                {
                    await complete(token).ConfigureAwait(false);
                }

                return;
            }

            _diagnostics.Append(buffer.AsSpan(0, count));
            if (consume != null)
            {
                await consume(buffer.AsMemory(0, count), token).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Feeds caller-produced bytes without buffering and closes stdin to signal actual input EOF.</summary>
    /// <param name="produce">The cancellable sequential producer of borrowed input.</param>
    private async Task ProduceInputAsync(Func<Stream, CancellationToken, Task> produce)
    {
        // Publish the task before a synchronous producer can fail and trigger retirement.
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        try
        {
            _ioToken.ThrowIfCancellationRequested();
            await produce(_inputPipe!, _ioToken).ConfigureAwait(false);
        }
        finally
        {
            CloseReader(_inputPipe);
        }
    }

    /// <summary>Aborts a process whose input producer or diagnostic parser fails, including while stdout is idle.</summary>
    /// <param name="operation">The published pipe callback task, which cleanup also drains.</param>
    private async Task MonitorPipeAsync(Task operation)
    {
        try
        {
            await operation.ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            Exception primary;
            lock (_gate)
            {
                if (_disposal != null)
                {
                    return;
                }

                _failure ??= ExceptionDispatchInfo.Capture(failure);
                primary = _failure.SourceException;
                _pipeFailure.TrySetException(primary);
            }

            await CleanupPreservingFailureAsync(primary).ConfigureAwait(false);
        }
    }

    /// <summary>Publishes deadline or watchdog failure before starting ordered cleanup, including when output is quiet.</summary>
    /// <returns>Completion after policy observation stops or its failure has been retained by the existing lifecycle owner.</returns>
    /// <remarks>Cleanup is observed separately so disposal can join this task without awaiting itself.</remarks>
    private async Task MonitorExecutionAsync()
    {
        var execution = _execution!;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(execution.Token, _ioToken);
        Exception? failure = null;
        try
        {
            var first = await Task.WhenAny(execution.Failure, Task.Delay(Timeout.InfiniteTimeSpan, stop.Token))
                .ConfigureAwait(false);
            await first.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_ioToken.IsCancellationRequested ||
                                                 _callerCancellation.IsCancellationRequested)
        {
            return;
        }
        catch (OperationCanceledException) when (execution.DeadlineExpired)
        {
            failure = CreateDeadlineFailure();
        }
        catch (Exception error)
        {
            failure = error;
        }

        if (failure is null)
        {
            return;
        }

        Exception primary;
        lock (_gate)
        {
            if (_disposal is not null)
            {
                return;
            }

            _failure ??= ExceptionDispatchInfo.Capture(failure);
            primary = _failure.SourceException;
            _pipeFailure.TrySetException(primary);
        }

        ObserveInBackground(CleanupPreservingFailureAsync(primary));
    }

    /// <summary>Reports the explicit whole-run deadline without exposing an internal cancellation token.</summary>
    /// <returns>The bounded operation's timeout including its retained diagnostic context.</returns>
    private TimeoutException CreateDeadlineFailure()
    {
        return new TimeoutException(
            $"{_options.DiagnosticName} process exceeded its whole-run deadline. {StandardError}");
    }

    /// <summary>Drains assigned Windows processes or the live tree, then callbacks and readers, before releasing input.</summary>
    private async Task DisposeCoreAsync()
    {
        // Always yield so the shared disposal task is published before callbacks observe cancellation.
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        if (_processRetired)
        {
            if (!_inputRetired && _inputOwner != null)
            {
                await _inputOwner.DisposeAsync().ConfigureAwait(false);
            }

            _inputRetired = true;
            return;
        }

        _registration.Unregister();
        _cancellationCallbacks ??= _ioCancellation.CancelAsync();
        Exception? cleanupFailure = null;
        if (_execution is not null)
        {
            if (_executionStop is null || _executionStop.IsFaulted || _executionStop.IsCanceled)
            {
                _executionStop = _execution.StopAsync();
                ObserveInBackground(_executionStop);
            }

            try
            {
                await _executionStop.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                cleanupFailure ??= failure;
            }

            try
            {
                await _executionCompletion.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                if (!_executionCompletion.IsCompleted)
                {
                    cleanupFailure ??= failure;
                }
            }
        }

        if (OperatingSystem.IsWindows() && _job is not null)
        {
            try
            {
                await _job.TerminateAndDrainAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                cleanupFailure ??= failure;
            }
        }

        if (_started)
        {
            Exception? terminationFailure = null;
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(true);
                }
            }
            catch (Exception failure) when (failure is InvalidOperationException or Win32Exception
                                                or NotSupportedException)
            {
                terminationFailure = failure;
            }

            try
            {
                await WaitForProcessSignalAsync().ConfigureAwait(false);
                _exit.TrySetResult();
            }
            catch (Exception failure) when (failure is InvalidOperationException or Win32Exception or TimeoutException
                                                or NotSupportedException)
            {
                cleanupFailure ??= terminationFailure ?? failure;
            }
        }

        CloseReader(_outputPipe);
        CloseReader(_outputReader);
        CloseReader(_errorReader);
        CloseReader(_inputPipe);
        Task<int>? pending;
        lock (_gate)
        {
            pending = _pendingRead;
        }

        foreach (var operation in pending is null
                     ? new[]
                     {
                         StandardErrorCompletion, _outputCompletion, StandardInputCompletion, _cancellationCallbacks,
                         _executionObservation
                     }
                     : new[]
                     {
                         StandardErrorCompletion, _outputCompletion, StandardInputCompletion, _cancellationCallbacks,
                         _executionObservation, pending
                     })
        {
            try
            {
                await operation.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
            }
            catch (TimeoutException failure)
            {
                cleanupFailure ??= failure;
                ObserveInBackground(operation);
            }
            catch
            {
                /* A completed canceled or failed callback no longer holds the borrowed input. */
            }
        }

        ObserveInBackground(_pipeFailure.Task);
        if (cleanupFailure != null)
        {
            throw new IOException(
                $"{_options.DiagnosticName} process cleanup did not finish; its input remains retained.",
                cleanupFailure);
        }

        _process.Exited -= OnExited;
        _process.Dispose();
        _ioCancellation.Dispose();
        if (_execution is not null)
        {
            await _execution.DisposeAsync().ConfigureAwait(false);
        }

        _processRetired = true;
        if (_inputOwner != null)
        {
            await _inputOwner.DisposeAsync().ConfigureAwait(false);
        }

        _inputRetired = true;
    }

    /// <summary>Requires the actual process handle to signal before its handle or prepared input can retire.</summary>
    /// <returns>Completion after the bounded native process wait succeeds.</returns>
    /// <exception cref="TimeoutException">The native wait or its bounded asynchronous observation did not finish.</exception>
    /// <exception cref="InvalidOperationException">The started process no longer has a usable associated handle.</exception>
    /// <exception cref="Win32Exception">Windows rejects the process-handle wait.</exception>
    /// <remarks>
    ///     HasExited and Exited may observe an exit code before the native process handle signals.
    ///     WaitForExit(int) waits on that handle even when HasExited is cached. Its worker is never canceled;
    ///     a timed-out observer retains the worker, process and input until an explicit cleanup retry succeeds.
    /// </remarks>
    private async Task WaitForProcessSignalAsync()
    {
        if (_processSignalWait is { IsCompleted: true })
        {
            _processSignalWait = null;
        }

        _processSignalWait ??= Task.Run(
            () => _process.WaitForExit(checked((int)CleanupGrace.TotalMilliseconds)), CancellationToken.None);
        var pending = _processSignalWait;
        ObserveInBackground(pending);
        var signaled = await pending.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
        if (!signaled)
        {
            throw new TimeoutException("The owned process handle did not signal within the bounded cleanup wait.");
        }
    }

    /// <summary>Preserves the primary processing failure if bounded process cleanup also fails.</summary>
    /// <param name="failure">The original error whose identity remains observable.</param>
    private async Task CleanupPreservingFailureAsync(Exception failure)
    {
        try
        {
            await DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception cleanup)
        {
            failure.Data["StreamingMediaProcess.CleanupFailure"] = cleanup;
            failure.Data[RetirementDataKey] = this;
        }
    }

    /// <summary>Rejects new operations after original lifetime cancellation, parser failure or disposal, in that order.</summary>
    private void ThrowIfUnavailable()
    {
        _callerCancellation.ThrowIfCancellationRequested();
        _failure?.Throw();
        ObjectDisposedException.ThrowIf(_disposal != null, this);
    }

    /// <summary>Restores caller token identity instead of leaking the internal linked cleanup token.</summary>
    /// <param name="failure">The original failure whose retained-cleanup data must survive token translation.</param>
    /// <param name="readCancellation">The token of the current public read or completion call.</param>
    private void ThrowCallerCancellation(Exception failure, CancellationToken readCancellation)
    {
        var token = _callerCancellation.IsCancellationRequested ? _callerCancellation : readCancellation;
        if (!token.IsCancellationRequested ||
            (failure is OperationCanceledException canceled && canceled.CancellationToken == token))
        {
            return;
        }

        var translated = new OperationCanceledException(token);
        foreach (var key in failure.Data.Keys)
        {
            translated.Data[key] = failure.Data[key];
        }

        throw translated;
    }

    /// <summary>Signals exact parent exit independently of inherited pipe handles.</summary>
    /// <param name="sender">The owned process.</param>
    /// <param name="args">Unused exit event data.</param>
    private void OnExited(object? sender, EventArgs args)
    {
        _exit.TrySetResult();
    }

    /// <summary>Closes an owned pipe without replacing the operation's original failure.</summary>
    /// <param name="reader">The owned pipe, if startup reached it.</param>
    private static void CloseReader(IDisposable? reader)
    {
        try
        {
            reader?.Dispose();
        }
        catch (Exception failure) when (failure is IOException or ObjectDisposedException)
        {
            // A concurrent abort may already have closed the same pipe; preserve the primary failure.
        }
    }

    /// <summary>Observes failures on lifecycle tasks that may finish after an independently observed cancellation.</summary>
    /// <param name="task">The task whose eventual fault must not be unobserved.</param>
    private static void ObserveInBackground(Task task)
    {
        _ = task.ContinueWith(completed => { _ = completed.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
