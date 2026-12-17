using System.Numerics;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Resizes straight RGBA8 samples with a separable, alpha-weighted cubic filter.</summary>
/// <remarks>
///     Uses the radius-two Catmull–Rom kernel (B = 0, C = 0.5), destination pixel centers,
///     widened support when shrinking, and normalized support clipped to the image edges.
///     Samples are filtered without a color transfer function. This implementation is independently
///     authored from that mathematical definition; compatibility with a particular encoder or
///     application's historical filter requires its own pixel comparisons.
/// </remarks>
public static class Rgba8Resizer
{
    /// <summary>Creates an independently owned image at the requested dimensions.</summary>
    /// <param name="source">Borrowed straight RGBA8 pixels, never modified.</param>
    /// <param name="width">Positive output width.</param>
    /// <param name="height">Positive output height.</param>
    /// <param name="cancellationToken">Checked before allocation and at bounded intervals while filtering.</param>
    /// <returns>A complete image with separately owned storage; no partial image is returned.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An output dimension is not positive.</exception>
    /// <exception cref="OverflowException">The output or filter storage cannot fit in a managed array.</exception>
    /// <exception cref="OperationCanceledException">Resizing was canceled.</exception>
    /// <remarks>
    ///     Filtering premultiplies RGB by alpha, performs horizontal then vertical accumulation,
    ///     and converts back to straight alpha before rounding to bytes. Same-size images are
    ///     copied exactly, including RGB beneath zero alpha. Scratch consists of two output-width
    ///     float rows plus one-dimensional filter weights; no width-by-source-height float image
    ///     is allocated. Source rows can be recalculated when adjacent output rows share support.
    /// </remarks>
    public static DecodedImage ResizeBicubic(DecodedImage source, int width, int height,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var byteCount = checked(width * height * 4);
        if (byteCount > Array.MaxLength)
        {
            throw new OverflowException("The resized RGBA buffer exceeds the maximum array length.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var output = new byte[byteCount];
        if (source.Width == width && source.Height == height)
        {
            const int copyBlock = 65536;
            for (var offset = 0; offset < byteCount; offset += Math.Min(copyBlock, byteCount - offset))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var length = Math.Min(copyBlock, byteCount - offset);
                source.Pixels.Span.Slice(offset, length).CopyTo(output.AsSpan(offset, length));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new DecodedImage(width, height, output);
        }

        var horizontal = BuildWeights(source.Width, width, cancellationToken);
        var vertical = BuildWeights(source.Height, height, cancellationToken);
        var row = new Vector4[width];
        var accumulated = new Vector4[width];
        var input = source.Pixels.Span;
        var work = 0;
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            accumulated.AsSpan().Clear();
            var kernelY = vertical[y];
            for (var ky = 0; ky < kernelY.Weights.Length; ky++)
            {
                var sourceRow = (kernelY.Start + ky) * source.Width * 4;
                for (var x = 0; x < width; x++)
                {
                    var kernelX = horizontal[x];
                    var value = Vector4.Zero;
                    for (var kx = 0; kx < kernelX.Weights.Length; kx++)
                    {
                        CheckCancellation(ref work, cancellationToken);
                        var offset = sourceRow + (kernelX.Start + kx) * 4;
                        const float normalize = 1f / 255f;
                        var sample =
                            new Vector4(input[offset], input[offset + 1], input[offset + 2], input[offset + 3]) *
                            normalize;
                        sample *= new Vector4(sample.W, sample.W, sample.W, 1f);
                        value += sample * kernelX.Weights[kx];
                    }

                    row[x] = value;
                }

                var weight = kernelY.Weights[ky];
                for (var x = 0; x < width; x++)
                {
                    CheckCancellation(ref work, cancellationToken);
                    accumulated[x] += row[x] * weight;
                }
            }

            for (var x = 0; x < width; x++)
            {
                CheckCancellation(ref work, cancellationToken);
                var value = accumulated[x];
                if (value.W != 0f)
                {
                    var reciprocal = 1f / value.W;
                    value *= new Vector4(reciprocal, reciprocal, reciprocal, 1f);
                }

                var offset = (y * width + x) * 4;
                output[offset] = Pack(value.X);
                output[offset + 1] = Pack(value.Y);
                output[offset + 2] = Pack(value.Z);
                output[offset + 3] = Pack(value.W);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, output);
    }

    /// <summary>Builds clipped, normalized cubic support for each destination coordinate on one axis.</summary>
    /// <param name="sourceLength">Positive number of source coordinates on the axis.</param>
    /// <param name="targetLength">Positive number of destination coordinates on the axis.</param>
    /// <param name="token">Cancellation checked while constructing and normalizing the coefficients.</param>
    /// <returns>One independently allocated coefficient array and source start coordinate per destination coordinate.</returns>
    /// <exception cref="OperationCanceledException">Coefficient construction was canceled.</exception>
    private static Kernel[] BuildWeights(int sourceLength, int targetLength, CancellationToken token)
    {
        var ratio = (double)sourceLength / targetLength;
        var scale = Math.Max(1d, ratio);
        var radius = Math.Ceiling(2d * scale);
        var kernels = new Kernel[targetLength];
        for (var target = 0; target < targetLength; target++)
        {
            if ((target & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var center = (target + 0.5d) * ratio - 0.5d;
            var first = (int)Math.Max(0d, Math.Ceiling(center - radius));
            var last = (int)Math.Min(sourceLength - 1d, Math.Floor(center + radius));
            var weights = new float[checked(last - first + 1)];
            double sum = 0;
            for (var index = 0; index < weights.Length; index++)
            {
                if ((index & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var value = Cubic((float)((first + index - center) / scale));
                weights[index] = value;
                sum += value;
            }

            if (sum > 0)
            {
                var divisor = (float)sum;
                for (var index = 0; index < weights.Length; index++)
                {
                    if ((index & 1023) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    weights[index] /= divisor;
                }
            }

            kernels[target] = new Kernel(first, weights);
        }

        return kernels;
    }

    /// <summary>Evaluates the radius-two Catmull–Rom cubic kernel without a color transfer function.</summary>
    /// <param name="distance">Signed distance from the sampling center in units of the widened source sampling scale.</param>
    /// <returns>The symmetric cubic weight, or zero at and beyond distance two.</returns>
    private static float Cubic(float distance)
    {
        var x = MathF.Abs(distance);
        if (x <= 1f)
        {
            return (1.5f * x - 2.5f) * x * x + 1f;
        }

        if (x < 2f)
        {
            return ((-0.5f * x + 2.5f) * x - 4f) * x + 2f;
        }

        return 0f;
    }

    /// <summary>Rounds one normalized channel to the nearest byte with half values rounded upward and saturation.</summary>
    /// <param name="value">Filtered straight channel value, which can overshoot the normalized interval.</param>
    /// <returns>The rounded channel clamped to the inclusive byte range.</returns>
    private static byte Pack(float value)
    {
        return (byte)Math.Clamp(value * 255f + 0.5f, 0f, 255f);
    }

    /// <summary>Checks cancellation once per 1024 filtering operations, including the initial operation.</summary>
    /// <param name="work">Cyclic operation counter in the inclusive range zero through 1023.</param>
    /// <param name="token">Cancellation token checked whenever the counter is zero.</param>
    /// <exception cref="OperationCanceledException">Filtering was canceled.</exception>
    private static void CheckCancellation(ref int work, CancellationToken token)
    {
        if (work == 0)
        {
            token.ThrowIfCancellationRequested();
        }

        work = (work + 1) & 1023;
    }

    /// <summary>Stores one destination coordinate's consecutive source support and normalized weights.</summary>
    /// <param name="Start">First source coordinate contributing to the destination coordinate.</param>
    /// <param name="Weights">Ordered coefficients for consecutive source coordinates beginning at <paramref name="Start" />.</param>
    private readonly record struct Kernel(int Start, float[] Weights);
}
