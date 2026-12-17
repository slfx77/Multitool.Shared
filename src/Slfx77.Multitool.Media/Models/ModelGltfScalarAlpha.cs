// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Copies a declared data component into alpha without resizing, changing RGB or narrowing sample precision.</summary>
internal static class ModelGltfScalarAlpha
{
    /// <summary>Prepares independent RGBA8 scalar samples; the caller retains the borrowed input.</summary>
    /// <param name="plan">The exact admitted scalar occurrence.</param>
    /// <param name="source">Stable decoded samples at their original dimensions.</param>
    /// <param name="maximumWorkingBytes">Inclusive borrowed-input plus owned-output byte allowance.</param>
    /// <param name="token">Cancels admission and every 1,024 samples.</param>
    /// <returns>Owned samples whose RGB is unchanged and alpha contains the selected component.</returns>
    internal static DecodedImage Apply(ModelGltfScalarAlphaPlan plan, DecodedImage source,
        long maximumWorkingBytes, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(source);
        Admit(source.Pixels.Length, maximumWorkingBytes, token);
        var output = source.Pixels.ToArray();
        var component = Component(plan.Channel);
        for (var offset = 0; offset < output.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            output[offset + 3] = component >= 0 ? source.Pixels.Span[offset + component]
                : plan.Channel == SceneTextureChannel.One ? byte.MaxValue : (byte)0;
        }

        token.ThrowIfCancellationRequested();
        return new DecodedImage(source.Width, source.Height, output);
    }

    /// <summary>Prepares independent RGBA16 scalar samples without discarding non-byte-aligned low bits.</summary>
    /// <param name="plan">The exact admitted scalar occurrence.</param>
    /// <param name="source">Stable little-endian RGBA16 samples at their original dimensions.</param>
    /// <param name="maximumWorkingBytes">Inclusive borrowed-input plus owned-output byte allowance.</param>
    /// <param name="token">Cancels admission and every 1,024 samples.</param>
    /// <returns>Owned full-width samples with only alpha replaced.</returns>
    internal static Rgba16Image Apply(ModelGltfScalarAlphaPlan plan, Rgba16Image source,
        long maximumWorkingBytes, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(source);
        Admit(source.Pixels.Length, maximumWorkingBytes, token);
        var output = source.Pixels.ToArray();
        var component = Component(plan.Channel);
        for (var offset = 0; offset < output.Length; offset += 8)
        {
            if ((offset & 8191) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var value = component >= 0
                ? BinaryPrimitives.ReadUInt16LittleEndian(source.Pixels.Span[(offset + component * 2)..])
                : plan.Channel == SceneTextureChannel.One
                    ? ushort.MaxValue
                    : (ushort)0;
            BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(offset + 6), value);
        }

        token.ThrowIfCancellationRequested();
        return new Rgba16Image(source.Width, source.Height, output);
    }

    /// <summary>Admits both the retained input and independent output before allocating.</summary>
    /// <param name="bytes">The validated input pixel-buffer length.</param>
    /// <param name="maximumWorkingBytes">The positive inclusive input/output allowance.</param>
    /// <param name="token">Cancels before any allocation.</param>
    private static void Admit(int bytes, long maximumWorkingBytes, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        token.ThrowIfCancellationRequested();
        if (2L * bytes > maximumWorkingBytes)
        {
            throw new InvalidDataException("Scalar alpha preparation exceeds its simultaneous pixel-byte budget.");
        }
    }

    /// <summary>Resolves only explicitly declared components or constants.</summary>
    /// <param name="channel">The declared scalar selector.</param>
    /// <returns>A component ordinal or minus one for an explicit constant.</returns>
    private static int Component(SceneTextureChannel channel)
    {
        return channel switch
        {
            SceneTextureChannel.Red => 0, SceneTextureChannel.Green => 1,
            SceneTextureChannel.Blue => 2, SceneTextureChannel.Alpha => 3,
            SceneTextureChannel.Zero or SceneTextureChannel.One => -1,
            _ => throw new InvalidDataException("The scalar channel is not admitted.")
        };
    }
}
