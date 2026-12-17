using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins the preparation budgets, including the one that behaves differently from its neighbours.</summary>
/// <remarks>
///     Two of the three byte budgets admit zero and the third does not, which is easy to read past:
///     a zero sample or pixel allowance is a meaningful "prepare nothing", while a zero
///     per-image allowance would reject every referenced PNG including absent ones and is therefore
///     a configuration error rather than a policy. The normal-admission threshold is a reciprocal
///     condition number in <c>[0,1)</c> — closed at zero, open at one — because one would refuse
///     every normal a real matrix can produce.
/// </remarks>
public sealed class NativeScenePreparationOptionsTests
{
    /// <summary>Existing generic callers retain Declared; the world presenter explicitly chooses its own default.</summary>
    [Fact]
    public void DisplayPolicyIsOptInForGenericPreparationAndOnForWorldPresenter()
    {
        Assert.Same(NativeSceneDisplayFiltering.Declared, Options().DisplayFiltering);
        Assert.False(Options().DisplayFiltering.FiltersDistance);
        var world = new NativeWorldScenePresenterOptions();
        Assert.True(world.FilterDistantTextures);
        Assert.False(world.PointSampledTextures);
        var filtered = new NativeScenePreparationOptions(11, 22, 33)
            { DisplayFiltering = NativeSceneDisplayFiltering.Recommended };
        Assert.Equal(1, filtered.DisplayFiltering.MaximumAnisotropy);
        Assert.Equal(11, filtered.MaximumSampleBytes);
        Assert.Equal(22, filtered.MaximumEncodedImageBytes);
        Assert.Equal(33, filtered.MaximumPixelBytes);
        Assert.Throws<ArgumentNullException>(() => new NativeScenePreparationOptions(1, 1, 1)
            { DisplayFiltering = null! });
    }

    /// <summary>
    ///     Creates preparation options with independently selectable byte budgets and the shared default normal
    ///     threshold.
    /// </summary>
    /// <param name="sampleBytes">Maximum sample storage bytes.</param>
    /// <param name="encodedImageBytes">Maximum bytes for one encoded image.</param>
    /// <param name="pixelBytes">Maximum decoded pixel storage bytes.</param>
    private static NativeScenePreparationOptions Options(
        long sampleBytes = 1024, int encodedImageBytes = 512, long pixelBytes = 2048)
    {
        return new NativeScenePreparationOptions(sampleBytes, encodedImageBytes, pixelBytes);
    }

    /// <summary>Distinct byte budgets and the normal threshold reach their corresponding preparation properties.</summary>
    [Fact]
    public void EachBudgetReachesItsOwnProperty()
    {
        // Three numbers of two different types, so a transposition of the two longs would compile.
        var options = new NativeScenePreparationOptions(11, 22, 33, 0.25);

        Assert.Equal(11L, options.MaximumSampleBytes);
        Assert.Equal(22, options.MaximumEncodedImageBytes);
        Assert.Equal(33L, options.MaximumPixelBytes);
        Assert.Equal(0.25, options.MinimumReciprocalCondition);
    }

    /// <summary>Sample and pixel budgets accept zero while the encoded-image budget rejects it.</summary>
    [Fact]
    public void TheSampleAndPixelBudgetsAdmitZeroButThePerImageBudgetDoesNot()
    {
        // The asymmetry is the point of this case. Zero sample or pixel bytes says "retain nothing",
        // which is a policy; zero per-image bytes says "no PNG is ever small enough", which is not.
        Assert.Equal(0L, Options(0).MaximumSampleBytes);
        Assert.Equal(0L, Options(pixelBytes: 0).MaximumPixelBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(encodedImageBytes: 0));
    }

    /// <summary>Either aggregate byte budget rejects the supplied negative value.</summary>
    /// <param name="bytes">A negative sample or pixel budget.</param>
    [Theory]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    public void ANegativeSampleOrPixelBudgetIsRefused(long bytes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(bytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(pixelBytes: bytes));
    }

    /// <summary>The per-image encoded-byte budget rejects a negative value.</summary>
    [Fact]
    public void ANegativePerImageBudgetIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Options(encodedImageBytes: -1));
    }

    /// <summary>Normal-admission thresholds below zero, at or above one, or nonfinite are rejected.</summary>
    /// <param name="condition">The invalid minimum reciprocal condition threshold.</param>
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ANormalThresholdOutsideZeroToOneIsRefused(double condition)
    {
        // Closed at zero, open at one: a reciprocal condition of one would demand a perfectly
        // conditioned matrix and reject every normal a real transform produces.
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeScenePreparationOptions(1, 1, 1, condition));
    }

    /// <summary>Zero is accepted and retained as the minimum reciprocal condition threshold.</summary>
    [Fact]
    public void ZeroIsAdmittedAsAThresholdThatRefusesNothing()
    {
        Assert.Equal(0.0, new NativeScenePreparationOptions(1, 1, 1, 0.0).MinimumReciprocalCondition);
    }

    /// <summary>Default preparation uses the normal evaluator's published reciprocal-condition threshold.</summary>
    [Fact]
    public void TheDefaultThresholdIsTheExistingSharedPolicyRatherThanALocalConstant()
    {
        // The default is deliberately the evaluator's own published constant, so the native path
        // and the portable one admit the same normals. A local copy would let them drift apart.
        Assert.Equal(SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
            Options().MinimumReciprocalCondition);
    }

    /// <summary>Large sample, pixel and encoded-image budgets retain their full declared integer ranges.</summary>
    [Fact]
    public void TheFullLongRangeSurvivesWithoutNarrowing()
    {
        var options = new NativeScenePreparationOptions(long.MaxValue, int.MaxValue, long.MaxValue - 1);

        Assert.Equal(long.MaxValue, options.MaximumSampleBytes);
        Assert.Equal(int.MaxValue, options.MaximumEncodedImageBytes);
        Assert.Equal(long.MaxValue - 1, options.MaximumPixelBytes);
    }
}
