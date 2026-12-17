using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Builds bounded canonical decoder identity from executable and runtime evidence.</summary>
/// <remarks>
///     Shared separately hashes the primary bytes and selection. No input path, temporary filename or display text
///     enters this identity. Shared-library builds, script wrappers and containers with unresolved external references
///     remain playable but uncached. Executable update detection starts before decoder admission and is rechecked while
///     hashing.
/// </remarks>
internal static class FfmpegAnalysisIdentity
{
    private const long MaximumExecutableBytes = 1024L * 1024 * 1024;
    private const int MaximumVersionBytes = 64 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static readonly MediaProcessOptions VersionOptions =
        new(MaximumVersionBytes, TimeSpan.FromSeconds(2), "FFmpeg analysis identity");

    /// <summary>
    ///     Records an optional executable update stamp before the actual decoder starts, without blocking playback on
    ///     hashing.
    /// </summary>
    /// <param name="path">The configured native executable's absolute path.</param>
    /// <returns>A bounded file's length and write timestamp, or null when the executable is unavailable.</returns>
    internal static (long Length, long WriteTicks)? CaptureExecutableStamp(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path))
            {
                return null;
            }

            var file = new FileInfo(path);
            return file.Exists && file.Length is > 0 and <= MaximumExecutableBytes
                ? (file.Length, file.LastWriteTimeUtc.Ticks)
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    ///     Fingerprints the retained executable and its actual runtime banner through bounded cancellation-aware
    ///     operations.
    /// </summary>
    /// <param name="executable">The explicit binary originally used for decoder admission.</param>
    /// <param name="recipe">The invariant sample-production recipe, independent of media kind and source path.</param>
    /// <param name="requiredLibraries">Runtime libraries whose complete version evidence is required by that recipe.</param>
    /// <param name="admittedStamp">The executable update stamp captured before the decoder started.</param>
    /// <param name="cancellationToken">Cancellation whose original token is preserved after the process drains.</param>
    /// <returns>
    ///     Bounded canonical implementation bytes, or null for incomplete identity, wrappers, updates, deadlines or
    ///     operational failure.
    /// </returns>
    internal static async ValueTask<byte[]?> ReadAsync(string executable, string recipe,
        IReadOnlyList<string> requiredLibraries,
        (long Length, long WriteTicks)? admittedStamp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (admittedStamp is null)
        {
            return null;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            if (CaptureExecutableStamp(executable) != admittedStamp || IsKnownShim(executable))
            {
                return null;
            }

            await using var binary = new FileStream(executable, FileMode.Open, FileAccess.Read, FileShare.Read,
                64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (binary.Length != admittedStamp.Value.Length)
            {
                return null;
            }

            var header = new byte[64];
            var read = await binary.ReadAtLeastAsync(header, header.Length, false, deadline.Token)
                .ConfigureAwait(false);
            if (!IsNativeImage(header.AsSpan(0, read)))
            {
                return null;
            }

            binary.Position = 0;
            var fingerprint = await SHA256.HashDataAsync(binary, deadline.Token).ConfigureAwait(false);
            var result = await MediaProcessRunner.RunAsync(CreateStartInfo(executable), VersionOptions, deadline.Token)
                .ConfigureAwait(false);
            if (result.ExitCode != 0 || !string.IsNullOrWhiteSpace(result.StandardError))
            {
                return null;
            }

            var key = CreateCanonicalBytes(fingerprint, result.StandardOutput.Span,
                RuntimeInformation.ProcessArchitecture.ToString(),
                RuntimeInformation.OSArchitecture.ToString(), RuntimeInformation.OSDescription, recipe,
                requiredLibraries);
            if (key is null || CaptureExecutableStamp(executable) != admittedStamp)
            {
                return null;
            }

            // A second streamed hash also rejects in-place binary changes on systems whose file sharing is advisory.
            binary.Position = 0;
            var verified = await SHA256.HashDataAsync(binary, deadline.Token).ConfigureAwait(false);
            if (!fingerprint.AsSpan().SequenceEqual(verified) ||
                CaptureExecutableStamp(executable) != admittedStamp)
            {
                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return key;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Rejects known script and batch wrappers before launching a supposed executable for identity evidence.</summary>
    /// <param name="header">At most the first 64 bytes of the candidate image.</param>
    /// <returns>Whether a complete fixed native-image header prefix is present for PE, ELF or Mach-O.</returns>
    internal static bool IsNativeImage(ReadOnlySpan<byte> header)
    {
        if (header.Length < 64)
        {
            return false;
        }

        return header[..2].SequenceEqual("MZ"u8) || header[..4].SequenceEqual("\u007fELF"u8)
                                                 || header[..4].SequenceEqual<byte>([0xfe, 0xed, 0xfa, 0xce]) ||
                                                 header[..4].SequenceEqual<byte>([0xce, 0xfa, 0xed, 0xfe])
                                                 || header[..4].SequenceEqual<byte>([0xfe, 0xed, 0xfa, 0xcf]) ||
                                                 header[..4].SequenceEqual<byte>([0xcf, 0xfa, 0xed, 0xfe])
                                                 || header[..4].SequenceEqual<byte>([0xca, 0xfe, 0xba, 0xbe]) ||
                                                 header[..4].SequenceEqual<byte>([0xbe, 0xba, 0xfe, 0xca]);
    }

    /// <summary>Rejects known native launch shims whose bytes do not identify the actual FFmpeg decoder they dispatch.</summary>
    /// <param name="executable">The configured candidate executable.</param>
    /// <returns>Whether an adjacent target descriptor or native shim marker exists.</returns>
    internal static bool IsKnownShim(string executable)
    {
        if (File.Exists(executable + ".shim") || File.Exists(Path.ChangeExtension(executable, ".shim")))
        {
            return true;
        }

        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var version = FileVersionInfo.GetVersionInfo(executable);
        return IsShimMetadata(version.ProductName) || IsShimMetadata(version.FileDescription)
                                                   || IsShimMetadata(version.OriginalFilename) ||
                                                   IsShimMetadata(version.InternalName);
    }

    /// <summary>Recognizes package-manager shim resources without interpreting their embedded target paths.</summary>
    /// <param name="value">One native version-resource value.</param>
    /// <returns>Whether the value declares a known executable shim.</returns>
    internal static bool IsShimMetadata(string? value)
    {
        return value is not null &&
               (value.Contains("shimgen", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("chocolatey shim", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("scoop shim", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Creates unambiguous canonical bytes from a verified static binary and complete bounded runtime output.</summary>
    /// <param name="executableHash">The exact executable SHA-256.</param>
    /// <param name="versionOutput">Actual UTF-8 stdout from -version.</param>
    /// <param name="processArchitecture">The managed process architecture used by sample conversion.</param>
    /// <param name="osArchitecture">The host architecture used to launch the native executable.</param>
    /// <param name="operatingSystem">The host runtime description, including its system-library revision.</param>
    /// <param name="recipe">The stable format-specific sample-production recipe.</param>
    /// <param name="requiredLibraries">Runtime dependency names required by the recipe.</param>
    /// <returns>
    ///     Canonical bytes for the typed cache facade, or null when native runtime/build/dependency evidence is
    ///     incomplete.
    /// </returns>
    internal static byte[]? CreateCanonicalBytes(ReadOnlySpan<byte> executableHash, ReadOnlySpan<byte> versionOutput,
        string processArchitecture, string osArchitecture, string operatingSystem, string recipe,
        IReadOnlyList<string> requiredLibraries)
    {
        if (executableHash.Length != 32 || versionOutput.IsEmpty || versionOutput.Length > MaximumVersionBytes
            || string.IsNullOrWhiteSpace(processArchitecture) || processArchitecture.Length > 32
            || string.IsNullOrWhiteSpace(osArchitecture) || osArchitecture.Length > 32
            || string.IsNullOrWhiteSpace(operatingSystem) || operatingSystem.Length > 1024)
        {
            return null;
        }

        string text;
        try
        {
            text = StrictUtf8.GetString(versionOutput);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0 || !lines[0].StartsWith("ffmpeg version ", StringComparison.Ordinal))
        {
            return null;
        }

        var configurations = lines.Where(line => line.StartsWith("configuration:", StringComparison.Ordinal)).ToArray();
        if (configurations.Length != 1)
        {
            return null;
        }

        var flags = configurations[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!flags.Contains("--enable-static", StringComparer.Ordinal) || flags.Contains("--enable-shared",
                                                                           StringComparer.Ordinal)
                                                                       || flags.Contains("--disable-static",
                                                                           StringComparer.Ordinal))
        {
            return null;
        }

        foreach (var library in requiredLibraries)
        {
            var versions = lines.Where(line => line.StartsWith(library + " ", StringComparison.Ordinal)).ToArray();
            if (versions.Length != 1)
            {
                return null;
            }

            var fields = versions[0][library.Length..].Trim();
            var pair = fields.Split('/');
            if (pair.Length != 2 || !fields.All(value => char.IsAsciiDigit(value) || value is ' ' or '.' or '/')
                                 || !pair.All(value => value.Any(char.IsAsciiDigit)))
            {
                return null;
            }
        }

        using var canonical = new MemoryStream();
        using (var writer = new BinaryWriter(canonical, Encoding.UTF8, true))
        {
            writer.Write(recipe);
            writer.Write(executableHash);
            writer.Write(SHA256.HashData(versionOutput));
            writer.Write(processArchitecture);
            writer.Write(osArchitecture);
            writer.Write(operatingSystem);
        }

        return canonical.ToArray();
    }

    /// <summary>Builds a version-only command without a source path, environment-specific media arguments or shell expansion.</summary>
    /// <param name="executable">The configured absolute native executable.</param>
    /// <returns>A hidden bounded-pipe process configuration.</returns>
    internal static ProcessStartInfo CreateStartInfo(string executable)
    {
        if (!Path.IsPathFullyQualified(executable))
        {
            throw new ArgumentException("FFmpeg identity requires an absolute executable.", nameof(executable));
        }

        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add("-version");
        return start;
    }
}
