// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Where a scene preview's message lies, how tall it may grow and how automation finds it.</summary>
/// <remarks>
///     Nothing is laid over a picture (owner request, October 2026: no notes over the preview). While nothing is
///     presented, the message takes the picture's place; while a picture or the map shows, it lies below the preview's
///     other rows and may take at most <see cref="MaximumBelowShare" /> of the preview's height, scrolling beyond that,
///     so a long list of parts left out never squeezes the picture away. Sizes are in device-independent pixels (DIPs).
///     No WinUI type is used, so these rules are tested without a window.
/// </remarks>
public static class ScenePreviewMessageLayout
{
    /// <summary>The share of the preview's height a message below a picture may take, as an expanded strip may.</summary>
    public const double MaximumBelowShare = SceneOverlayStripLayout.MaximumExpandedShare;

    /// <summary>The widest a message in the picture's place grows, so its lines stay readable in a wide viewport.</summary>
    public const double InPlaceMaximumWidth = 560;

    /// <summary>The space around a message in the picture's place, and above a message below the picture.</summary>
    public const double Spacing = 8;

    /// <summary>The automation identifier's part after the preview's prefix for the whole message.</summary>
    public const string AutomationPart = "Message";

    /// <summary>The automation identifier's last part for the summary sentence.</summary>
    public const string SummaryPart = "Summary";

    /// <summary>The automation identifier's last part for the reason.</summary>
    public const string ReasonPart = "Reason";

    /// <summary>The automation identifier's last part for the list of parts left out.</summary>
    public const string NotDrawnPart = "NotDrawn";

    /// <summary>The automation identifier's last part for the progress ring.</summary>
    public const string LoadingPart = "Loading";

    /// <summary>Gets where the message lies.</summary>
    /// <param name="hasMessage">Whether a message is set.</param>
    /// <param name="pictureShown">Whether the viewport shows a mounted view or the map is shown.</param>
    /// <returns>Hidden without a message; otherwise in the picture's place while nothing is presented, else below.</returns>
    public static ScenePreviewMessagePlacement Place(bool hasMessage, bool pictureShown)
    {
        if (!hasMessage)
        {
            return ScenePreviewMessagePlacement.Hidden;
        }

        return pictureShown ? ScenePreviewMessagePlacement.BelowPicture : ScenePreviewMessagePlacement.InPlaceOfPicture;
    }

    /// <summary>Gets the height a message below the picture may take.</summary>
    /// <param name="previewHeight">The preview's laid-out height.</param>
    /// <returns>
    ///     <see cref="MaximumBelowShare" /> of a finite positive height; unlimited before the preview has a height, so the
    ///     first layout is not cut short.
    /// </returns>
    public static double BelowPictureHeightLimit(double previewHeight)
    {
        return double.IsFinite(previewHeight) && previewHeight > 0
            ? previewHeight * MaximumBelowShare
            : double.PositiveInfinity;
    }

    /// <summary>Gets the automation identifier of the message or one of its parts.</summary>
    /// <param name="prefix">The preview's automation prefix.</param>
    /// <param name="part">Null for the whole message, or one of the part constants.</param>
    /// <returns>The prefix, then <see cref="AutomationPart" />, then the part, separated by dots.</returns>
    /// <exception cref="ArgumentException">The prefix, or a part that is given, is empty or whitespace.</exception>
    public static string AutomationId(string prefix, string? part = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        if (part is null)
        {
            return prefix + "." + AutomationPart;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(part);
        return prefix + "." + AutomationPart + "." + part;
    }
}
