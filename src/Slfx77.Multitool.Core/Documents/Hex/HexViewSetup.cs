// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>What a host gives the hex view with a new byte source: shown offsets, the first view and its regions.</summary>
/// <remarks>
///     The view checks <see cref="InitialOffset" /> against the source's length and clamps it, and checks that
///     <see cref="OffsetBase" /> plus the length stays within a long.
/// </remarks>
public sealed record HexViewSetup
{
    private readonly int _initialHighlightLength;
    private readonly long _initialOffset;
    private readonly long _offsetBase;

    /// <summary>Byte 0 shown as offset 0, the user's last mode and encoding, the start of the source, no regions.</summary>
    public static HexViewSetup Default { get; } = new();

    /// <summary>The offset shown for byte 0, such as a slice's start in its memory dump; zero by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long OffsetBase
    {
        get => _offsetBase;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _offsetBase = value;
        }
    }

    /// <summary>The mode to open in, or null to keep the user's last choice.</summary>
    public HexViewMode? Mode { get; init; }

    /// <summary>The text encoding for Text mode and text search, or null to keep the user's last choice.</summary>
    public AssetContentEncoding? Encoding { get; init; }

    /// <summary>The source offset (not the shown offset) to show first; zero by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long InitialOffset
    {
        get => _initialOffset;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _initialOffset = value;
        }
    }

    /// <summary>How many bytes from <see cref="InitialOffset" /> to highlight; zero for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int InitialHighlightLength
    {
        get => _initialHighlightLength;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _initialHighlightLength = value;
        }
    }

    /// <summary>
    ///     Builds the source's regions, or null for none. The view runs it on the thread pool when it is first shown;
    ///     a set built for a source the view no longer shows is dropped.
    /// </summary>
    public Func<CancellationToken, ValueTask<HexRegionSet>>? Regions { get; init; }
}
