using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Bounds and admits an authored PNG mip chain before any lower level reaches a native decoder.</summary>
internal static class SceneAuthoredMipAdmission
{
    /// <summary>Copies and validates exact authored lower levels, without filtering or completing a partial chain.</summary>
    /// <param name="image">An owned scene image whose base PNG was already admitted.</param>
    /// <param name="baseWidth">Admitted level-zero width.</param>
    /// <param name="baseHeight">Admitted level-zero height.</param>
    /// <param name="maximumEncodedBytes">Positive aggregate allowance for base and lower encoded PNG copies.</param>
    /// <param name="remainingPixelBytes">Remaining integer RGBA decode allowance after accounting for the base image.</param>
    /// <param name="cancellationToken">Cancellation checked during preflight, copying and bounded PNG admission.</param>
    /// <returns>Owned admitted lower levels in their original order; color and data views may share their decoded bytes.</returns>
    /// <exception cref="InvalidDataException">Dimensions, encoded payload or the complete retained chain exceed admission.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled before publication.</exception>
    internal static IReadOnlyList<SceneEncodedMipLevel> Prepare(SceneImage image, uint baseWidth, uint baseHeight,
        int maximumEncodedBytes, long remainingPixelBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEncodedBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(remainingPixelBytes);
        cancellationToken.ThrowIfCancellationRequested();
        long encodedBytes = image.ByteLength;
        long pixelBytes = 0;
        var width = baseWidth;
        var height = baseHeight;
        foreach (var level in image.MipLevels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (width == 0 || height == 0 || (width == 1 && height == 1))
            {
                throw new InvalidDataException("Authored mip dimensions have no smaller valid level.");
            }

            width = Math.Max(1u, width / 2);
            height = Math.Max(1u, height / 2);
            if (level.Width != width || level.Height != height)
            {
                throw new InvalidDataException("Authored mip dimensions must halve each preceding axis.");
            }

            encodedBytes = checked(encodedBytes + level.ByteLength);
            // Minimum integer storage rejects impossible budgets before copying. PNG admission below
            // charges each actual RGBA8/RGBA16 size before any native decoder runs.
            pixelBytes = checked(pixelBytes + (long)level.Width * level.Height * 4);
        }

        if (encodedBytes > maximumEncodedBytes || pixelBytes > remainingPixelBytes)
        {
            throw new InvalidDataException("The authored mip chain exceeds its encoded or retained pixel budget.");
        }

        var levels = new SceneEncodedMipLevel[image.MipLevels.Count];
        for (var index = 0; index < levels.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = image.MipLevels[index];
            var encoded = source.CopyContent();
            var (actualWidth, actualHeight, bytes) =
                ScenePngAdmission.Validate(encoded, remainingPixelBytes, cancellationToken);
            if (actualWidth != source.Width || actualHeight != source.Height)
            {
                throw new InvalidDataException("Authored mip dimensions disagree with their encoded image.");
            }

            levels[index] = new SceneEncodedMipLevel(encoded, actualWidth, actualHeight, bytes);
            remainingPixelBytes -= bytes;
        }

        return Array.AsReadOnly(levels);
    }
}
