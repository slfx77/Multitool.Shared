// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Small independently authored byte carriers; no game audio or external decoder is required.</summary>
internal static class XboxImaAdpcmFixtures
{
    /// <summary>Authors both headers before eight four-byte word groups, with distinguishable channel ramps.</summary>
    internal static byte[] Block(int channels = 2)
    {
        var bytes = new byte[36 * channels];
        BinaryPrimitives.WriteInt16LittleEndian(bytes, 1000);
        if (channels == 2) BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(4), -1000);
        for (var word = 0; word < 8; word++)
        {
            bytes.AsSpan(4 * channels + word * 4 * channels, 4).Fill(0x11);
            if (channels == 2) bytes.AsSpan(12 + word * 8, 4).Fill(0x99);
        }
        return bytes;
    }

    /// <summary>Writes literal Xbox WAVE fields with independently selectable actual and declared data sizes.</summary>
    internal static byte[] Wave(byte[] payload, int channels = 2, int? declaredData = null, int? declaredRiffEnd = null)
    {
        var bytes = new byte[48 + payload.Length];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), checked((uint)((declaredRiffEnd ?? bytes.Length) - 8)));
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 20);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(20), 0x69);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(22), (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), 22050);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), 22050 * 36 * channels / 64);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(32), (ushort)(36 * channels));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(34), 4);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(36), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(38), 64);
        "data"u8.CopyTo(bytes.AsSpan(40));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(44), checked((uint)(declaredData ?? payload.Length)));
        payload.CopyTo(bytes, 48);
        return bytes;
    }
}

/// <summary>Forces forward inspection through short reads and rejects accidental geometry queries.</summary>
internal sealed class XboxImaAdpcmForwardStream(byte[] bytes, Action? afterRead = null) : MemoryStream(bytes, false)
{
    internal int MaximumRequest { get; private set; }
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MaximumRequest = Math.Max(MaximumRequest, buffer.Length);
        var count = base.Read(buffer.Span[..Math.Min(3, buffer.Length)]);
        afterRead?.Invoke();
        return ValueTask.FromResult(count);
    }
}

/// <summary>Lets ownership tests observe a retained close prerequisite and its explicit retry.</summary>
internal sealed class XboxImaAdpcmCloseRetryStream(byte[] bytes) : MemoryStream(bytes, false)
{
    internal int CloseAttempts { get; private set; }
    public override ValueTask DisposeAsync()
    {
        CloseAttempts++;
        if (CloseAttempts == 1) return ValueTask.FromException(new IOException("synthetic close failure"));
        return base.DisposeAsync();
    }
}

/// <summary>Injects cancellation after encoded bytes were consumed, without interrupting a native operation.</summary>
internal sealed class XboxImaAdpcmObservedStream(byte[] bytes) : MemoryStream(bytes, false)
{
    internal Action? AfterRead { get; set; }
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var count = base.Read(buffer.Span);
        AfterRead?.Invoke();
        return ValueTask.FromResult(count);
    }
}
