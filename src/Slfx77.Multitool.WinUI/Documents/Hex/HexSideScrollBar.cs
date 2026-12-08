// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The Hex-mode slider under the columns: shown only while the pane is narrower than the offset, hex and ASCII
///     columns, its value is how far they are moved to the left.
/// </summary>
/// <remarks>
///     <para>
///         The owner's choice for a narrow pane (BMT review update 141, "Scroll sideways"): both columns keep their
///         full width, and a scroll bar appears under them while the pane is narrower. It is a horizontal Slider, as
///         the row scroll bar beside the rows is a vertical one (<see cref="HexScrollBar" />, BMT's VirtualScrollBar),
///         so the two look alike and both take the keyboard: the arrow keys step <see cref="HexSideScroll.LineStep" />,
///         Page Up and Page Down one pane, Home and End to either edge (the view leaves those keys to a focused
///         slider). Its value is in pixels, from zero through the columns' overflow, with no thumb tooltip. With
///         nothing to scroll it is collapsed, so a wide pane looks as it did before.
///     </para>
///     <para>
///         <see cref="SetRange" /> and <see cref="SetValue(double)" /> follow the columns and raise nothing; only the
///         user's moves raise <see cref="ScrollRequested" />. Every member may be called before
///         <see cref="Initialize" />. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexSideScrollBar : UserControl
{
    /// <summary>The space at each end, so the track lines up with the columns' 4 px padding.</summary>
    private const double EndInset = 4;

    private readonly Slider _slider = new()
    {
        Orientation = Orientation.Horizontal,
        IsThumbToolTipEnabled = false,
        Minimum = 0,
        Maximum = 0,
        StepFrequency = 1,
        SmallChange = HexSideScroll.LineStep,
        LargeChange = HexSideScroll.LineStep,
        SnapsTo = SliderSnapsTo.StepValues,
        TickPlacement = TickPlacement.None,
        Margin = new Thickness(EndInset, 0, EndInset, 0)
    };

    private bool _initialized;
    private double _maximum;
    private double _offset;
    private bool _setting;

    /// <summary>Builds the collapsed slider with nothing to scroll; it is named by <see cref="Initialize" />.</summary>
    public HexSideScrollBar()
    {
        Content = _slider;
        IsTabStop = false;
        Visibility = Visibility.Collapsed;
        _slider.ValueChanged += OnValueChanged;
    }

    /// <summary>Raised when the user moved the slider, with the offset it asks for.</summary>
    public event EventHandler<double>? ScrollRequested;

    /// <summary>Names the slider under the host's prefix, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The slider was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_initialized)
        {
            throw new InvalidOperationException("The sideways scroll bar is already initialized.");
        }

        _initialized = true;
        HexViewStrings.Identify(localization, _slider, automationPrefix, "SideScroll", "HexView.SideScrollPosition",
            false);
    }

    /// <summary>
    ///     Shows the slider while the columns overflow and sets its range and page step, without raising
    ///     <see cref="ScrollRequested" />.
    /// </summary>
    /// <param name="maximumOffset">
    ///     How far the columns can move (<see cref="HexColumnsViewport.MaximumOffset" />).
    /// </param>
    /// <param name="viewportWidth">The pane's width, the slider's Page Up and Page Down step.</param>
    public void SetRange(double maximumOffset, double viewportWidth)
    {
        _maximum = double.IsFinite(maximumOffset) ? Math.Max(0, maximumOffset) : 0;
        _offset = HexSideScroll.Clamp(_offset, _maximum);
        _setting = true;
        try
        {
            _slider.Maximum = _maximum;
            _slider.LargeChange = HexSideScroll.PageStep(viewportWidth);
        }
        finally
        {
            _setting = false;
        }

        Visibility = _maximum > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Moves the thumb to the columns' offset, without raising <see cref="ScrollRequested" />.</summary>
    /// <param name="offset">The offset; kept within the range <see cref="SetRange" /> set.</param>
    public void SetValue(double offset)
    {
        _offset = HexSideScroll.Clamp(offset, _maximum);
        _setting = true;
        try
        {
            _slider.Value = _offset;
        }
        finally
        {
            _setting = false;
        }
    }

    /// <summary>Turns a move of the user's into the offset it asks for; the view's own moves are ignored.</summary>
    private void OnValueChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_setting)
        {
            return;
        }

        var offset = HexSideScroll.Clamp(args.NewValue, _maximum);
        if (offset.Equals(_offset))
        {
            return;
        }

        _offset = offset;
        ScrollRequested?.Invoke(this, offset);
    }
}
