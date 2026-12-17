using System.Diagnostics;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Coordinates cache mutations across threads and processes using an operating-system file lease.</summary>
internal static class DiskCacheFileLease
{
    /// <summary>Waits at most two seconds for a lease, observing cancellation between attempts.</summary>
    /// <param name="path">A cache-owned lease file; the returned stream releases the lease when disposed.</param>
    /// <param name="cancellationToken">Cancels waiting without changing entries.</param>
    /// <returns>A caller-owned exclusive stream whose lifetime bounds the critical section.</returns>
    /// <exception cref="IOException">The lease remains unavailable for two seconds.</exception>
    /// <exception cref="InvalidDataException">The lease file contains unexpected data.</exception>
    public static FileStream Acquire(string path, CancellationToken cancellationToken)
    {
        var file = new FileInfo(path);
        if (file.LinkTarget is not null || (file.Exists && (file.Attributes & FileAttributes.ReparsePoint) != 0))
        {
            throw new IOException("Disk cache lease files cannot be filesystem links.");
        }

        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var lease = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                if (lease.Length == 0)
                {
                    return lease;
                }

                lease.Dispose();
                throw new InvalidDataException("Disk cache lease files must be empty.");
            }
            catch (IOException) when (Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(2))
            {
                if (cancellationToken.WaitHandle.WaitOne(10))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
    }

    /// <summary>Atomically replaces a flushed metadata record while its caller holds the owning lease.</summary>
    /// <param name="pending">The flushed record beside its destination.</param>
    /// <param name="path">The root configuration or shard state marker to replace.</param>
    /// <param name="cancellationToken">Cancels a wait for temporary filesystem contention.</param>
    public static void ReplaceMetadata(string pending, string path, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                File.Move(pending, path, true);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
                                          Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(2))
            {
                // A reader may hold the record for a few microseconds without delete sharing on some file systems.
                if (cancellationToken.WaitHandle.WaitOne(10))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
    }
}
