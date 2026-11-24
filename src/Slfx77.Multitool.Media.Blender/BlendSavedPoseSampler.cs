// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Runs one background Blender process to sample a staged direct-rig file and reads its receipt.</summary>
/// <remarks>
///     <para>
///         The process is launched like the other native Blender steps: the located executable (and, when the writer
///         holds one, its pinned lease, checked before and after the run), background mode, factory startup, Python
///         exit code 1, the writer's execution limits (deadline and memory ceiling) and the caller's token. It opens
///         the staged file, never saves it and never changes it on disk.
///     </para>
///     <para>
///         The request, the JSON index and the binary positions are created in the caller's working directory (the
///         writer's own temporary directory) and are removed when this call returns, whatever the outcome. If the
///         process outlives a timeout or cancellation, a file it still holds stays in that directory, which the
///         writer's retirement removes with the directory once the process has exited.
///     </para>
/// </remarks>
internal static class BlendSavedPoseSampler
{
    /// <summary>The sampling script's file name beside the import script.</summary>
    internal const string ScriptFileName = "sample_saved_pose.py";

    private const string DiagnosticName = "Blender saved-pose sampling";
    private const int MaximumStandardOutputBytes = 64 * 1024;
    private const string RequestFileName = "saved-pose-request.json";
    private const string IndexFileName = "saved-pose-receipt.json";
    private const string PositionsFileName = "saved-pose-positions.bin";

    /// <summary>Samples the staged file at the request's times and hands the open receipt to a consumer.</summary>
    /// <typeparam name="T">The consumer's result.</typeparam>
    /// <param name="environment">The located Blender and the writer's execution limits.</param>
    /// <param name="executable">The writer's pinned executable, or null when it holds none.</param>
    /// <param name="stagedPath">The complete staged .blend.</param>
    /// <param name="workingDirectory">An existing directory the caller owns for the temporary files.</param>
    /// <param name="request">The clips and times to sample.</param>
    /// <param name="consume">Reads the receipt while its files exist; it runs synchronously within this call.</param>
    /// <param name="token">The writer's deadline and caller cancellation.</param>
    /// <returns>The consumer's result.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Blender was not located or the pinned executable changed, the saved structure is refused, or the consumer
    ///     refuses the file.
    /// </exception>
    /// <exception cref="FileNotFoundException">The sampling script is not beside the import script.</exception>
    /// <exception cref="InvalidDataException">Blender failed or its receipt is malformed.</exception>
    /// <exception cref="TimeoutException">The process deadline or completion grace expired.</exception>
    /// <exception cref="ProcessMemoryLimitException">Admission or the memory watchdog rejected the run.</exception>
    /// <exception cref="OperationCanceledException">The deadline or the caller canceled.</exception>
    internal static async Task<T> SampleAsync<T>(BlendWriterEnvironment environment, BlendExecutableLease? executable,
        string stagedPath, string workingDirectory, BlendSavedPoseRequest request,
        Func<BlendSavedPoseReceipt, CancellationToken, T> consume, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagedPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(consume);
        token.ThrowIfCancellationRequested();
        if (environment.ExecutablePath is not { } path)
        {
            throw new InvalidOperationException(ModelBlendWriter.NotLocatedMessage);
        }

        var script = ResolveScriptPath();
        RequireExecutable(path, executable);
        var requestPath = Path.Combine(workingDirectory, RequestFileName);
        var indexPath = Path.Combine(workingDirectory, IndexFileName);
        var positionsPath = Path.Combine(workingDirectory, PositionsFileName);
        try
        {
            await WriteRequestAsync(request, requestPath, token).ConfigureAwait(false);
            var start = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in BuildArguments(script, stagedPath, requestPath, indexPath, positionsPath))
            {
                start.ArgumentList.Add(argument);
            }

            var options = new MediaProcessOptions(MaximumStandardOutputBytes, diagnosticName: DiagnosticName)
            {
                ExecutionLimits = environment.ExecutionLimits
            };
            var result = await MediaProcessRunner.RunAsync(start, options, token).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new InvalidDataException(
                    $"Blender saved-pose sampling failed: {BlenderRun.Tail(result.StandardError)}");
            }

            RequireExecutable(path, executable);
            var index = await ReadIndexAsync(indexPath, token).ConfigureAwait(false);
            await using var positions = new FileStream(positionsPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                1 << 16, FileOptions.SequentialScan);
            var receipt = BlendSavedPoseReceipt.Open(index, positions, request, token);
            var accepted = consume(receipt, token);
            token.ThrowIfCancellationRequested();
            return accepted;
        }
        finally
        {
            DeleteOwnedFiles(requestPath, indexPath, positionsPath);
        }
    }

    /// <summary>Builds the arguments: background, factory startup, exit code 1, the script, its four paths.</summary>
    /// <returns>The literal arguments in order.</returns>
    internal static IReadOnlyList<string> BuildArguments(string scriptPath, string stagedPath, string requestPath,
        string indexPath, string positionsPath)
    {
        return
        [
            "--background", "--factory-startup", "--python-exit-code", "1", "--python", scriptPath,
            "--", stagedPath, requestPath, indexPath, positionsPath
        ];
    }

    /// <summary>Resolves the sampling script copied beside the import script by the project file.</summary>
    /// <exception cref="FileNotFoundException">The script is missing.</exception>
    private static string ResolveScriptPath()
    {
        var script = Path.Combine(Path.GetDirectoryName(BlenderRun.ResolveScriptPath())!, ScriptFileName);
        if (!File.Exists(script))
        {
            throw new FileNotFoundException("The Blender saved-pose sampling script is missing.", script);
        }

        return script;
    }

    /// <summary>Requires the pinned executable, when the writer holds one, to still be the launched path.</summary>
    private static void RequireExecutable(string path, BlendExecutableLease? executable)
    {
        if (executable is not null && !executable.MatchesExecutablePath(path))
        {
            throw new InvalidOperationException(
                "Saved-pose sampling requires the same pinned Blender executable as the rest of this write.");
        }
    }

    /// <summary>Creates the request file exclusively with the request's exact bytes.</summary>
    private static async Task WriteRequestAsync(BlendSavedPoseRequest request, string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(request.Bytes, token).ConfigureAwait(false);
    }

    /// <summary>Reads the bounded JSON index.</summary>
    /// <exception cref="InvalidDataException">The index is empty or exceeds its byte allowance.</exception>
    private static async Task<byte[]> ReadIndexAsync(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length is <= 0 or > BlendSavedPoseReceipt.MaximumIndexBytes)
        {
            throw new InvalidDataException("The saved-pose receipt index exceeds its byte allowance.");
        }

        var bytes = new byte[checked((int)stream.Length)];
        await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
        return bytes;
    }

    /// <summary>Removes the three owned files; the directory belongs to the caller.</summary>
    private static void DeleteOwnedFiles(params string[] paths)
    {
        foreach (var path in paths)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Cleanup never masks the sampling result; a file a live process holds is retired with the directory.
            }
        }
    }
}
