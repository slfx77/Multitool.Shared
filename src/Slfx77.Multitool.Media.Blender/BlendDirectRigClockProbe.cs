// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text.Json;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Exhausts a bounded native clock request through the held executable and validates its exact response domain.</summary>
/// <remarks>Missing rows retain the caller's conservative fallback. Process failures, cancellation and malformed
/// receipts never become successful observations. Temporary files remain owned until the bounded process exits.</remarks>
internal static class BlendDirectRigClockProbe
{
    internal const int MaximumClocks = 128;
    internal const int MaximumFrames = 1 << 23;
    private const int MaximumBytes = 128 * 1024;

    /// <summary>Measures at most the admitted finite Float32 bit ranges without saving a scene or keeping a checkpoint.</summary>
    internal static async Task<BlendDirectRigClockReceipt[]> MeasureAsync(IReadOnlyList<BlendDirectRigClockRequest> clocks,
        BlendWriterEnvironment environment, BlendExecutableLease executable, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(executable);
        var requests = ValidateAndCopy(clocks, token);
        if (requests.Length == 0)
        {
            return [];
        }
        RequireExecutable(environment, executable);
        var script = Path.Combine(Path.GetDirectoryName(BlenderRun.ResolveScriptPath())!, "measure_bezier_clocks.py");
        if (!File.Exists(script))
        {
            throw new FileNotFoundException("The native Bezier clock measurement script is missing.", script);
        }
        var directory = Directory.CreateTempSubdirectory("multitool-blender-clocks-").FullName;
        var requestPath = Path.Combine(directory, "request.json");
        var receiptPath = Path.Combine(directory, "receipt.json");
        try
        {
            await WriteRequestAsync(requests, requestPath, token).ConfigureAwait(false);
            RequireExecutable(environment, executable);
            var start = new ProcessStartInfo(environment.ExecutablePath!)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[] { "--background", "--factory-startup", "--python-exit-code", "1",
                         "--python", script, "--", requestPath, receiptPath })
            {
                start.ArgumentList.Add(argument);
            }
            var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender Bezier clock measurement")
            {
                ExecutionLimits = environment.ExecutionLimits
            };
            var result = await MediaProcessRunner.RunAsync(start, limits, token).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new InvalidDataException($"Blender Bezier clock measurement failed: {BlenderRun.Tail(result.StandardError)}");
            }
            RequireExecutable(environment, executable);
            await using var stream = new FileStream(receiptPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length is <= 0 or > MaximumBytes)
            {
                throw new InvalidDataException("The native clock receipt exceeds its byte allowance.");
            }
            var bytes = new byte[checked((int)stream.Length)];
            await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
            var receipts = ReadReceipt(requests, executable.Runtime.BuildHash, bytes, token);
            RequireExecutable(environment, executable);
            token.ThrowIfCancellationRequested();
            return receipts;
        }
        finally
        {
            DeleteOwnedFiles(directory, requestPath, receiptPath);
        }
    }

    /// <summary>Copies bounded controls before request serialization so callers cannot change the response's domain.</summary>
    internal static BlendDirectRigClockRequest[] ValidateAndCopy(IReadOnlyList<BlendDirectRigClockRequest> clocks,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clocks);
        token.ThrowIfCancellationRequested();
        if (clocks.Count > MaximumClocks)
        {
            throw new NotSupportedException("Native clock measurement exceeds its clock allowance.");
        }
        var copy = new BlendDirectRigClockRequest[clocks.Count];
        var identities = new HashSet<int>();
        ulong count = 0;
        for (var index = 0; index < copy.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = clocks[index];
            if (row is null || row.Frames is not { Length: 4 } || !identities.Add(row.Id))
            {
                throw new ArgumentException("Native clocks require four controls and unique identities.", nameof(clocks));
            }
            var frames = (float[])row.Frames.Clone();
            if (!frames.All(float.IsFinite) || !(0 <= frames[0] && frames[0] < frames[1] &&
                frames[1] < frames[2] && frames[2] < frames[3]) || row.FirstBits > row.LastBits ||
                row.LastBits > 0x7f7fffff)
            {
                throw new ArgumentException("Native clock controls and query bits must be finite, nonnegative and ordered.", nameof(clocks));
            }
            var first = BitConverter.UInt32BitsToSingle(row.FirstBits);
            var last = BitConverter.UInt32BitsToSingle(row.LastBits);
            if (!(frames[0] < first && last < frames[3]))
            {
                throw new ArgumentException("Native clock queries must remain strictly inside their original keys.", nameof(clocks));
            }
            count += (ulong)row.LastBits - row.FirstBits + 1;
            if (count > MaximumFrames)
            {
                throw new NotSupportedException("Native clock measurement exceeds its aggregate Float32 frame allowance.");
            }
            copy[index] = new BlendDirectRigClockRequest(row.Id, frames, row.FirstBits, row.LastBits);
        }
        token.ThrowIfCancellationRequested();
        return copy;
    }

    /// <summary>Accepts only a unique subset of exact request domains from the required runtime build.</summary>
    internal static BlendDirectRigClockReceipt[] ReadReceipt(IReadOnlyList<BlendDirectRigClockRequest> clocks,
        string buildHash, ReadOnlyMemory<byte> bytes, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(buildHash);
        var requested = ValidateAndCopy(clocks, token).ToDictionary(static clock => clock.Id);
        if (bytes.Length is <= 0 or > MaximumBytes)
        {
            throw new InvalidDataException("The native clock receipt exceeds its byte allowance.");
        }
        try
        {
            using var document = JsonDocument.Parse(bytes,
                new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
            var root = document.RootElement;
            if (root.GetProperty("version").GetInt32() != 1 ||
                root.GetProperty("buildHash").GetString() != buildHash)
            {
                throw new InvalidDataException("The native clock receipt belongs to a different protocol or runtime build.");
            }
            var rows = root.GetProperty("clocks");
            if (rows.GetArrayLength() > requested.Count)
            {
                throw new InvalidDataException("The native clock receipt exceeds its requested row count.");
            }
            var seen = new HashSet<int>();
            var result = new List<BlendDirectRigClockReceipt>(rows.GetArrayLength());
            foreach (var row in rows.EnumerateArray())
            {
                token.ThrowIfCancellationRequested();
                var id = row.GetProperty("id").GetInt32();
                var first = row.GetProperty("firstBits").GetUInt32();
                var last = row.GetProperty("lastBits").GetUInt32();
                var count = row.GetProperty("count").GetInt32();
                var error = row.GetProperty("maxParameterError").GetDouble();
                if (!seen.Add(id) || !requested.TryGetValue(id, out var request) ||
                    first != request.FirstBits || last != request.LastBits ||
                    count != (long)request.LastBits - request.FirstBits + 1 ||
                    !double.IsFinite(error) || error < 0)
                {
                    throw new InvalidDataException("The native clock receipt changed a query identity, domain, count or finite bound.");
                }
                result.Add(new BlendDirectRigClockReceipt(id, first, last, count, error));
            }
            token.ThrowIfCancellationRequested();
            return result.ToArray();
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            throw new InvalidDataException("The native clock receipt is malformed.", error);
        }
    }

    /// <summary>Requires the launch path, held image and measured runtime entry to describe one executable.</summary>
    private static void RequireExecutable(BlendWriterEnvironment environment, BlendExecutableLease executable)
    {
        if (!executable.Profile.IsQualified || executable.Runtime.Version != BlendRuntimeQualification.MeasuredVersion ||
            executable.Runtime.Sha256 != executable.Profile.ExecutableSha256 ||
            !executable.MatchesExecutablePath(environment.ExecutablePath))
        {
            throw new InvalidOperationException("Native clock measurement requires the live measured Blender executable used by this writer.");
        }
    }

    /// <summary>Writes exact widened Float32 controls, avoiding short decimals that Python would parse as different doubles.</summary>
    private static async Task WriteRequestAsync(IReadOnlyList<BlendDirectRigClockRequest> clocks, string path,
        CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber("version", 1);
        writer.WriteStartArray("clocks");
        foreach (var clock in clocks)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteStartObject();
            writer.WriteNumber("id", clock.Id);
            writer.WriteStartArray("frames");
            foreach (var frame in clock.Frames)
            {
                writer.WriteNumberValue((double)frame);
            }
            writer.WriteEndArray();
            writer.WriteNumber("firstBits", clock.FirstBits);
            writer.WriteNumber("lastBits", clock.LastBits);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        if (writer.BytesCommitted + writer.BytesPending > MaximumBytes)
        {
            throw new NotSupportedException("The native clock request exceeds its byte allowance.");
        }
        await writer.FlushAsync(token).ConfigureAwait(false);
    }

    /// <summary>Retires only the owned request, receipt and empty directory after native shutdown.</summary>
    private static void DeleteOwnedFiles(string directory, string request, string receipt)
    {
        foreach (var path in new[] { request, receipt })
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Cleanup cannot mask caller cancellation or a native process failure.
            }
        }
        try
        {
            Directory.Delete(directory, false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Unexpected files are never recursively removed.
        }
    }
}
