namespace Slfx77.Multitool.Media.Processes;

/// <summary>Captures an explicitly bounded binary output pipe without accepting a truncated payload.</summary>
internal static class ProcessStandardOutput
{
    /// <summary>Reads through EOF or fails immediately upon observing a byte beyond the configured limit.</summary>
    /// <param name="stream">The runner-owned binary stdout read end; this method does not dispose it.</param>
    /// <param name="maximumBytes">The validated inclusive capture limit.</param>
    /// <param name="diagnosticName">The stable operation label used for overflow errors.</param>
    /// <param name="cancellationToken">Cancels before, during and after pipe reads.</param>
    /// <returns>One independently owned exact-length output array.</returns>
    /// <exception cref="InvalidDataException">The output exceeds the limit; no partial success is returned.</exception>
    internal static async Task<byte[]> CaptureAsync(Stream stream, int maximumBytes, string diagnosticName,
        CancellationToken cancellationToken)
    {
        using var output = new MemoryStream();
        var buffer = new byte[Math.Min(64 * 1024, maximumBytes + 1)];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = maximumBytes - checked((int)output.Length);
            var requested = Math.Min(buffer.Length, remaining + 1);
            var read = await stream.ReadAsync(buffer.AsMemory(0, requested), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (read == 0)
            {
                return output.ToArray();
            }

            if (read > remaining)
            {
                throw new InvalidDataException(
                    $"{diagnosticName} process stdout exceeded the configured byte limit ({maximumBytes}).");
            }

            var required = checked((int)output.Length + read);
            if (output.Capacity < required)
            {
                output.Capacity = Math.Min(maximumBytes, Math.Max(required, Math.Max(256, output.Capacity * 2)));
            }

            output.Write(buffer, 0, read);
        }
    }
}
