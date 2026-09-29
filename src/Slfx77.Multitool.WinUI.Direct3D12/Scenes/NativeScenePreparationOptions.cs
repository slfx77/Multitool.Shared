using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Explicit independent CPU sample, encoded-image and retained-pixel limits for normalized scene preparation.</summary>
/// <remarks>
///     These are payload limits, not a process or GPU budget. Sample counts retain the component
///     exclusions for managed headers, source/evaluator storage and borrowed data. PNG admission/BCL/native
///     codec scratch storage is separate; encoded copies are limited per referenced source image.
/// </remarks>
public sealed class NativeScenePreparationOptions
{
    /// <summary>Validates the complete sample-pair budget and the unchanged native PNG/normal preparation policies.</summary>
    /// <param name="maximumSampleBytes">Nonnegative combined payload allowance for both complete pose/normal pairs.</param>
    /// <param name="maximumEncodedImageBytes">Positive limit for each copied referenced PNG.</param>
    /// <param name="maximumPixelBytes">Nonnegative total retained RGBA8 payload allowance.</param>
    /// <param name="minimumReciprocalCondition">
    ///     Finite normal admission threshold in [0,1), defaulting to the existing 2^-40
    ///     policy.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A budget or normal condition threshold is invalid.</exception>
    public NativeScenePreparationOptions(long maximumSampleBytes, int maximumEncodedImageBytes,
        long maximumPixelBytes,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumSampleBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEncodedImageBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumPixelBytes);
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 ||
            minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        MaximumSampleBytes = maximumSampleBytes;
        MaximumEncodedImageBytes = maximumEncodedImageBytes;
        MaximumPixelBytes = maximumPixelBytes;
        MinimumReciprocalCondition = minimumReciprocalCondition;
    }

    /// <summary>Gets the complete two-pair sample payload allowance with existing component exclusions.</summary>
    public long MaximumSampleBytes { get; }

    /// <summary>Gets the maximum single referenced encoded PNG copy size.</summary>
    public int MaximumEncodedImageBytes { get; }

    /// <summary>Gets the maximum total retained straight RGBA8 pixel payload.</summary>
    public long MaximumPixelBytes { get; }

    /// <summary>Gets the explicit normal admission policy used for every sample in the prepared source.</summary>
    public double MinimumReciprocalCondition { get; }
}
