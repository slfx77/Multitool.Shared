// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The bar under a map with a route: Play, the speed, the stop before and after, the place between them and its distance.</summary>
/// <remarks>The bar moves its own <see cref="Value" /> while it plays. The application draws the place and answers the two stop commands.</remarks>
public sealed partial class TravelBar : UserControl
{
    private static readonly double[] Speeds = [.5, 1, 2, 4];
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(170);

    private readonly LocalizationController _localization;
    private readonly Button _play = new() { MinWidth = 64 };
    private readonly Button _previous = new();
    private readonly Button _next = new();
    private readonly ComboBox _speed = new() { Width = 72 };
    private readonly Slider _slider = new() { MinWidth = 70, VerticalAlignment = VerticalAlignment.Center, IsThumbToolTipEnabled = false };
    private readonly TextBlock _value = new() { MinWidth = 75, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private DispatcherQueueTimer? _timer;
    private bool? _playing;

    /// <summary>Creates a bar at the start of a route without length.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public TravelBar(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        var speed = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };
        localization.BindShared(speed, TextBlock.TextProperty, "Travel.Speed");
        localization.BindShared(_speed, AutomationProperties.NameProperty, "Travel.Speed");
        foreach (double step in Speeds)
        {
            var item = new ComboBoxItem();
            localization.BindChoice(item, _ => step.ToString("0.#", localization.Language.Culture) + "×");
            _speed.Items.Add(item);
        }
        _speed.SelectedIndex = 1;
        _speed.SelectionChanged += (_, _) =>
        {
            if (_timer is not null)
            {
                _timer.Interval = Pace / Speeds[_speed.SelectedIndex];
            }
        };
        localization.BindShared(_previous, ContentControl.ContentProperty, "Travel.Previous");
        localization.BindShared(_next, ContentControl.ContentProperty, "Travel.Next");
        localization.BindShared(_slider, AutomationProperties.NameProperty, "Travel.Distance");
        _play.Click += (_, _) =>
        {
            if (IsPlaying)
            {
                Stop();
            }
            else
            {
                Play();
            }
        };
        _previous.Click += (_, _) => Go(forward: false);
        _next.Click += (_, _) => Go(forward: true);
        _slider.ValueChanged += (_, _) =>
        {
            Refresh();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        };
        foreach (var (control, id) in new (FrameworkElement, string)[]
                 { (_play, "Play"), (_speed, "Speed"), (_previous, "Previous"), (_slider, "Distance"), (_next, "Next"), (_value, "Place") })
        {
            AutomationProperties.SetAutomationId(control, automationPrefix + "." + id);
        }
        var row = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap - 1) };
        FrameworkElement[] cells = [_play, speed, _speed, _previous, _slider, _next, _value];
        for (int column = 0; column < cells.Length; column++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = cells[column] == _slider ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(cells[column], column);
            row.Children.Add(cells[column]);
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        IsTabStop = false;
        Content = row;
        localization.Bind(_value, TextBlock.TextProperty, _ => Format(Value));
        Unloaded += (_, _) => Stop();
        Refresh();
    }

    /// <summary>The whole distance.</summary>
    public double Maximum
    {
        get => _slider.Maximum;
        set
        {
            _slider.Maximum = value;
            Refresh();
        }
    }

    /// <summary>The smallest step, which is also the distance of one step while playing.</summary>
    public double Step
    {
        get => _slider.StepFrequency;
        set => (_slider.StepFrequency, _slider.SmallChange, _slider.LargeChange) = (value, value, value * 10);
    }

    /// <summary>The distance reached. Setting it raises <see cref="ValueChanged" /> when it changes.</summary>
    public double Value
    {
        get => _slider.Value;
        set => _slider.Value = value;
    }

    /// <summary>Writes a distance, for example "340 miles".</summary>
    public Func<double, string> Format
    {
        get;
        set
        {
            field = value;
            Refresh();
        }
    } = distance => distance.ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>Whether the route has stops to go to.</summary>
    public bool HasStops
    {
        get => _next.Visibility == Visibility.Visible;
        set => _previous.Visibility = _next.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Whether the place moves by itself.</summary>
    public bool IsPlaying => _timer?.IsRunning == true;

    /// <summary>Raised after the distance changed, by a person, the application or while playing.</summary>
    public event EventHandler? ValueChanged;

    /// <summary>Raised for the next stop (true) or the one before (false). The application sets <see cref="Value" />.</summary>
    public event EventHandler<bool>? StopRequested;

    /// <summary>Stops moving.</summary>
    public void Stop()
    {
        _timer?.Stop();
        Refresh();
    }

    private void Play()
    {
        if (Value >= Maximum)
        {
            Value = 0;
        }
        if (_timer is null)
        {
            _timer = DispatcherQueue.CreateTimer();
            _timer.Tick += (_, _) =>
            {
                Value = Math.Min(Maximum, Value + Step);
                if (Value >= Maximum)
                {
                    Stop();
                }
            };
        }
        _timer.Interval = Pace / Speeds[_speed.SelectedIndex];
        _timer.Start();
        Refresh();
    }

    private void Go(bool forward)
    {
        Stop();
        StopRequested?.Invoke(this, forward);
    }

    private void Refresh()
    {
        if (_playing != IsPlaying)
        {
            _playing = IsPlaying;
            _localization.BindShared(_play, ContentControl.ContentProperty, IsPlaying ? "Playback.Pause" : "Playback.Play");
        }
        _play.IsEnabled = Maximum > 0;
        _previous.IsEnabled = Value > 0;
        _next.IsEnabled = Value < Maximum;
        _value.Text = Format(Value);
    }
}
