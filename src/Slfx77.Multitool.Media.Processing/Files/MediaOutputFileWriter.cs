using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Files;

/// <summary>Closes one exclusively created output writer before its caller publishes or retires the stage file.</summary>
/// <remarks>
///     The caller owns the exact output path, publication and file deletion. The synchronous content callback must
///     finish all writes before returning normally and must not close the borrowed stream. If failure leaves
///     writer-dependent work pending, its exception must carry that work's asynchronous retirement owner under
///     <see cref="StreamingMediaProcess.RetirementDataKey" />. The writer remains retained behind that upstream owner;
///     failed writer retirement uses the same marker before the caller's file and input prerequisites.
///     Run this synchronous helper on existing background workers or CLI callers, not the UI thread.
/// </remarks>
public static class MediaOutputFileWriter
{
    /// <summary>Identifies independent writer cleanup failure without replacing the original content failure.</summary>
    public const string CleanupFailureDataKey = "MediaOutputFileWriter.CleanupFailure";

    /// <summary>Writes a new caller-owned stage using a 64 KiB sequential writer and awaits its exact close.</summary>
    /// <param name="path">The exact new file; an existing entry is never overwritten or deleted by this helper.</param>
    /// <param name="writeContent">A synchronous producer borrowing the writer until all content work completes.</param>
    /// <param name="cleanupFailureDataKey">
    ///     The diagnostic key for an independent close failure, preserving existing adapter
    ///     keys.
    /// </param>
    /// <param name="cancellationToken">Cancels admission and prevents successful completion after observed cancellation.</param>
    /// <exception cref="ArgumentException">The path or diagnostic key is blank.</exception>
    /// <exception cref="ArgumentNullException">The producer is null.</exception>
    /// <exception cref="IOException">Creating, writing, flushing or closing the owned writer fails.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <remarks>No directory is created, no file is deleted and no publication policy is selected here.</remarks>
    public static void Write(string path, Action<Stream> writeContent,
        string cleanupFailureDataKey = CleanupFailureDataKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Write(() => new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024,
            FileOptions.SequentialScan), writeContent, cleanupFailureDataKey, cancellationToken);
    }

    /// <summary>Transfers one factory-created writer for the same production lifecycle without owning a file path.</summary>
    /// <param name="createWriter">Creates and transfers the exclusive writer only after argument and token admission.</param>
    /// <param name="writeContent">The synchronous producer borrowing that exact writer.</param>
    /// <param name="cleanupFailureDataKey">The caller's existing key for an independent retirement failure.</param>
    /// <param name="cancellationToken">The original creation, content and completion lifetime.</param>
    /// <exception cref="ArgumentNullException">A factory or producer is null, or the factory returns no writer.</exception>
    /// <exception cref="ArgumentException">The cleanup diagnostic key is blank.</exception>
    /// <exception cref="Exception">Creation, content, flushing or writer retirement fails.</exception>
    /// <remarks>The factory seam permits controlled retirement failures in portable tests; it never owns source leases.</remarks>
    internal static void Write(Func<Stream> createWriter, Action<Stream> writeContent,
        string cleanupFailureDataKey = CleanupFailureDataKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(createWriter);
        ArgumentNullException.ThrowIfNull(writeContent);
        ArgumentException.ThrowIfNullOrWhiteSpace(cleanupFailureDataKey);
        Stream? writer = null;
        Exception? failure = null;
        var closeAttempted = false;
        try
        {
            writer = createWriter();
            ArgumentNullException.ThrowIfNull(writer);
            writeContent(writer);
            writer.Flush();
            cancellationToken.ThrowIfCancellationRequested();
            closeAttempted = true;
            CloseWriterAsync(writer).GetAwaiter().GetResult();
            writer = null;
        }
        catch (Exception error)
        {
            failure = error;
        }

        if (writer is not null)
        {
            if (closeAttempted || (failure is not null &&
                                   failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable))
            {
                RetainWriter(failure!, writer);
            }
            else
            {
                try
                {
                    CloseWriterAsync(writer).GetAwaiter().GetResult();
                }
                catch (Exception cleanup)
                {
                    if (failure is null)
                    {
                        failure = cleanup;
                    }
                    else
                    {
                        failure.Data[cleanupFailureDataKey] = cleanup;
                    }

                    RetainWriter(failure, writer);
                }
            }
        }

        if (failure is not null)
        {
            if (cancellationToken.IsCancellationRequested &&
                (failure is not OperationCanceledException canceled || canceled.CancellationToken != cancellationToken))
            {
                var translated = new OperationCanceledException(null, failure, cancellationToken);
                foreach (var key in failure.Data.Keys)
                {
                    translated.Data[key] = failure.Data[key];
                }

                failure = translated;
            }

            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Awaits one fresh disposal value exactly once without retaining a consumed ValueTask.</summary>
    /// <param name="writer">The exact owned writer whose close must finish before later prerequisites retire.</param>
    /// <returns>Completion after that one close attempt, preserving its original exception.</returns>
    private static async Task CloseWriterAsync(Stream writer)
    {
        await writer.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Retains the writer after any existing upstream owner, without attempting an eager second close.</summary>
    /// <param name="failure">The original fully observed failure receiving the ordered retirement owner.</param>
    /// <param name="writer">The exact failed or upstream-dependent output writer.</param>
    private static void RetainWriter(Exception failure, Stream writer)
    {
        var retirement = new MediaInputOwner(writer);
        failure.Data[StreamingMediaProcess.RetirementDataKey] =
            failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable upstream
                ? new MediaInputOwner(upstream, retirement)
                : retirement;
    }
}
