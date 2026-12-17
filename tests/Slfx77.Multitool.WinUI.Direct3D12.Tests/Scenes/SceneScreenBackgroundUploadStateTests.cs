// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pins when the screen background pass fills an image, which bank it writes and what its texture holds.</summary>
/// <remarks>
///     The pass itself needs a device; this suite runs its portable decisions headless. A source is asked to fill only
///     when the described size or key differs from the image the last submitted copy put in the texture, and a bank is
///     never rewritten while the last submitted copy may still read it.
/// </remarks>
public sealed class SceneScreenBackgroundUploadStateTests
{
    /// <summary>The first image fills bank 0; once its copy is submitted the same image needs no fill on later frames.</summary>
    [Fact]
    public void SubmittedImageIsNotFilledAgain()
    {
        var state = new SceneScreenBackgroundUploadState();
        var image = new ScreenBackgroundImage(426, 400, 7);

        Assert.Equal(0, state.Stage(image));
        Assert.True(state.HasStagedFill);
        state.Publish(SubmissionOutcome.Submitted);
        Assert.Equal(image, state.HeldImage);
        Assert.False(state.HasStagedFill);
        for (var frame = 0; frame < 3; frame++)
        {
            Assert.Equal(-1, state.Stage(image));
            Assert.False(state.HasStagedFill);
            state.Publish(SubmissionOutcome.Submitted);
        }

        Assert.Equal(image, state.HeldImage);
    }

    /// <summary>A new key or size fills the other bank; banks alternate only with submitted copies.</summary>
    [Fact]
    public void ChangedImagesAlternateBanks()
    {
        var state = new SceneScreenBackgroundUploadState();
        Assert.Equal(0, state.Stage(new ScreenBackgroundImage(4, 4, 1)));
        state.Publish(SubmissionOutcome.Submitted);
        Assert.Equal(1, state.Stage(new ScreenBackgroundImage(4, 4, 2)));
        Assert.Equal(1, state.StagedBank);
        state.Publish(SubmissionOutcome.Submitted);
        Assert.Equal(0, state.Stage(new ScreenBackgroundImage(5, 4, 2)));
        state.Publish(SubmissionOutcome.Submitted);
        Assert.Equal(1, state.Stage(new ScreenBackgroundImage(5, 5, 2)));
    }

    /// <summary>
    ///     An abandoned recording ran nothing: the texture keeps the earlier image and the next frame fills the same bank
    ///     again.
    /// </summary>
    [Fact]
    public void AbandonedCopyRefillsTheSameBank()
    {
        var state = new SceneScreenBackgroundUploadState();
        var first = new ScreenBackgroundImage(8, 8, 1);
        var second = new ScreenBackgroundImage(8, 8, 2);
        state.Stage(first);
        state.Publish(SubmissionOutcome.Submitted);

        Assert.Equal(1, state.Stage(second));
        state.Publish(SubmissionOutcome.DefinitelyAbandoned);
        Assert.Equal(first, state.HeldImage);
        Assert.Equal(1, state.Stage(second));
        Assert.Equal(-1, state.Stage(first));
    }

    /// <summary>An uncertain submission forgets what the texture holds, so even the earlier image is filled again.</summary>
    [Fact]
    public void UncertainCopyForgetsTheHeldImage()
    {
        var state = new SceneScreenBackgroundUploadState();
        var first = new ScreenBackgroundImage(8, 8, 1);
        state.Stage(first);
        state.Publish(SubmissionOutcome.Submitted);
        state.Stage(new ScreenBackgroundImage(8, 8, 2));
        state.Publish(SubmissionOutcome.SubmissionUncertain);

        Assert.Null(state.HeldImage);
        Assert.Equal(1, state.Stage(first));
    }

    /// <summary>A replaced texture holds nothing, so the next frame fills whatever it describes.</summary>
    [Fact]
    public void ForgetRequiresAFill()
    {
        var state = new SceneScreenBackgroundUploadState();
        var image = new ScreenBackgroundImage(8, 8, 1);
        state.Stage(image);
        state.Publish(SubmissionOutcome.Submitted);
        state.Forget();

        Assert.Null(state.HeldImage);
        Assert.False(state.HasStagedFill);
        Assert.NotEqual(-1, state.Stage(image));
    }

    /// <summary>An outcome without a staged fill changes nothing; invalid inputs are refused.</summary>
    [Fact]
    public void OutcomesWithoutAFillAndInvalidInputsAreHarmless()
    {
        var state = new SceneScreenBackgroundUploadState();
        state.Publish(SubmissionOutcome.SubmissionUncertain);
        Assert.Null(state.HeldImage);
        Assert.Throws<InvalidOperationException>(() => state.StagedBank);
        Assert.Throws<ArgumentException>(() => state.Stage(default));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Publish((SubmissionOutcome)99));
        Assert.Equal(0, state.Stage(new ScreenBackgroundImage(1, 1, 0)));
    }
}
