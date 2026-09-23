using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Fingerprints a bounded, directly identified Windows audio decoding chain before it processes samples.</summary>
/// <remarks>Reader enumeration follows IMFSourceReaderEx.GetTransformForStream. Decoder admission follows the
/// Microsoft AAC Decoder, Windows Media MP3 Decoder and Audio Resampler DSP documentation. Their active
/// ProcessInput/ProcessOutput addresses must belong to recognized system modules; proxy and hardware paths
/// are not admitted. Windows source module splits are admitted explicitly, never by extension or registration.
/// Loaded PE headers must match the hashed file; changed headers disable caching. Only self-contained WAVE,
/// MP3 and ADTS inputs are admitted. MOV/MP4 data references require separate validation before cache admission.
/// Unrecognized layouts, components and inaccessible binaries leave playback and analysis available.</remarks>
internal static class MfPcmAnalysisIdentity
{
    private const int MaximumTransforms = 4;
    private const long MaximumModuleBytes = 16 * 1024 * 1024;
    private const long MaximumTotalBytes = 128 * 1024 * 1024;
    private static readonly Guid Pcm = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid Aac = new("00001610-0000-0010-8000-00aa00389b71");
    private static readonly Guid Mp3 = new("00000055-0000-0010-8000-00aa00389b71");
    private static readonly Guid AudioDecoder = new("9ea73fb4-ef7a-4559-8d5d-719d8f0426c7");
    private static readonly Guid AudioEffect = new("11064c48-3648-4ed0-932e-05ce8ac811b7");

    /// <summary>Inspects the existing retained reader synchronously, then stream-hashes only admitted module files.</summary>
    /// <param name="source">The retained direct IMFMediaSource.</param>
    /// <param name="reader">The negotiated reader before its first sample request.</param>
    /// <param name="input">The retained immutable primary file, borrowed without changing its position.</param>
    /// <param name="track">The actual source descriptor, including its source-wide index.</param>
    /// <param name="cancellationToken">Cancels bounded file hashing without retiring the caller's reader.</param>
    /// <returns>A decoder and dependency identity, or null when complete evidence is unavailable.</returns>
    internal static async ValueTask<AudioWaveformCacheKey?> ReadAsync(
        nint source, nint reader, FileStream input, NativeFilePcmTrack track, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (!IsSelfContained(input, track.CodecSubtype)) return null;
            var modules = new List<(string Role, string Path, byte[] Headers, uint MethodOffset)>();
            using (new MfComApartment())
                if (!Capture(source, reader, track, modules)) return null;

            // All transient native references have retired before asynchronous I/O. The caller retains its reader.
            var hashes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var module in modules)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (hashes.ContainsKey(module.Path)) continue;
                await using var file = new FileStream(module.Path, FileMode.Open, FileAccess.Read, FileShare.Read,
                    64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                var length = file.Length;
                total = checked(total + length);
                if (length < module.Headers.Length || length > MaximumModuleBytes || total > MaximumTotalBytes) return null;
                var headers = new byte[module.Headers.Length];
                await file.ReadExactlyAsync(headers, cancellationToken).ConfigureAwait(false);
                if (!headers.AsSpan().SequenceEqual(module.Headers)) return null;
                file.Position = 0;
                hashes.Add(module.Path, await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false));
            }

            using var identity = new MemoryStream();
            using var writer = new BinaryWriter(identity, Encoding.UTF8, leaveOpen: true);
            writer.Write("mf-pcm-analysis-v1;float32;original-rate-and-channels;native-100ns-pts;packet-offset-floor-v1");
            writer.Write(Environment.OSVersion.Version.ToString());
            writer.Write(RuntimeInformation.OSArchitecture.ToString());
            writer.Write(RuntimeInformation.ProcessArchitecture.ToString());
            writer.Write(track.CodecSubtype.ToByteArray());
            writer.Write(track.SampleRate ?? 0);
            writer.Write(track.Channels ?? 0);
            writer.Write(modules.Count);
            foreach (var module in modules)
            {
                writer.Write(module.Role);
                writer.Write(Path.GetFileName(module.Path).ToLowerInvariant());
                writer.Write(module.MethodOffset);
                writer.Write(hashes[module.Path]);
            }
            writer.Flush();
            cancellationToken.ThrowIfCancellationRequested();
            return new AudioWaveformCacheKey(identity.GetBuffer().AsSpan(0, checked((int)identity.Length)));
        }
        catch (Exception error) when (error is COMException or IOException or UnauthorizedAccessException or
            NotSupportedException or NotImplementedException or InvalidCastException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Admits self-contained audio containers with a bounded signature read and optional ID3 skip.</summary>
    /// <remarks>This is only a cache admission check; Media Foundation remains responsible for parsing and decoding.
    /// MOV/MP4, playlists and other containers remain uncached even when their codecs are otherwise recognized.</remarks>
    private static bool IsSelfContained(FileStream input, Guid subtype)
    {
        Span<byte> header = stackalloc byte[12];
        if (RandomAccess.Read(input.SafeFileHandle, header, 0) != header.Length) return false;
        if (subtype == Pcm || subtype == MfNative.FloatSubtype)
            return header[..4].SequenceEqual("RIFF"u8) && header[8..].SequenceEqual("WAVE"u8);
        if (header[..3].SequenceEqual("ID3"u8))
        {
            if (header[3] is < 2 or > 4 || ((header[6] | header[7] | header[8] | header[9]) & 0x80) != 0) return false;
            var length = (header[6] << 21) | (header[7] << 14) | (header[8] << 7) | header[9];
            if (length > MaximumModuleBytes) return false;
            var offset = 10L + length + (header[3] == 4 && (header[5] & 0x10) != 0 ? 10 : 0);
            if (offset > input.Length - header.Length || RandomAccess.Read(input.SafeFileHandle, header, offset) != header.Length) return false;
        }
        if (header[0] != 0xff) return false;
        if (subtype == Aac) return (header[1] & 0xf6) == 0xf0 && ((header[2] >> 2) & 15) < 13;
        return subtype == Mp3 && (header[1] & 0xe0) == 0xe0 && (header[1] & 0x18) != 0x08 &&
            (header[1] & 6) == 2 && (header[2] >> 4) is > 0 and < 15 && (header[2] & 12) != 12;
    }

    /// <summary>Retains the ordered source/reader/transform implementation evidence without processing any samples.</summary>
    private static bool Capture(nint source, nint reader, NativeFilePcmTrack track,
        List<(string Role, string Path, byte[] Headers, uint MethodOffset)> modules)
    {
        if (track.CodecSubtype != Pcm && track.CodecSubtype != MfNative.FloatSubtype &&
            track.CodecSubtype != Aac && track.CodecSubtype != Mp3) return false;
        if (!AddPair(source, 9, 10, "source-start-stop", modules, out var sourceName) ||
            sourceName is not ("mf.dll" or "mfsrcsnk.dll" or "mfmp4srcsnk.dll" or "mfmpeg2srcsnk.dll")) return false;
        if (!AddPair(reader, 9, 10, "reader-read-flush", modules, out var readerName) || readerName != "mfreadwrite.dll") return false;

        var extended = MfNative.ExtendedSourceReader(reader);
        try
        {
            for (uint index = 0; index <= MaximumTransforms; index++)
            {
                var transform = MfNative.ReaderTransform(extended, (uint)track.SourceStreamIndex, index, out var category);
                if (transform == 0)
                {
                    if (index == 0 && (track.CodecSubtype == Aac || track.CodecSubtype == Mp3)) return false;
                    return AddPipelineModules(modules);
                }
                try
                {
                    if (index == MaximumTransforms || !AddPair(transform, 24, 25,
                        FormattableString.Invariant($"transform:{index}:{category:D}"), modules, out var name)) return false;
                    if (index == 0 && track.CodecSubtype == Aac)
                    {
                        if (category != AudioDecoder || name != "msauddecmft.dll") return false;
                    }
                    else if (index == 0 && track.CodecSubtype == Mp3)
                    {
                        if (category != AudioDecoder || name != "mp3dmod.dll") return false;
                    }
                    else if ((category != AudioEffect && category != AudioDecoder) ||
                        name is not ("resampledmo.dll" or "mfaudiocnv.dll")) return false;
                }
                finally { MfNative.Release(transform); }
            }
            return false;
        }
        finally { MfNative.Release(extended); }
    }

    /// <summary>Requires two processing entry points to resolve directly to the same recognized system image.</summary>
    private static bool AddPair(nint instance, int firstSlot, int secondSlot, string role,
        List<(string Role, string Path, byte[] Headers, uint MethodOffset)> modules, out string name)
    {
        name = string.Empty;
        var first = MfNative.MethodModule(instance, firstSlot);
        var second = MfNative.MethodModule(instance, secondSlot);
        if (first is not { } a || second is not { } b || !IsSystemPath(a.Path) ||
            !StringComparer.OrdinalIgnoreCase.Equals(a.Path, b.Path) || !a.Headers.AsSpan().SequenceEqual(b.Headers)) return false;
        modules.Add((role + ":0", a.Path, a.Headers, a.MethodOffset));
        modules.Add((role + ":1", b.Path, b.Headers, b.MethodOffset));
        name = Path.GetFileName(a.Path).ToLowerInvariant();
        return true;
    }

    /// <summary>Includes already-loaded framework and built-in audio support modules without activating another codec.</summary>
    private static bool AddPipelineModules(List<(string Role, string Path, byte[] Headers, uint MethodOffset)> modules)
    {
        foreach (var name in new[] { "mfplat.dll", "mfreadwrite.dll", "mf.dll", "mfcore.dll", "mfaudiocnv.dll", "resampledmo.dll" })
        {
            var loaded = MfNative.LoadedModule(name);
            if (loaded is not { } module)
            {
                if (name is "mfplat.dll" or "mfreadwrite.dll") return false;
                continue;
            }
            if (!IsSystemPath(module.Path)) return false;
            modules.Add(("pipeline:" + name, module.Path, module.Headers, 0));
        }
        return true;
    }

    /// <summary>Admits only the process's Windows system directory, rejecting codec packages and local DLL shadows.</summary>
    private static bool IsSystemPath(string path) =>
        StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Environment.SystemDirectory);
}
