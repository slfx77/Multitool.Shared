using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>Identifies validator candidates by their --version banner and SHA-256, caching both per process.</summary>
/// <remarks>
///     The validator prints its banner and usage to stderr and exits 1 for --version, so the exit code is ignored and the
///     banner is read from stderr first, then stdout. Results are cached for the life of the process, keyed by full path,
///     length and last-write time, so a replaced or touched executable is probed again. Failed probes are not cached.
/// </remarks>
internal static class GltfValidatorVersionProbe
{
    /// <summary>The banner text that precedes the version.</summary>
    internal const string BannerPrefix = "glTF 2.0 Validator, version ";

    /// <summary>The largest stdout a version probe may print before it is treated as a failure.</summary>
    internal const int MaximumOutputBytes = 64 * 1024;

    private static readonly MediaProcessOptions ProbeOptions =
        new(MaximumOutputBytes, diagnosticName: "glTF Validator version probe");

    private static readonly ConcurrentDictionary<(string Path, long Length, long LastWriteTicks), string?> Versions =
        new();

    private static readonly ConcurrentDictionary<(string Path, long Length, long LastWriteTicks), string>
        Hashes = new();

    /// <summary>Runs <c>&lt;path&gt; --version</c> under a cancellation deadline, or returns the cached result.</summary>
    /// <param name="path">A fully qualified existing candidate executable.</param>
    /// <param name="timeout">The deadline, enforced by cancellation rather than by completion grace.</param>
    /// <param name="cancellationToken">The caller's cancellation, whose identity is preserved.</param>
    /// <returns>The parsed version, or a failure phrased to follow the path.</returns>
    /// <exception cref="OperationCanceledException">The caller cancels.</exception>
    internal static async Task<GltfValidatorProbeResult> RunAsync(string path, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (string Path, long Length, long LastWriteTicks) key;
        try
        {
            key = GetFileKey(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new GltfValidatorProbeResult("could not be read: " + error.Message, null);
        }

        if (Versions.TryGetValue(key, out var cached))
        {
            return new GltfValidatorProbeResult(null, cached);
        }

        var start = new ProcessStartInfo(path)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        start.ArgumentList.Add("--version");
        MediaProcessResult result;
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            deadline.CancelAfter(timeout);
            try
            {
                result = await MediaProcessRunner.RunAsync(start, ProbeOptions, deadline.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new GltfValidatorProbeResult("did not exit within " +
                                                    timeout.TotalSeconds.ToString("0.###",
                                                        CultureInfo.InvariantCulture) + " s", null);
            }
            catch (OperationCanceledException)
            {
                // Rethrow with the caller's token rather than the linked deadline token.
                cancellationToken.ThrowIfCancellationRequested();
                throw;
            }
            catch (InvalidDataException)
            {
                return new GltfValidatorProbeResult(
                    $"printed more than {MaximumOutputBytes} bytes to stdout", null);
            }
            catch (TimeoutException)
            {
                return new GltfValidatorProbeResult("did not release its output pipes after exiting", null);
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException or
                                              UnauthorizedAccessException or NotSupportedException)
            {
                return new GltfValidatorProbeResult("could not start: " + error.Message, null);
            }
        }

        var version = ParseBanner(result.StandardError, Encoding.UTF8.GetString(result.StandardOutput.Span));
        if (IsUnchanged(path, key))
        {
            Versions[key] = version;
        }

        return new GltfValidatorProbeResult(null, version);
    }

    /// <summary>Returns a candidate's SHA-256, cached by full path, length and last-write time.</summary>
    /// <param name="path">A fully qualified existing file.</param>
    /// <param name="cancellationToken">Cancels hashing.</param>
    /// <returns>The lowercase hexadecimal SHA-256.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    internal static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        var key = GetFileKey(path);
        if (Hashes.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var digest = await ComputeSha256Async(path, cancellationToken).ConfigureAwait(false);
        if (IsUnchanged(path, key))
        {
            Hashes[key] = digest;
        }

        return digest;
    }

    /// <summary>Hashes a file by streaming it, without caching.</summary>
    /// <param name="path">A fully qualified existing file.</param>
    /// <param name="cancellationToken">Cancels hashing.</param>
    /// <returns>The lowercase hexadecimal SHA-256.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    internal static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using (stream.ConfigureAwait(false))
        {
            var digest = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
            return Convert.ToHexStringLower(digest);
        }
    }

    /// <summary>Finds the version in a --version banner, searching stderr first and then stdout.</summary>
    /// <param name="standardError">The probe's diagnostic text.</param>
    /// <param name="standardOutput">The probe's decoded stdout.</param>
    /// <returns>The first nonempty run of non-whitespace characters after the banner prefix, or null.</returns>
    internal static string? ParseBanner(string standardError, string standardOutput)
    {
        return FindVersion(standardError) ?? FindVersion(standardOutput);
    }

    /// <summary>Scans one text for the banner prefix followed by at least one non-whitespace character.</summary>
    /// <param name="text">The text to scan.</param>
    /// <returns>The version, or null when no occurrence carries one.</returns>
    private static string? FindVersion(string text)
    {
        for (var index = text.IndexOf(BannerPrefix, StringComparison.Ordinal);
             index >= 0;
             index = text.IndexOf(BannerPrefix, index + 1, StringComparison.Ordinal))
        {
            var begin = index + BannerPrefix.Length;
            var end = begin;
            while (end < text.Length && !char.IsWhiteSpace(text[end]))
            {
                end++;
            }

            if (end > begin)
            {
                return text[begin..end];
            }
        }

        return null;
    }

    /// <summary>Keys a cache entry by full path, length and last-write time.</summary>
    /// <param name="path">The candidate file.</param>
    /// <returns>The identity of the file's current contents as far as metadata can tell.</returns>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    private static (string Path, long Length, long LastWriteTicks) GetFileKey(string path)
    {
        var information = new FileInfo(path);
        if (!information.Exists)
        {
            throw new FileNotFoundException("The validator candidate does not exist.", path);
        }

        return (information.FullName, information.Length, information.LastWriteTimeUtc.Ticks);
    }

    /// <summary>Confirms a file was not replaced while it was probed or hashed, so the result may be cached.</summary>
    /// <param name="path">The candidate file.</param>
    /// <param name="key">The key captured before the operation.</param>
    /// <returns>Whether the file still has the captured key.</returns>
    private static bool IsUnchanged(string path, (string Path, long Length, long LastWriteTicks) key)
    {
        try
        {
            return GetFileKey(path) == key;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
