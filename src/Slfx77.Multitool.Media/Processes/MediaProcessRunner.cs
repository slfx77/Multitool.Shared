using System.ComponentModel;
using System.Diagnostics;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns one media process, its diagnostic pipe and optional bounded binary stdout capture.</summary>
/// <remarks>Inputs and output files remain caller-owned. Quiet execution has no overall deadline; completion
/// grace begins after an output pipe reaches EOF or the parent exits. Redirected stdin is unsupported.</remarks>
public static class MediaProcessRunner
{
    /// <summary>The retained diagnostic character budget, divided equally between prefix and suffix.</summary>
    public const int MaximumRetainedErrorCharacters = 1024 * 1024;
    private static readonly TimeSpan CleanupGrace = TimeSpan.FromSeconds(2);
    private static readonly MediaProcessOptions DefaultOptions = new();

    /// <summary>Runs one owned process while draining diagnostics and any explicitly admitted binary output.</summary>
    /// <param name="startInfo">Caller-owned immutable-for-the-call executable and literal arguments.</param>
    /// <param name="options">Immutable limits and diagnostic context, or null for stderr-only defaults.</param>
    /// <param name="cancellationToken">Caller cancellation, whose original identity is preserved on failure.</param>
    /// <returns>The original exit code and independently owned bounded output after all active output pipes complete.</returns>
    /// <exception cref="ArgumentException">Redirection, shell or window settings violate the selected profile.</exception>
    /// <exception cref="InvalidDataException">Captured stdout exceeds its explicit limit.</exception>
    /// <exception cref="TimeoutException">A parent or output pipe does not complete within grace after the first completion event.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the exception retains the original caller token.</exception>
    public static async Task<MediaProcessResult> RunAsync(ProcessStartInfo startInfo, MediaProcessOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(startInfo);
        options ??= DefaultOptions;
        ValidateStartInfo(startInfo, options);
        var completionGrace = options.CompletionGrace ?? TimeSpan.FromSeconds(30);
        using var ioCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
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
            cancellationToken.ThrowIfCancellationRequested();
            started = process.Start();
            if (!started) throw new InvalidOperationException($"{options.DiagnosticName} process could not be started.");

            // Parent exit remains independent of pipe EOF; inherited write handles can outlive it.
            if (process.HasExited) exit.TrySetResult();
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
            var first = await Task.WhenAny(all).WaitAsync(cancellationToken).ConfigureAwait(false);
            await first.ConfigureAwait(false);
            try
            {
                // Watch faults independently: WhenAll can otherwise hide a failed pipe behind a held peer.
                var finished = await Task.WhenAny(completion, pipeFailure.Task)
                    .WaitAsync(completionGrace, cancellationToken).ConfigureAwait(false);
                await finished.ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                var trigger = outputDrain is null ? "stderr EOF or parent exit" : "output pipe EOF or parent exit";
                throw new TimeoutException($"{options.DiagnosticName} process timed out while completing after {trigger}. " +
                    diagnostics.GetText(), ex);
            }
            cancellationToken.ThrowIfCancellationRequested();
            var bytes = outputDrain is null ? Array.Empty<byte>() : await outputDrain.ConfigureAwait(false);
            var standardError = diagnostics.GetText();
            cancellationToken.ThrowIfCancellationRequested();
            return new MediaProcessResult(process.ExitCode, standardError, bytes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        finally
        {
            await ioCancellation.CancelAsync().ConfigureAwait(false);
            if (started)
            {
                try
                {
                    // Target only the exact owned live tree; an exited parent's orphaned descendants are not rediscovered.
                    if (!process.HasExited) process.Kill(true);
                    else exit.TrySetResult();
                    await exit.Task.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or TimeoutException or NotSupportedException)
                {
                    // Preserve the caller's original failure when the process is gone or cannot be signaled.
                }
            }
            CloseReader(errorReader);
            CloseReader(outputReader);
            foreach (var drain in drains)
            {
                try { await drain.WaitAsync(CleanupGrace, CancellationToken.None).ConfigureAwait(false); }
                catch { ObserveLaterFault(drain); }
            }
            if (completion != null) ObserveLaterFault(completion);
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
            !startInfo.RedirectStandardInput && startInfo.RedirectStandardOutput == capture) return;
        var pipes = capture ? "redirected stdout, and no redirected stdin." : "and no redirected stdin or stdout.";
        throw new ArgumentException($"{options.DiagnosticName} processes require UseShellExecute=false, CreateNoWindow=true, redirected stderr, " +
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
            if (read == 0) return;
            diagnostics.Append(buffer.AsSpan(0, read));
        }
    }

    /// <summary>Publishes the first pipe failure independently of other pipe EOF and parent-exit completion.</summary>
    /// <param name="drain">An active output drain.</param>
    /// <param name="failure">The shared failure signal observed throughout completion grace.</param>
    private static void MonitorPipeFailure(Task drain, TaskCompletionSource failure)
    {
        _ = drain.ContinueWith(completed => failure.TrySetException(completed.Exception!.InnerExceptions),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>Closes one owned pipe read end without replacing the operation's original failure.</summary>
    /// <param name="reader">An owned reader, or null when launch never provided one.</param>
    private static void CloseReader(IDisposable? reader)
    {
        try { reader?.Dispose(); }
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
