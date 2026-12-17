// SPDX-License-Identifier: 0BSD

using System.Buffers;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Exposes borrowed image metadata independently of pixel access for coverage admission tests.</summary>
internal sealed class MapRasterCoverageTestMemory : MemoryManager<byte>
{
    private readonly Action? _access;
    private readonly int _length;
    private readonly byte[]? _pixels;

    /// <summary>Creates a metadata-only buffer, or a small real buffer with a deterministic access callback.</summary>
    /// <param name="length">The declared memory length without requiring a corresponding allocation.</param>
    /// <param name="pixels">Optional complete storage returned only when pixel access is expected.</param>
    /// <param name="access">Optional action invoked when production code accesses the pixel span.</param>
    internal MapRasterCoverageTestMemory(int length, byte[]? pixels = null, Action? access = null)
    {
        _length = length;
        _pixels = pixels;
        _access = access;
    }

    /// <summary>Provides the declared memory extent without requesting pixel storage.</summary>
    public override Memory<byte> Memory => CreateMemory(_length);

    /// <summary>Records span access and returns real pixels only when that access was admitted by the test.</summary>
    /// <returns>The supplied pixels.</returns>
    /// <exception cref="InvalidOperationException">The test forbids reading any pixels.</exception>
    public override Span<byte> GetSpan()
    {
        _access?.Invoke();
        return _pixels ?? throw new InvalidOperationException("Coverage admission must not access these pixels.");
    }

    /// <summary>Rejects pinning because coverage packing must use the portable borrowed span.</summary>
    /// <param name="elementIndex">Unused pin offset.</param>
    /// <returns>No handle is returned.</returns>
    /// <exception cref="NotSupportedException">Pinning is not part of this test input.</exception>
    public override MemoryHandle Pin(int elementIndex = 0)
    {
        throw new NotSupportedException();
    }

    /// <summary>Requires no cleanup because this fixture never provides a pinned handle.</summary>
    public override void Unpin()
    {
    }

    /// <summary>Retains no unmanaged resources or transferred source ownership.</summary>
    /// <param name="disposing">Whether deterministic disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
    }
}
