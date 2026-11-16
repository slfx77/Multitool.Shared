// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Arranges a borrowed cover over the scene without letting it contribute to viewport measurement.</summary>
/// <remarks>Owns only the wrapper and its clip. The host owns admission and lifetime; the application owns the cover.</remarks>
internal sealed class WorldSceneCoverPanel : Panel
{
    private readonly FrameworkElement _scene;
    private readonly RectangleGeometry _clip = new();
    private readonly Border _coverHost = new() { Visibility = Visibility.Collapsed };

    /// <summary>Retains the existing scene slot beneath a separately clipped cover slot.</summary>
    /// <param name="scene">The existing scene slot, whose desired size alone determines this panel's desired size.</param>
    internal WorldSceneCoverPanel(FrameworkElement scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        _scene = scene;
        _coverHost.Clip = _clip;
        AutomationProperties.SetAutomationId(_coverHost, "World.SceneCover");
        Children.Add(scene);
        Children.Add(_coverHost);
    }

    /// <summary>Gets the borrowed element, without exposing either retained slot.</summary>
    internal FrameworkElement? Cover => _coverHost.Child as FrameworkElement;

    /// <summary>Attaches an already admitted cover or releases the previous borrowed element.</summary>
    /// <param name="cover">The new cover, or null to detach it.</param>
    internal void SetCover(FrameworkElement? cover)
    {
        _coverHost.Child = cover;
    }

    /// <summary>Hides the wrapper without changing the borrowed element's own display or input policy.</summary>
    /// <param name="visible">Whether the host is actively showing the current entry in 3D.</param>
    internal void SetCoverVisible(bool visible)
    {
        _coverHost.Visibility = visible && Cover is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Measures as the scene alone, even when a cover requests more space than the viewport.</summary>
    /// <param name="availableSize">The constraint from the world viewer.</param>
    /// <returns>The unchanged desired size of the scene slot.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        _scene.Measure(availableSize);
        var desired = _scene.DesiredSize;
        _coverHost.Measure(new Size(
            double.IsFinite(availableSize.Width) ? availableSize.Width : desired.Width,
            double.IsFinite(availableSize.Height) ? availableSize.Height : desired.Height));
        return desired;
    }

    /// <summary>Places both slots in the scene rectangle and clips overflow without modifying the cover's own clip.</summary>
    /// <param name="finalSize">The arranged scene rectangle.</param>
    /// <returns>The unchanged arranged size.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var bounds = new Rect(0, 0, finalSize.Width, finalSize.Height);
        _scene.Arrange(bounds);
        _coverHost.Arrange(bounds);
        _clip.Rect = bounds;
        return finalSize;
    }
}
