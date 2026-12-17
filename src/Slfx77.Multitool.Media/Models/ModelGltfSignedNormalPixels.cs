// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Maps decoded signed BC5 data and its declared Z hemisphere to PNG16 samples with measured store error.</summary>
internal static class ModelGltfSignedNormalPixels
{
    /// <summary>Half a UNORM16 step mapped back to the signed domain, with binary64 evaluation allowance.</summary>
    internal const double MaximumComponentError = 1d / ushort.MaxValue + 1e-15;

    /// <summary>Reconstructs Z from signed Float32 R/G without passing through an eight-bit representation.</summary>
    /// <param name="source">Decoded BC5 signed R/G; the format has no stored blue or alpha channel.</param>
    /// <param name="positiveZ">The explicitly selected normal hemisphere.</param>
    /// <param name="token">Cancels before allocation and every 1,024 pixels.</param>
    /// <returns>Owned RGBA16 and measured signed-component errors against decoded R/G and binary64 reconstructed Z.</returns>
    /// <exception cref="InvalidDataException">A decoded signed component is nonfinite or outside its declared domain.</exception>
    internal static (Rgba16Image Image, double MaximumError, double MaximumZError) Prepare(
        LinearRgbaImage source, bool positiveZ, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        token.ThrowIfCancellationRequested();
        var output = new byte[checked(source.Width * source.Height * 8)];
        var input = source.Pixels.Span;
        double maximum = 0, maximumZ = 0;
        for (var offset = 0; offset < output.Length; offset += 8)
        {
            if ((offset & 8191) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var sourceOffset = offset * 2;
            double x = BinaryPrimitives.ReadSingleLittleEndian(input[sourceOffset..]);
            double y = BinaryPrimitives.ReadSingleLittleEndian(input[(sourceOffset + 4)..]);
            if (!double.IsFinite(x) || !double.IsFinite(y) || x is < -1 or > 1 || y is < -1 or > 1)
            {
                throw new InvalidDataException("Signed BC5 normal components must be finite values in [-1, 1].");
            }

            var z = Math.Sqrt(Math.Max(0, 1 - x * x - y * y));
            if (!positiveZ)
            {
                z = -z;
            }

            maximum = Math.Max(maximum, Store(output.AsSpan(offset), x));
            maximum = Math.Max(maximum, Store(output.AsSpan(offset + 2), y));
            var zError = Store(output.AsSpan(offset + 4), z);
            maximum = Math.Max(maximum, zError);
            maximumZ = Math.Max(maximumZ, zError);
            BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(offset + 6), ushort.MaxValue);
        }

        token.ThrowIfCancellationRequested();
        return (new Rgba16Image(source.Width, source.Height, output), maximum, maximumZ);
    }

    /// <summary>Rounds a signed normal component to its nearest unsigned sixteen-bit encoding.</summary>
    /// <param name="destination">The current output word.</param>
    /// <param name="component">A finite signed component in [-1, 1].</param>
    /// <returns>The absolute signed-component error after decoding the actual stored word.</returns>
    private static double Store(Span<byte> destination, double component)
    {
        var value = (ushort)Math.Round((component + 1) * 0.5 * ushort.MaxValue, MidpointRounding.ToEven);
        BinaryPrimitives.WriteUInt16LittleEndian(destination, value);
        return Math.Abs(value / (double)ushort.MaxValue * 2 - 1 - component);
    }
}
