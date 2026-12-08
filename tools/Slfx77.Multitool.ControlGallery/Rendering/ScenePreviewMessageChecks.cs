// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json.Nodes;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>
///     Checks a scene preview's message (<see cref="NativeScenePreview.SetMessage" />): in the viewport's place while
///     nothing is presented, cleared by an adoption, in the preview's last row below a presented picture within 40% of
///     the preview's height, the room given back when it is removed, and under the commands a host moved onto the
///     picture.
/// </summary>
/// <remarks>
///     The scene-selection probe window owns the preview, the presenter, the fixtures and the report; this class sets
///     messages and reads the layout. Every expectation is worked from the rule (the viewport's grid row 1, the last
///     row 5, at most 560 DIP wide in the picture's place, 40% of the preview's height below it, the identities under
///     the preview's prefix), never by calling Shared's layout helper. Positions are compared within one DIP. Every
///     check but <see cref="CheckInPlaceAsync" /> removes its message before it returns. Use on the window's UI thread.
/// </remarks>
internal sealed class ScenePreviewMessageChecks
{
    private const double Rounding = 1;
    private const double BelowShare = 0.40;
    private const double InPlaceWidth = 560;
    private const double Side = 420;
    private const double SmallWidth = 320;
    private const double SmallHeight = 240;
    private const int PictureRow = 1;
    private const int BelowRow = 5;
    private const string Summary = "Probe message: nothing is drawn, and this sentence wraps across a narrow preview.";
    private const string Reason = "Probe reason, first line.\nProbe reason, second line.";
    private static readonly string[] Parts = ["Probe part one", "Probe part two"];
    private static readonly string[] ManyParts =
        [.. Enumerable.Range(1, 30).Select(static index => string.Create(CultureInfo.InvariantCulture,
            $"Probe part {index}, left out because its behaviour is not understood."))];
    private static readonly string[] PartIds = ["Summary", "Reason", "NotDrawn", "Loading"];

    private readonly Action<string, bool, JsonObject> _check;
    private readonly string _prefix;
    private readonly NativeScenePreview _preview;
    private readonly Func<double, double, Task<bool>> _setStageSize;
    private readonly Func<Task> _settle;

    /// <summary>Borrows the probe window's preview and report.</summary>
    /// <param name="preview">The mounted preview.</param>
    /// <param name="prefix">The preview's automation prefix.</param>
    /// <param name="check">Records one gated check: its name, the result and the measured details.</param>
    /// <param name="settle">Runs layout and yields for deferred work.</param>
    /// <param name="setStageSize">Gives the preview's stage an exact size and says whether it was reached.</param>
    internal ScenePreviewMessageChecks(NativeScenePreview preview, string prefix,
        Action<string, bool, JsonObject> check, Func<Task> settle, Func<double, double, Task<bool>> setStageSize)
    {
        _preview = preview;
        _prefix = prefix;
        _check = check;
        _settle = settle;
        _setStageSize = setStageSize;
    }

    /// <summary>
    ///     With nothing presented, sets a message and checks that it lies in the viewport's row, centred inside the
    ///     stage and at most 560 DIP wide, that the last row stays empty, and that it shows the host's texts under its
    ///     identities with its captions named and no tab stop. The message stays set, for the adoption that follows to
    ///     clear (<see cref="CheckClearedByAdoption" />).
    /// </summary>
    /// <returns>Completion with the message shown and the stage 420 x 420.</returns>
    internal async Task CheckInPlaceAsync()
    {
        var sized = await _setStageSize(Side, Side);
        var message = new ScenePreviewMessage(Summary, Reason, Parts, true);
        _preview.SetMessage(message);
        await _settle();
        var panel = _preview.MessagePanel;
        var root = panel.Root;
        var nothingPresented = (_preview.View.Visibility == Visibility.Collapsed || _preview.View.Content is null) &&
                               _preview.Map.Visibility == Visibility.Collapsed;
        var shown = SceneSelectionProbeWindow.IsShown(root);
        var stage = Bounds(_preview.Overlay);
        var bounds = shown ? Bounds(root) : default;
        var centred = shown && Close(bounds.X + bounds.Width / 2, stage.X + stage.Width / 2) &&
                      Close(bounds.Y + bounds.Height / 2, stage.Y + stage.Height / 2);
        var placed = shown && Grid.GetRow(root) == PictureRow && Within(bounds, stage) &&
                     bounds.Width <= InPlaceWidth + Rounding && centred && LastRowHeight() is <= Rounding;
        var texts = panel.Summary.Text == Summary && panel.Reason.Text == Reason &&
                    SceneSelectionProbeWindow.IsShown(panel.Reason) &&
                    SceneSelectionProbeWindow.IsShown(panel.NotDrawn) &&
                    panel.NotDrawn.Children.Count == Parts.Length + 1 &&
                    panel.NotDrawn.Children.Skip(1).OfType<TextBlock>().Select(static line => line.Text)
                        .SequenceEqual(Parts, StringComparer.Ordinal) &&
                    SceneSelectionProbeWindow.IsShown(panel.Loading) && panel.Loading.IsActive;
        var named = !string.IsNullOrWhiteSpace(panel.NotDrawnCaption.Text) &&
                    !string.IsNullOrWhiteSpace(AutomationProperties.GetName(root)) &&
                    !string.IsNullOrWhiteSpace(AutomationProperties.GetName(panel.Loading));
        var (identified, identities) = ReadIdentities();
        var tabStops = CountTabStops(root);
        var current = Equals(_preview.Message, message);
        _check("scene-message-in-place-of-picture",
            sized && nothingPresented && placed && texts && named && identified && tabStops == 0 && current,
            new JsonObject
            {
                ["sized"] = sized, ["nothingPresented"] = nothingPresented, ["shown"] = shown,
                ["row"] = Grid.GetRow(root), ["x"] = bounds.X, ["y"] = bounds.Y, ["width"] = bounds.Width,
                ["height"] = bounds.Height, ["stageWidth"] = stage.Width, ["stageHeight"] = stage.Height,
                ["centred"] = centred, ["lastRowHeight"] = LastRowHeight(), ["placed"] = placed, ["texts"] = texts,
                ["named"] = named, ["identities"] = identities, ["tabStops"] = tabStops, ["current"] = current
            });
    }

    /// <summary>
    ///     Checks, after an adoption that followed <see cref="CheckInPlaceAsync" />, that the presenter cleared the
    ///     message and the panel is hidden, then removes any message left, so later checks see the preview as a host
    ///     that sets none.
    /// </summary>
    internal void CheckClearedByAdoption()
    {
        var root = _preview.MessagePanel.Root;
        var presented = _preview.View is { Visibility: Visibility.Visible, Content: not null };
        var cleared = _preview.Message is null;
        var hidden = root.Visibility == Visibility.Collapsed;
        _check("scene-message-cleared-by-adoption", presented && cleared && hidden,
            new JsonObject { ["presented"] = presented, ["cleared"] = cleared, ["panelHidden"] = hidden });
        _preview.SetMessage(null);
    }

    /// <summary>
    ///     With a picture presented at 420 x 420, sets a short and then a long message and checks that each lies in the
    ///     last row across the preview's width, below the stage and off it, the stage giving it room; that the long one
    ///     stops at 40% of the preview's height and scrolls; and that removing the message gives the stage its room
    ///     back.
    /// </summary>
    /// <returns>Completion with no message and the stage 420 x 420.</returns>
    internal async Task CheckBelowPictureAsync()
    {
        var sized = await _setStageSize(Side, Side);
        var presented = _preview.View is { Visibility: Visibility.Visible, Content: not null };
        var before = Bounds(_preview.Overlay);
        var (shortHolds, shortDetail) = await ReadBelowAsync(new ScenePreviewMessage(Summary, Reason, Parts), before);
        var (longHolds, longDetail) = await ReadBelowAsync(new ScenePreviewMessage(Summary, Reason, ManyParts), before);
        var root = _preview.MessagePanel.Root;
        var capped = Close(root.ActualHeight, BelowShare * _preview.ActualHeight) && root.ScrollableHeight > 0;
        longDetail["capped"] = capped;
        _check("scene-message-below-picture", sized && presented && shortHolds && longHolds && capped,
            new JsonObject
            {
                ["sized"] = sized, ["presented"] = presented, ["short"] = shortDetail, ["long"] = longDetail
            });

        _preview.SetMessage(null);
        await _settle();
        var after = Bounds(_preview.Overlay);
        var hidden = root.Visibility == Visibility.Collapsed && _preview.Message is null;
        var restored = Close(after.Height, before.Height) && Close(after.Width, before.Width);
        _check("scene-message-removed-gives-room-back", hidden && LastRowHeight() is <= Rounding && restored,
            new JsonObject
            {
                ["panelHidden"] = hidden, ["lastRowHeight"] = LastRowHeight(), ["stageHeightBefore"] = before.Height,
                ["stageHeightAfter"] = after.Height, ["restored"] = restored
            });
    }

    /// <summary>
    ///     With the commands on the picture and nothing presented, at 320 x 240, sets a message long enough to reach
    ///     the viewport's top right corner and checks that it lies in the viewport's row under the stage and that the
    ///     Overlays button there still takes the hit at its centre, then removes the message.
    /// </summary>
    /// <returns>Completion with no message and the stage 320 x 240.</returns>
    internal async Task CheckUnderCommandsAsync()
    {
        var sized = await _setStageSize(SmallWidth, SmallHeight);
        _preview.SetMessage(new ScenePreviewMessage(Summary, Reason, ManyParts));
        await _settle();
        var root = _preview.MessagePanel.Root;
        var button = _preview.Overlay.OptionsButton;
        var corner = SceneSelectionProbeWindow.FindById<Panel>(_preview, _prefix + ".Corner");
        var onPicture = _preview.CommandsOnPicture && corner is not null &&
                        SceneSelectionProbeWindow.IsWithin(button, corner) && SceneSelectionProbeWindow.IsShown(button);
        var inPlace = SceneSelectionProbeWindow.IsShown(root) && Grid.GetRow(root) == PictureRow;
        var under = Canvas.GetZIndex(root) < Canvas.GetZIndex(_preview.Overlay);
        var overlaps = onPicture && inPlace &&
                       SceneSelectionProbeWindow.Intersects(Bounds(root), Bounds(button));
        List<UIElement> hits = onPicture ? HitsAt(button) : [];
        var taken = hits.Count > 0 && SceneSelectionProbeWindow.IsWithin(hits[0], button);
        var first = hits.Count > 0 ? hits[0] : null;
        var firstInMessage = first is not null && SceneSelectionProbeWindow.IsWithin(first, root);
        _preview.SetMessage(null);
        await _settle();
        var removed = _preview.Message is null && root.Visibility == Visibility.Collapsed;
        _check("scene-message-under-picture-commands", sized && onPicture && inPlace && under && taken && removed,
            new JsonObject
            {
                ["sized"] = sized, ["commandsOnPicture"] = onPicture, ["inPlace"] = inPlace,
                ["drawnUnderStage"] = under, ["overlapsOverlaysButton"] = overlaps, ["buttonTakesHit"] = taken,
                ["firstHit"] = first?.GetType().Name, ["firstHitInMessage"] = firstInMessage, ["removed"] = removed
            });
    }

    /// <summary>Sets a message with a picture presented and reads where it lies.</summary>
    /// <param name="message">The message.</param>
    /// <param name="before">The stage's bounds without a message.</param>
    /// <returns>
    ///     Whether it lies in the last row below the stage, within 40% of the preview's height, with the record.
    /// </returns>
    private async Task<(bool Holds, JsonObject Detail)> ReadBelowAsync(ScenePreviewMessage message, Rect before)
    {
        _preview.SetMessage(message);
        await _settle();
        var root = _preview.MessagePanel.Root;
        var shown = SceneSelectionProbeWindow.IsShown(root);
        var stage = Bounds(_preview.Overlay);
        var bounds = shown ? Bounds(root) : default;
        var limit = BelowShare * _preview.ActualHeight;
        var row = Grid.GetRow(root) == BelowRow;
        var offStage = shown && !SceneSelectionProbeWindow.Intersects(bounds, stage) &&
                       bounds.Y >= stage.Y + stage.Height - Rounding;
        var across = shown && Close(bounds.X, 0) && Close(bounds.Width, _preview.ActualWidth);
        var inside = shown && bounds.Y + bounds.Height <= _preview.ActualHeight + Rounding;
        var withinLimit = root.ActualHeight <= limit + Rounding;
        var roomGiven = stage.Height < before.Height - Rounding;
        var current = Equals(_preview.Message, message);
        return (shown && row && offStage && across && inside && withinLimit && roomGiven && current, new JsonObject
        {
            ["shown"] = shown, ["row"] = Grid.GetRow(root), ["x"] = bounds.X, ["y"] = bounds.Y,
            ["width"] = bounds.Width, ["height"] = bounds.Height, ["limit"] = limit,
            ["stageBottom"] = stage.Y + stage.Height, ["stageHeight"] = stage.Height, ["offStage"] = offStage,
            ["acrossPreview"] = across, ["insidePreview"] = inside, ["withinLimit"] = withinLimit,
            ["roomGiven"] = roomGiven, ["current"] = current
        });
    }

    /// <summary>Reads the panel's and its parts' identities under the preview's prefix.</summary>
    /// <returns>Whether each is found on the panel's own element, with the record.</returns>
    private (bool Identified, JsonObject Detail) ReadIdentities()
    {
        var panel = _preview.MessagePanel;
        var detail = new JsonObject();
        var identified = ReferenceEquals(Find(_prefix + ".Message"), panel.Root);
        detail["Message"] = identified;
        FrameworkElement[] parts = [panel.Summary, panel.Reason, panel.NotDrawn, panel.Loading];
        for (var index = 0; index < parts.Length; index++)
        {
            var found = ReferenceEquals(Find(_prefix + ".Message." + PartIds[index]), parts[index]);
            detail[PartIds[index]] = found;
            identified &= found;
        }

        return (identified, detail);
    }

    /// <summary>Finds an element of the preview by automation identity.</summary>
    /// <param name="automationId">The identity.</param>
    /// <returns>The element, or null.</returns>
    private FrameworkElement? Find(string automationId)
    {
        return SceneSelectionProbeWindow.FindById<FrameworkElement>(_preview, automationId);
    }

    /// <summary>Gets the height of the preview's last grid row, the message's row below the picture.</summary>
    /// <returns>The height, or null when the preview's layout has no such row.</returns>
    private double? LastRowHeight()
    {
        return _preview.Content is Grid { RowDefinitions.Count: > BelowRow } layout
            ? layout.RowDefinitions[BelowRow].ActualHeight
            : null;
    }

    /// <summary>Counts the shown, enabled controls under a root that take keyboard focus.</summary>
    /// <param name="root">The subtree's root.</param>
    /// <returns>The count.</returns>
    private static int CountTabStops(DependencyObject root)
    {
        var count = 0;
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            if (current is Control { IsTabStop: true, IsEnabled: true, Visibility: Visibility.Visible })
            {
                count++;
            }

            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
            {
                pending.Push(VisualTreeHelper.GetChild(current, index));
            }
        }

        return count;
    }

    /// <summary>Lists the elements at an element's centre, topmost first.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The hit-testable elements of the preview at the point, by inverse z-order.</returns>
    private List<UIElement> HitsAt(FrameworkElement element)
    {
        var point = element.TransformToVisual(null)
            .TransformPoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
        return [.. VisualTreeHelper.FindElementsInHostCoordinates(point, _preview)];
    }

    /// <summary>Gets an element's bounds in the preview's coordinates.</summary>
    /// <param name="element">A shown element.</param>
    /// <returns>The bounds.</returns>
    private Rect Bounds(FrameworkElement element)
    {
        return element.TransformToVisual(_preview)
            .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    /// <summary>Tests whether two positions agree within one DIP.</summary>
    /// <param name="first">The first position.</param>
    /// <param name="second">The second position.</param>
    /// <returns>True when they differ by at most one DIP.</returns>
    private static bool Close(double first, double second)
    {
        return Math.Abs(first - second) <= Rounding;
    }

    /// <summary>Tests whether one rectangle lies inside another, within one DIP.</summary>
    /// <param name="inner">The inner rectangle.</param>
    /// <param name="outer">The outer rectangle.</param>
    /// <returns>True when no edge of the inner one lies more than one DIP outside the outer one.</returns>
    private static bool Within(Rect inner, Rect outer)
    {
        return inner.X >= outer.X - Rounding && inner.Y >= outer.Y - Rounding &&
               inner.X + inner.Width <= outer.X + outer.Width + Rounding &&
               inner.Y + inner.Height <= outer.Y + outer.Height + Rounding;
    }
}
