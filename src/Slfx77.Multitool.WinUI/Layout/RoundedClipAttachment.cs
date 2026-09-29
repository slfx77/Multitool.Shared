using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Owns one resize subscription and composition clip without owning the target element.</summary>
internal sealed class RoundedClipAttachment : IDisposable
{
    private readonly RectangleClip _clip;
    private readonly FrameworkElement _element;
    private readonly Visual _visual;
    private bool _disposed;

    /// <summary>Attaches an equally rounded rectangle using NMT's existing composition behavior.</summary>
    internal RoundedClipAttachment(FrameworkElement element, float radius)
    {
        _element = element;
        _visual = ElementCompositionPreview.GetElementVisual(element);
        _clip = _visual.Compositor.CreateRectangleClip();
        var corner = new Vector2(radius, radius);
        _clip.TopLeftRadius = corner;
        _clip.TopRightRadius = corner;
        _clip.BottomLeftRadius = corner;
        _clip.BottomRightRadius = corner;
        _visual.Clip = _clip;
        Resize();
        _element.SizeChanged += OnSizeChanged;
    }

    /// <summary>Unsubscribes resizing and releases only this attachment's clip.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _element.SizeChanged -= OnSizeChanged;
        if (ReferenceEquals(_visual.Clip, _clip))
        {
            _visual.Clip = null;
        }

        _clip.Dispose();
    }

    /// <summary>Tracks the final arranged bounds without changing element measurement.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        Resize();
    }

    /// <summary>Updates the rectangle extent while preserving its corner radii.</summary>
    private void Resize()
    {
        _clip.Right = (float)_element.ActualWidth;
        _clip.Bottom = (float)_element.ActualHeight;
    }
}
