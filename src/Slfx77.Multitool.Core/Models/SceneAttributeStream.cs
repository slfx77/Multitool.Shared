// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns bounded source attribute tuples without converting their values or inferring their semantics.</summary>
/// <remarks>
///     Components are contiguous within each tuple and use little-endian encoding. Readers must convert
///     source byte order before construction, preserving the component bits. Optional trailing tuple padding is
///     retained exactly. Primitive validation separately checks the count against the declared element domain.
/// </remarks>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "A graphics attribute stream is a typed sequence of element tuples, not a System.IO.Stream.")]
public sealed class SceneAttributeStream
{
    /// <summary>The default maximum retained attribute storage, in bytes.</summary>
    public const int DefaultMaximumBytes = 512 * 1024 * 1024;

    /// <summary>The default maximum number of attribute tuples.</summary>
    public const int DefaultMaximumCount = 16 * 1024 * 1024;

    /// <summary>The maximum scalar components in one tuple, sufficient for a four-by-four matrix.</summary>
    public const int MaximumComponents = 16;

    private readonly byte[] _data;

    /// <summary>Validates the declared storage shape and budgets before copying the exact attribute bytes.</summary>
    /// <param name="name">The nonblank source attribute name, preserved without normalization.</param>
    /// <param name="semantic">The nonblank reader-declared semantic; it is not inferred from the name or values.</param>
    /// <param name="domain">The primitive elements addressed by the tuples.</param>
    /// <param name="componentType">The exact little-endian scalar encoding.</param>
    /// <param name="components">The number of contiguous scalar components per tuple, between one and sixteen.</param>
    /// <param name="count">The nonnegative number of tuples, independent of the primitive's domain size.</param>
    /// <param name="data">The exact bytes, including any declared trailing padding in every tuple.</param>
    /// <param name="normalized">Whether integer components have normalized interpretation; no conversion is performed.</param>
    /// <param name="colorSpace">The declared color space, independent of attribute names and component encodings.</param>
    /// <param name="colorSpaceProvenance">The evidence category supporting the color-space interpretation.</param>
    /// <param name="colorSpaceEvidence">Optional exact evidence for the declared color space.</param>
    /// <param name="byteStride">The complete tuple size including padding, or null for tightly packed components.</param>
    /// <param name="maximumBytes">A positive retained-byte budget, checked before copying.</param>
    /// <param name="maximumCount">A positive tuple budget, checked before copying.</param>
    /// <exception cref="ArgumentException">
    ///     An identity is blank, floating-point storage is normalized, or data length
    ///     disagrees with count and stride.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     An enum, component count, tuple count, stride or budget is invalid, or
    ///     storage exceeds its budget.
    /// </exception>
    public SceneAttributeStream(string name, string semantic, SceneAttributeDomain domain,
        SceneAttributeComponentType componentType, int components, int count, ReadOnlySpan<byte> data,
        bool normalized = false, SceneColorSpace colorSpace = SceneColorSpace.Unknown,
        SceneValueProvenance colorSpaceProvenance = SceneValueProvenance.Unknown,
        string? colorSpaceEvidence = null, int? byteStride = null,
        int maximumBytes = DefaultMaximumBytes, int maximumCount = DefaultMaximumCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(semantic);
        if (!Enum.IsDefined(domain))
        {
            throw new ArgumentOutOfRangeException(nameof(domain));
        }

        if (!Enum.IsDefined(componentType))
        {
            throw new ArgumentOutOfRangeException(nameof(componentType));
        }

        if (!Enum.IsDefined(colorSpace))
        {
            throw new ArgumentOutOfRangeException(nameof(colorSpace));
        }

        if (!Enum.IsDefined(colorSpaceProvenance))
        {
            throw new ArgumentOutOfRangeException(nameof(colorSpaceProvenance));
        }

        if (components is < 1 or > MaximumComponents)
        {
            throw new ArgumentOutOfRangeException(nameof(components));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCount);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, maximumCount);
        if (normalized && componentType is SceneAttributeComponentType.Float32 or SceneAttributeComponentType.Float64)
        {
            throw new ArgumentException("Normalized attributes require integer components.", nameof(normalized));
        }

        var componentByteSize = GetComponentByteSize(componentType);
        var packedByteSize = checked(components * componentByteSize);
        var retainedStride = byteStride ?? packedByteSize;
        ArgumentOutOfRangeException.ThrowIfLessThan(retainedStride, packedByteSize, nameof(byteStride));
        var retainedLength = checked((long)count * retainedStride);
        if (retainedLength > maximumBytes || data.Length > maximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "The attribute stream exceeds its byte budget.");
        }

        if (retainedLength != data.Length)
        {
            throw new ArgumentException("Attribute bytes must exactly match the declared count and stride.",
                nameof(data));
        }

        Name = name;
        Semantic = semantic;
        Domain = domain;
        ComponentType = componentType;
        ComponentByteSize = componentByteSize;
        Components = components;
        Count = count;
        ByteStride = retainedStride;
        Normalized = normalized;
        ColorSpace = colorSpace;
        ColorSpaceProvenance = colorSpaceProvenance;
        ColorSpaceEvidence = colorSpaceEvidence;
        _data = data.ToArray();
    }

    /// <summary>The exact source attribute name.</summary>
    public string Name { get; }

    /// <summary>The exact reader-declared semantic, without case folding or name-based inference.</summary>
    public string Semantic { get; }

    /// <summary>The primitive element domain addressed by the tuples.</summary>
    public SceneAttributeDomain Domain { get; }

    /// <summary>The exact scalar encoding of the owned little-endian bytes.</summary>
    public SceneAttributeComponentType ComponentType { get; }

    /// <summary>The number of bytes occupied by one scalar component.</summary>
    public int ComponentByteSize { get; }

    /// <summary>The number of contiguous scalar components in one tuple.</summary>
    public int Components { get; }

    /// <summary>The number of retained tuples, including zero when the source stream is explicitly empty.</summary>
    public int Count { get; }

    /// <summary>The byte distance between tuple starts, including retained trailing padding in the final tuple.</summary>
    public int ByteStride { get; }

    /// <summary>The exact number of retained bytes, equal to count multiplied by stride.</summary>
    public int ByteLength => _data.Length;

    /// <summary>Borrows every retained component and padding byte for bounded shared serialization.</summary>
    internal ReadOnlySpan<byte> Content => _data;

    /// <summary>Whether integer values have normalized interpretation; the original integer bits remain unchanged.</summary>
    public bool Normalized { get; }

    /// <summary>The declared color space; unknown remains unknown even for a color-named attribute.</summary>
    public SceneColorSpace ColorSpace { get; }

    /// <summary>The evidence category supporting the color-space declaration.</summary>
    public SceneValueProvenance ColorSpaceProvenance { get; }

    /// <summary>The exact optional evidence supporting the color-space declaration.</summary>
    public string? ColorSpaceEvidence { get; }

    /// <summary>Returns exact component and padding bytes in independently owned storage.</summary>
    /// <returns>A caller-owned little-endian copy, with no numeric conversions.</returns>
    public byte[] CopyContent()
    {
        return (byte[])_data.Clone();
    }

    /// <summary>Copies one caller-bounded range of exact component and padding bytes without cloning the stream.</summary>
    /// <param name="sourceOffset">Nonnegative byte offset; the final offset is valid for an empty destination.</param>
    /// <param name="destination">Borrowed storage selecting the exact number of bytes to copy.</param>
    /// <exception cref="ArgumentOutOfRangeException">The offset or complete destination range is outside retained storage.</exception>
    /// <remarks>
    ///     No tuple alignment, numeric conversion or color interpretation is imposed. Uploaders can copy
    ///     complete padded strides in bounded chunks, including ranges crossing tuple boundaries. The caller owns the
    ///     destination and any scheduling or cancellation between copies. Invalid ranges leave it untouched.
    /// </remarks>
    public void CopyContentTo(int sourceOffset, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceOffset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sourceOffset, _data.Length);
        if ((long)sourceOffset + destination.Length > _data.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(destination), "The byte range exceeds retained storage.");
        }

        _data.AsSpan(sourceOffset, destination.Length).CopyTo(destination);
    }

    /// <summary>Returns one tuple's exact component bytes without cloning the stream or exposing its trailing padding.</summary>
    /// <param name="tupleIndex">The zero-based tuple ordinal in this stream's declared element domain.</param>
    /// <returns>
    ///     A borrowed read-only view of the contiguous little-endian components, valid while this immutable stream is
    ///     retained.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The tuple index is outside the retained tuple domain.</exception>
    /// <remarks>
    ///     The returned view carries raw storage only; normalized interpretation and color-space conversion remain
    ///     explicit consumers' work.
    /// </remarks>
    public ReadOnlySpan<byte> GetTupleBytes(int tupleIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tupleIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tupleIndex, Count);
        return _data.AsSpan(tupleIndex * ByteStride, Components * ComponentByteSize);
    }

    /// <summary>Writes the owned source bytes without cloning them or releasing the caller's output.</summary>
    /// <param name="destination">The borrowed writable stream.</param>
    /// <param name="cancellationToken">Cancels before or during the asynchronous destination write.</param>
    /// <returns>Completion of the write, preserving destination failures and cancellation.</returns>
    /// <exception cref="ArgumentNullException">The destination is null.</exception>
    /// <exception cref="OperationCanceledException">The supplied token was canceled.</exception>
    /// <remarks>No flush, rewind or disposal is performed. Destination errors propagate unchanged.</remarks>
    public ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        cancellationToken.ThrowIfCancellationRequested();
        return destination.WriteAsync(_data.AsMemory(), cancellationToken);
    }

    /// <summary>Checks that typed floating-point components are finite without copying or changing their stored bits.</summary>
    /// <param name="cancellationToken">Cancels before inspection and at each tuple and component boundary.</param>
    /// <exception cref="InvalidDataException">A declared floating-point component contains NaN or infinity.</exception>
    /// <exception cref="OperationCanceledException">The supplied token was canceled.</exception>
    /// <remarks>
    ///     Integer streams return after the initial cancellation check. Floating-point streams are scanned
    ///     in little-endian order with constant auxiliary storage. Tuple padding is never interpreted as a value.
    /// </remarks>
    public void ValidateFiniteValues(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ComponentType is not (SceneAttributeComponentType.Float32 or SceneAttributeComponentType.Float64))
        {
            return;
        }

        for (var tuple = 0; tuple < Count; tuple++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tupleOffset = tuple * ByteStride;
            for (var component = 0; component < Components; component++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var offset = tupleOffset + component * ComponentByteSize;
                var bytes = _data.AsSpan(offset, ComponentByteSize);
                var finite = ComponentType == SceneAttributeComponentType.Float32
                    ? float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(bytes))
                    : double.IsFinite(BinaryPrimitives.ReadDoubleLittleEndian(bytes));
                if (!finite)
                {
                    throw new InvalidDataException(
                        $"Attribute stream '{Name}' contains a non-finite value at tuple {tuple}, component {component}.");
                }
            }
        }
    }

    /// <summary>Returns the exact scalar byte size without examining or decoding component values.</summary>
    /// <param name="componentType">The declared source scalar encoding.</param>
    /// <returns>One, two, four or eight bytes per component.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The component type is undefined.</exception>
    private static int GetComponentByteSize(SceneAttributeComponentType componentType)
    {
        return componentType switch
        {
            SceneAttributeComponentType.Int8 or SceneAttributeComponentType.UInt8 => 1,
            SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16 => 2,
            SceneAttributeComponentType.Int32 or SceneAttributeComponentType.UInt32
                or SceneAttributeComponentType.Float32 => 4,
            SceneAttributeComponentType.Int64 or SceneAttributeComponentType.UInt64
                or SceneAttributeComponentType.Float64 => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(componentType))
        };
    }
}
