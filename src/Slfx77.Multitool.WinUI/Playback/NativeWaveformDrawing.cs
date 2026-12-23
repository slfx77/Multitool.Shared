using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Media;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Builds bounded native channel geometry only when an envelope or its layout changes.</summary>
/// <remarks>
///     A channel is one filled shape in the accent color between its highest and lowest samples, its outline a smooth
///     curve through every column's peak (owner, December 21: the shape with its outline smoothed, not flat-topped
///     columns and not separate bars, which could hide a peak). The marker alone shows the position, so a sound at
///     rest is as bright as one that has played.
/// </remarks>
internal sealed class NativeWaveformDrawing : IDisposable
{
    /// <summary>
    ///     A channel's path: the accent fill as a theme resource, so light, dark, high contrast (the system highlight
    ///     color) and a changed accent follow without code. The outline one pixel wide in the same color keeps silence
    ///     visible as a line. The marker keeps the owner's foreground.
    /// </summary>
    private const string ShapePathMarkup =
        "<Path xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" StrokeThickness=\"1\" " +
        "StrokeLineJoin=\"Round\" Fill=\"{ThemeResource AccentFillColorDefaultBrush}\" " +
        "Stroke=\"{ThemeResource AccentFillColorDefaultBrush}\" />";

    /// <summary>The room between two points of the outline: one at every pixel (owner, December 21: the finer one).</summary>
    private const double PointPitch = 1;

    private readonly Border _marker = new() { Width = 1, IsHitTestVisible = false };
    private readonly Control _owner;
    private readonly Canvas _shapes = new() { IsHitTestVisible = false };
    private double _durationSeconds;
    private AudioWaveformEnvelope? _envelope;
    private double _fraction;

    /// <summary>Creates a retained drawing group with independently owned played and unplayed geometries.</summary>
    internal NativeWaveformDrawing(Control owner)
    {
        _owner = owner;
        View = new Grid { Height = 96, IsHitTestVisible = false };
        View.Children.Add(_shapes);
        _marker.HorizontalAlignment = HorizontalAlignment.Left;
        _marker.SetBinding(Border.BackgroundProperty, ForegroundBinding());
        View.Children.Add(_marker);
        View.SizeChanged += OnSizeChanged;
    }

    /// <summary>The noninteractive bounded drawing behind the native range control.</summary>
    internal Grid View { get; }

    /// <summary>Detaches the only layout observer and releases all source-derived geometry.</summary>
    public void Dispose()
    {
        View.SizeChanged -= OnSizeChanged;
        _envelope = null;
        _shapes.Children.Clear();
    }

    /// <summary>Replaces the previous immutable snapshot and preserves source-channel separation.</summary>
    internal void SetEnvelope(AudioWaveformEnvelope? envelope, double durationSeconds)
    {
        _envelope = envelope;
        _durationSeconds = durationSeconds;
        View.Height = Math.Clamp((envelope?.Channels ?? 2) * 32, 96, 384);
        Rebuild();
    }

    /// <summary>Moves only the marker; playback never reconstructs channel geometry.</summary>
    internal void SetPosition(double fraction)
    {
        _fraction = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;
        var width = Math.Max(0, View.ActualWidth);
        _marker.Margin = new Thickness(Math.Max(0, width * _fraction - 0.5), 0, 0, 0);
    }

    /// <summary>Rebuilds the shapes after an actual size change.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        Rebuild();
    }

    /// <summary>Draws each channel as one shape over the part of the timeline read so far.</summary>
    private void Rebuild()
    {
        _shapes.Children.Clear();
        var width = View.ActualWidth;
        var height = View.ActualHeight;
        if (_envelope is not { BinCount: > 0 } envelope || !double.IsFinite(width) || width <= 0 || height <= 0)
        {
            SetPosition(_fraction);
            return;
        }

        var seconds = _durationSeconds > 0
            ? _durationSeconds
            : Math.Max(envelope.ProcessedFrames, envelope.TotalFrames ?? 0) / (double)envelope.SampleRate;
        if (seconds <= 0)
        {
            return;
        }

        var columns = new AudioWaveformColumns(envelope,
            (int)Math.Clamp(Math.Ceiling(width / PointPitch), 1, AudioWaveformColumns.MaximumColumns));
        var count = columns.Count;
        var scaleX = width / seconds / envelope.SampleRate;
        // A point stands at the middle of its column; the shape runs level from the first and to the last edge.
        var positions = new double[count];
        for (var column = 0; column < count; column++)
        {
            positions[column] = Math.Min(width, (columns.GetStartFrame(column) + columns.GetEndFrame(column)) * 0.5 * scaleX);
        }

        var start = Math.Min(width, columns.GetStartFrame(0) * scaleX);
        var end = Math.Min(width, columns.GetEndFrame(count - 1) * scaleX);
        var high = new double[count];
        var low = new double[count];
        var slopes = new double[count];
        var channelHeight = height / envelope.Channels;
        for (var channel = 0; channel < envelope.Channels; channel++)
        {
            var center = (channel + 0.5) * channelHeight;
            var scaleY = Math.Max(1, (channelHeight * 0.5) - 3);
            for (var column = 0; column < count; column++)
            {
                var peak = columns.GetPeak(column, channel);
                high[column] = center - (peak.Maximum * scaleY);
                low[column] = center - (peak.Minimum * scaleY);
            }

            var figure = new PathFigure { StartPoint = new Point(start, high[0]), IsClosed = true, IsFilled = true };
            figure.Segments.Add(new LineSegment { Point = new Point(positions[0], high[0]) });
            AudioWaveformOutline.Slopes(positions, high, slopes);
            AddCurve(figure, positions, high, slopes, forward: true);
            figure.Segments.Add(new LineSegment { Point = new Point(end, high[count - 1]) });
            figure.Segments.Add(new LineSegment { Point = new Point(end, low[count - 1]) });
            figure.Segments.Add(new LineSegment { Point = new Point(positions[count - 1], low[count - 1]) });
            AudioWaveformOutline.Slopes(positions, low, slopes);
            AddCurve(figure, positions, low, slopes, forward: false);
            figure.Segments.Add(new LineSegment { Point = new Point(start, low[0]) });
            _shapes.Children.Add(CreatePath(figure));
        }

        SetPosition(_fraction);
    }

    /// <summary>Adds the curve through one edge's points, forward along the top or back along the bottom.</summary>
    private static void AddCurve(PathFigure figure, double[] positions, double[] values, double[] slopes, bool forward)
    {
        var last = positions.Length - 1;
        if (last < 1)
        {
            return;
        }

        var points = new PointCollection();
        for (var step = 0; step < last; step++)
        {
            var from = forward ? step : last - step;
            var to = forward ? from + 1 : from - 1;
            var third = (positions[to] - positions[from]) / 3;
            points.Add(new Point(positions[from] + third, values[from] + (slopes[from] * third)));
            points.Add(new Point(positions[to] - third, values[to] - (slopes[to] * third)));
            points.Add(new Point(positions[to], values[to]));
        }

        figure.Segments.Add(new PolyBezierSegment { Points = points });
    }

    /// <summary>Uses the containing native control's theme-aware foreground, including high-contrast changes.</summary>
    private Binding ForegroundBinding()
    {
        return new Binding { Source = _owner, Path = new PropertyPath(nameof(Control.Foreground)) };
    }

    /// <summary>Builds one channel's path in the accent color.</summary>
    /// <param name="figure">The channel's closed outline, owned by this path alone.</param>
    /// <returns>A path owning its geometry.</returns>
    private static Path CreatePath(PathFigure figure)
    {
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var path = (Path)XamlReader.Load(ShapePathMarkup);
        path.Data = geometry;
        return path;
    }
}
