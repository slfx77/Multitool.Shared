using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Serializes final waveform envelopes with explicit metadata, bounded allocation and full-entry integrity.</summary>
internal sealed class AudioWaveformDiskCacheCodec : IDiskCacheCodec<AudioWaveformEnvelope>
{
    private const int HeaderLength = 144;
    private const int ChecksumOffset = 112;
    private const int PeakBytes = 8;
    private const int BlockBytes = 65536;

    private const int MaximumPeakBytes =
        AudioWaveformEnvelope.MaximumBins * AudioWaveformEnvelope.MaximumChannels * PeakBytes;

    /// <summary>The waveform-only entry suffix.</summary>
    public string Extension => ".wave";

    /// <summary>Prevents accidental use of another cache format's directory.</summary>
    public ReadOnlySpan<byte> ConfigurationMagic => "MWCFG001"u8;

    /// <summary>The largest peak-array byte representation accepted from disk.</summary>
    public int ConfigurationPayloadLimit => MaximumPeakBytes;

    /// <summary>An empty successful envelope contains only its header.</summary>
    public int MinimumLength => HeaderLength;

    /// <summary>The header and maximum bounded peak representation.</summary>
    public int MaximumLength => HeaderLength + MaximumPeakBytes;

    /// <summary>Rejects incomplete snapshots and computes the exact final entry size.</summary>
    public long GetLength(AudioWaveformEnvelope value)
    {
        return value.IsFinal
            ? HeaderLength + (long)value.BinCount * value.Channels * PeakBytes
            : 0;
    }

    /// <summary>Retains an immutable envelope whose constructor already copied all peak data.</summary>
    public AudioWaveformEnvelope Snapshot(AudioWaveformEnvelope value)
    {
        return value;
    }

    /// <summary>Verifies lengths and metadata before allocating peaks, then validates the complete checksum.</summary>
    /// <exception cref="InvalidDataException">Entry identity, metadata, amplitudes or integrity are invalid.</exception>
    public AudioWaveformEnvelope Read(string path, DiskCacheKey key, long maximumLength,
        CancellationToken cancellationToken)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            BlockBytes, FileOptions.SequentialScan);
        cancellationToken.ThrowIfCancellationRequested();
        if (stream.Length < HeaderLength || stream.Length > maximumLength || stream.Length > MaximumLength)
        {
            throw new InvalidDataException("Waveform entry length exceeds its bounds.");
        }

        Span<byte> header = stackalloc byte[HeaderLength];
        stream.ReadExactly(header);
        if (!header[..8].SequenceEqual("MTWAVE01"u8) || !header.Slice(8, 32).SequenceEqual(key.DigestBytes) ||
            header.Slice(96, 16).IndexOfAnyExcept((byte)0) >= 0)
        {
            throw new InvalidDataException("Waveform identity, revision or reserved metadata is invalid.");
        }

        var sampleRate = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(40, 4));
        var channels = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(44, 4));
        var declared = BinaryPrimitives.ReadInt64LittleEndian(header.Slice(48, 8));
        var processed = BinaryPrimitives.ReadInt64LittleEndian(header.Slice(56, 8));
        var framesPerBin = BinaryPrimitives.ReadInt64LittleEndian(header.Slice(64, 8));
        var nonFinite = BinaryPrimitives.ReadInt64LittleEndian(header.Slice(72, 8));
        var clipped = BinaryPrimitives.ReadInt64LittleEndian(header.Slice(80, 8));
        var bins = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(88, 4));
        if (sampleRate <= 0 || channels is < 1 or > AudioWaveformEnvelope.MaximumChannels ||
            declared < -1 || processed < 0 || framesPerBin <= 0 || nonFinite < 0 || clipped < 0 ||
            bins is < 0 or > AudioWaveformEnvelope.MaximumBins ||
            BinaryPrimitives.ReadInt32LittleEndian(header.Slice(92, 4)) != 1)
        {
            throw new InvalidDataException("Waveform dimensions or completion metadata are invalid.");
        }

        var actualBins = processed / framesPerBin + (processed % framesPerBin == 0 ? 0 : 1);
        var maximumSamples = processed > long.MaxValue / channels ? long.MaxValue : processed * channels;
        if (actualBins != bins || HeaderLength + (long)bins * channels * PeakBytes != stream.Length ||
            nonFinite > maximumSamples || clipped > maximumSamples - nonFinite)
        {
            throw new InvalidDataException("Waveform frame coverage or sanitation counts are invalid.");
        }

        var peaks = new AudioWaveformPeak[bins * channels];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(header[..ChecksumOffset]);
        ReadPeaks(stream, peaks, hash, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!hash.GetHashAndReset().AsSpan().SequenceEqual(header[ChecksumOffset..]))
        {
            throw new InvalidDataException("Waveform entry failed its checksum.");
        }

        try
        {
            return new AudioWaveformEnvelope(sampleRate, channels, declared == -1 ? null : declared,
                processed, framesPerBin, true, nonFinite, clipped, peaks);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("Waveform peaks or metadata are invalid.", error);
        }
    }

    /// <summary>Writes a complete final envelope to a new temporary file and flushes its checksum before publication.</summary>
    public void Write(string path, DiskCacheKey key, AudioWaveformEnvelope snapshot,
        CancellationToken cancellationToken)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        header.Clear();
        "MTWAVE01"u8.CopyTo(header);
        key.DigestBytes.CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(40, 4), snapshot.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(44, 4), snapshot.Channels);
        BinaryPrimitives.WriteInt64LittleEndian(header.Slice(48, 8), snapshot.DeclaredFrameCount ?? -1);
        BinaryPrimitives.WriteInt64LittleEndian(header.Slice(56, 8), snapshot.ProcessedFrames);
        BinaryPrimitives.WriteInt64LittleEndian(header.Slice(64, 8), snapshot.FramesPerBin);
        BinaryPrimitives.WriteInt64LittleEndian(header.Slice(72, 8), snapshot.NonFiniteSamples);
        BinaryPrimitives.WriteInt64LittleEndian(header.Slice(80, 8), snapshot.ClippedSamples);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(88, 4), snapshot.BinCount);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(92, 4), 1);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(header[..ChecksumOffset]);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            BlockBytes, FileOptions.SequentialScan);
        stream.Write(header);
        WritePeaks(stream, snapshot, hash, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        stream.Position = ChecksumOffset;
        stream.Write(hash.GetHashAndReset());
        stream.Flush(true);
    }

    /// <summary>Reads fixed-size blocks into a prevalidated peak allocation while extending the integrity hash.</summary>
    private static void ReadPeaks(Stream stream, AudioWaveformPeak[] peaks, IncrementalHash hash,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[BlockBytes];
        for (var offset = 0; offset < peaks.Length; offset += BlockBytes / PeakBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(BlockBytes / PeakBytes, peaks.Length - offset);
            var bytes = buffer.AsSpan(0, count * PeakBytes);
            stream.ReadExactly(bytes);
            hash.AppendData(bytes);
            for (var index = 0; index < count; index++)
            {
                peaks[offset + index] = new AudioWaveformPeak(
                    BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(index * PeakBytes, 4)),
                    BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(index * PeakBytes + 4, 4)));
            }
        }
    }

    /// <summary>Serializes peaks in fixed-size blocks without retaining a second envelope-sized payload.</summary>
    private static void WritePeaks(Stream stream, AudioWaveformEnvelope envelope, IncrementalHash hash,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[BlockBytes];
        var peakCount = envelope.BinCount * envelope.Channels;
        for (var offset = 0; offset < peakCount; offset += BlockBytes / PeakBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(BlockBytes / PeakBytes, peakCount - offset);
            var bytes = buffer.AsSpan(0, count * PeakBytes);
            for (var index = 0; index < count; index++)
            {
                var absolute = offset + index;
                var peak = envelope.GetPeak(absolute / envelope.Channels, absolute % envelope.Channels);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(index * PeakBytes, 4), peak.Minimum);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(index * PeakBytes + 4, 4), peak.Maximum);
            }

            hash.AppendData(bytes);
            stream.Write(bytes);
        }
    }
}
