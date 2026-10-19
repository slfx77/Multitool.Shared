// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Decides when the screen background pass fills and copies an image, which of its two upload banks it writes, and
///     what its texture holds once a recording's submission outcome is known.
/// </summary>
/// <remarks>
///     The texture holds an image only after the recording that copied it was submitted. A frame whose described image
///     equals the held one (same size and key) needs no fill; any other frame stages a fill into the bank the last
///     submitted copy did not read, so a bank is never rewritten while a later submitted copy may still read it. An
///     abandoned recording leaves the texture as it was, and the next frame fills again into the same bank; an uncertain
///     submission forgets the held image, so the next frame refills whatever the GPU did. The caller serializes staging,
///     recording and outcomes on the renderer's thread.
/// </remarks>
internal sealed class SceneScreenBackgroundUploadState
{
    private ScreenBackgroundImage? _held;
    private int _nextBank;
    private ScreenBackgroundImage? _staged;
    private int _stagedBank;

    /// <summary>Gets the image the texture holds after the last submitted copy, or null.</summary>
    internal ScreenBackgroundImage? HeldImage => _held;

    /// <summary>Gets whether a fill is staged and its copy still has to be recorded and submitted.</summary>
    internal bool HasStagedFill => _staged is not null;

    /// <summary>Gets the bank holding the staged fill.</summary>
    /// <exception cref="InvalidOperationException">No fill is staged.</exception>
    internal int StagedBank => _staged is not null
        ? _stagedBank
        : throw new InvalidOperationException("No screen background fill is staged.");

    /// <summary>Decides whether one frame's described image needs a fill.</summary>
    /// <param name="image">The image the source described for this frame.</param>
    /// <returns>The bank to fill, 0 or 1, or -1 when the texture already holds the image.</returns>
    /// <exception cref="ArgumentException">The image is <c>default</c>.</exception>
    internal int Stage(ScreenBackgroundImage image)
    {
        if (!image.IsValid)
        {
            throw new ArgumentException("The screen background image has no size.", nameof(image));
        }

        if (_held == image)
        {
            _staged = null;
            return -1;
        }

        _staged = image;
        _stagedBank = _nextBank;
        return _stagedBank;
    }

    /// <summary>Forgets the held and staged images after the texture was replaced by a larger one.</summary>
    internal void Forget()
    {
        _held = null;
        _staged = null;
    }

    /// <summary>Publishes or discards the staged copy according to the outcome of the recording that copied it.</summary>
    /// <param name="outcome">The recording's final submission classification.</param>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is undefined.</exception>
    internal void Publish(SubmissionOutcome outcome)
    {
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        if (_staged is not { } staged)
        {
            return;
        }

        _staged = null;
        switch (outcome)
        {
            case SubmissionOutcome.Submitted:
                _held = staged;
                _nextBank = 1 - _stagedBank;
                break;
            case SubmissionOutcome.SubmissionUncertain:
                _held = null;
                break;
            default:
                // An abandoned recording ran nothing: the texture and the next bank stay as they were.
                break;
        }
    }
}
