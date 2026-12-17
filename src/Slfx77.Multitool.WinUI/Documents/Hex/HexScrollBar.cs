// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The Hex-mode scroll bar beside the rows: a reversed vertical slider whose value is the top row, so the first row
///     is at the top, over any row count a long holds.
/// </summary>
/// <remarks>
///     <para>
///         Ported from BMT Raw View's VirtualScrollBar (HexViewerControl.xaml and VirtualScrollBar_ValueChanged): a
///         vertical Slider, direction reversed, steps of one row, no thumb tooltip, at least 20 px wide with 4 px
///         before it. The rows themselves are never built for the whole source; the view reads and draws only the
///         visible rows for the top row the slider asks for. <see cref="HexScrollRange" /> converts between long rows
///         and the slider's double values, and Page Up and Page Down on the focused slider step one screen, as the
///         view's own keys do. With every row in view the slider is disabled.
///     </para>
///     <para>
///         <see cref="SetRange" /> and <see cref="SetValue(long)" /> follow the view and raise nothing; only the
///         user's moves raise <see cref="ScrollRequested" />. Every member may be called before
///         <see cref="Initialize" />. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexScrollBar : UserControl
{
    private readonly RangeBase _slider;

    private bool _initialized;
    private long _maxTopRow;
    private long _row;
    private bool _setting;

    /// <summary>Builds the slider with no rows to scroll; it is named by <see cref="Initialize" />.</summary>
    public HexScrollBar(bool document = false)
    {
        // The full document scrolls with the platform's own scroll bar, like the lists beside it.
        _slider = document
            ? new ScrollBar { Orientation = Orientation.Vertical, IndicatorMode = ScrollingIndicatorMode.MouseIndicator }
            : new Slider
            {
                Orientation = Orientation.Vertical,
                IsDirectionReversed = true,
                IsThumbToolTipEnabled = false,
                StepFrequency = 1,
                SnapsTo = SliderSnapsTo.StepValues,
                TickPlacement = TickPlacement.None,
                MinWidth = 20,
                Margin = new Thickness(4, 0, 0, 0)
            };
        _slider.Minimum = _slider.Maximum = 0;
        _slider.SmallChange = 1;
        _slider.LargeChange = HexNavigator.DefaultVisibleRows;
        _slider.IsEnabled = false;
        Content = _slider;
        IsTabStop = false;
        _slider.ValueChanged += OnValueChanged;
    }

    /// <summary>Raised when the user moved the slider, with the top row it asks for.</summary>
    public event EventHandler<long>? ScrollRequested;

    /// <summary>Names the slider under the host's prefix, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The scroll bar was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_initialized)
        {
            throw new InvalidOperationException("The hex scroll bar is already initialized.");
        }

        _initialized = true;
        HexViewStrings.Identify(localization, _slider, automationPrefix, "Scroll", "HexView.ScrollPosition", false);
    }

    /// <summary>
    ///     Sets the rows the slider covers and its page step, without raising <see cref="ScrollRequested" />.
    /// </summary>
    /// <param name="maxTopRow">The last top row: the total rows minus the visible rows, zero or more.</param>
    /// <param name="visibleRows">The rows the hex area shows, the slider's Page Up and Page Down step.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last top row is negative.</exception>
    public void SetRange(long maxTopRow, int visibleRows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxTopRow);
        _maxTopRow = maxTopRow;
        _row = Math.Min(_row, maxTopRow);
        _setting = true;
        try
        {
            _slider.Maximum = HexScrollRange.Maximum(maxTopRow);
            _slider.LargeChange = HexScrollRange.PageStep(visibleRows);
            if (_slider is ScrollBar bar)
            {
                bar.ViewportSize = bar.LargeChange;
            }

            _slider.IsEnabled = maxTopRow > 0;
        }
        finally
        {
            _setting = false;
        }
    }

    /// <summary>Moves the thumb to the view's top row, without raising <see cref="ScrollRequested" />.</summary>
    /// <param name="topRow">The top row; kept within the range <see cref="SetRange" /> set.</param>
    public void SetValue(long topRow)
    {
        _row = Math.Clamp(topRow, 0, _maxTopRow);
        _setting = true;
        try
        {
            _slider.Value = HexScrollRange.ValueFor(_row, _maxTopRow);
        }
        finally
        {
            _setting = false;
        }
    }

    /// <summary>Turns a move of the user's into the top row it asks for; the view's own moves are ignored.</summary>
    private void OnValueChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_setting)
        {
            return;
        }

        var row = HexScrollRange.RowFor(args.NewValue, _maxTopRow);
        if (row == _row)
        {
            return;
        }

        _row = row;
        ScrollRequested?.Invoke(this, row);
    }
}
