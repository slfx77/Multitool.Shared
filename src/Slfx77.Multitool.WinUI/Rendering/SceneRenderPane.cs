// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     A pane beside a 3D preview with three headed sections: Capture, Camera and Output. It holds the commands a
///     picture-first preview no longer shows above its picture.
/// </summary>
/// <remarks>
///     <para>
///         The host supplies each section's content, typically the Save image command and the camera commands it
///         detached from its preview, and its own export settings as Output. A section with no content is collapsed
///         with its heading, so a pane given nothing shows nothing; so is a section whose content is itself collapsed,
///         as a preview's camera commands are while it shows its map, which the pane follows while it is loaded. While
///         <see cref="UnavailableReason" /> is set, the Capture section shows that text in place of
///         <see cref="Capture" />, which stays in the pane, hidden; the other sections are unaffected.
///     </para>
///     <para>
///         The pane creates no command, opens no source and names no renderer, so any application can host it beside
///         its own viewer. The three headings are shared catalog texts (<c>SceneRender.Section.Capture</c>,
///         <c>SceneRender.Section.Camera</c>, <c>SceneRender.Section.Output</c>): they show in the current UI language
///         at once and follow the window's language owner once the pane is loaded under one. The reason is the host's
///         own, already translated text. Assign <see cref="Capture" />, <see cref="Camera" /> and
///         <see cref="Output" /> instead of this control's Content. Use on the owning UI thread; the pane owns no
///         resource and needs no disposal.
///     </para>
/// </remarks>
public sealed class SceneRenderPane : UserControl
{
    /// <summary>Identifies <see cref="Capture" />.</summary>
    public static readonly DependencyProperty CaptureProperty = DependencyProperty.Register(
        nameof(Capture), typeof(UIElement), typeof(SceneRenderPane), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies <see cref="Camera" />.</summary>
    public static readonly DependencyProperty CameraProperty = DependencyProperty.Register(
        nameof(Camera), typeof(UIElement), typeof(SceneRenderPane), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies <see cref="Output" />.</summary>
    public static readonly DependencyProperty OutputProperty = DependencyProperty.Register(
        nameof(Output), typeof(UIElement), typeof(SceneRenderPane), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies <see cref="UnavailableReason" />.</summary>
    public static readonly DependencyProperty UnavailableReasonProperty = DependencyProperty.Register(
        nameof(UnavailableReason), typeof(string), typeof(SceneRenderPane),
        new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies <see cref="AutomationPrefix" />.</summary>
    public static readonly DependencyProperty AutomationPrefixProperty = DependencyProperty.Register(
        nameof(AutomationPrefix), typeof(string), typeof(SceneRenderPane),
        new PropertyMetadata("SceneRender", OnAutomationPrefixChanged));

    private readonly ContentPresenter _camera = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _cameraHeading = new();
    private readonly StackPanel _cameraSection = new() { Spacing = 8 };
    private readonly ContentPresenter _capture = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _captureHeading = new();
    private readonly StackPanel _captureSection = new() { Spacing = 8 };
    private readonly ContentPresenter _output = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _outputHeading = new();
    private readonly StackPanel _outputSection = new() { Spacing = 8 };
    private readonly TextBlock _unavailable = new() { TextWrapping = TextWrapping.Wrap };
    private readonly List<(UIElement Element, long Token)> _watched = [];
    private bool _loaded;

    /// <summary>Creates an empty pane: three collapsed sections and no content.</summary>
    public SceneRenderPane()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        var layout = new StackPanel { Spacing = 16 };
        layout.Children.Add(Section(_captureSection, _captureHeading, "SceneRender.Section.Capture", _unavailable,
            _capture));
        layout.Children.Add(Section(_cameraSection, _cameraHeading, "SceneRender.Section.Camera", _camera));
        layout.Children.Add(Section(_outputSection, _outputHeading, "SceneRender.Section.Output", _output));
        Content = layout;
        ApplyAutomationPrefix();
        Apply();
    }

    /// <summary>
    ///     Gets or sets the Capture section's content, typically the preview's detached Save image command; null
    ///     collapses the section unless a reason is shown.
    /// </summary>
    /// <remarks>An element that already has a parent cannot be assigned; detach it from its former place first.</remarks>
    public UIElement? Capture
    {
        get => (UIElement?)GetValue(CaptureProperty);
        set => SetValue(CaptureProperty, value);
    }

    /// <summary>
    ///     Gets or sets the Camera section's content, typically the preview's detached camera commands; null collapses
    ///     the section.
    /// </summary>
    /// <remarks>An element that already has a parent cannot be assigned; detach it from its former place first.</remarks>
    public UIElement? Camera
    {
        get => (UIElement?)GetValue(CameraProperty);
        set => SetValue(CameraProperty, value);
    }

    /// <summary>
    ///     Gets or sets the Output section's content, the host's own export or output settings; null collapses the
    ///     section.
    /// </summary>
    /// <remarks>An element that already has a parent cannot be assigned; detach it from its former place first.</remarks>
    public UIElement? Output
    {
        get => (UIElement?)GetValue(OutputProperty);
        set => SetValue(OutputProperty, value);
    }

    /// <summary>
    ///     Gets or sets why capture is unavailable for what the preview shows, in the display language; null or blank
    ///     while capture is available.
    /// </summary>
    /// <remarks>
    ///     While set, the Capture section shows this text in place of <see cref="Capture" />. The host owns the text and
    ///     its translation; it may bind this property through its window's language owner.
    /// </remarks>
    public string? UnavailableReason
    {
        get => (string?)GetValue(UnavailableReasonProperty);
        set => SetValue(UnavailableReasonProperty, value);
    }

    /// <summary>
    ///     Gets or sets the prefix before .Pane (with .Capture, .Camera and .Output, each with .Heading) and
    ///     .Unavailable; "SceneRender" by default.
    /// </summary>
    /// <remarks>A window that hosts more than one pane gives each its own prefix.</remarks>
    /// <exception cref="ArgumentException">The prefix is null or blank.</exception>
    public string AutomationPrefix
    {
        get => (string)GetValue(AutomationPrefixProperty);
        set => SetValue(AutomationPrefixProperty, value);
    }

    /// <summary>Fills one section: its heading, bound to the shared catalog, and the elements below it.</summary>
    /// <param name="section">The section's panel.</param>
    /// <param name="heading">The section's heading.</param>
    /// <param name="key">The heading's shared resource key.</param>
    /// <param name="body">The elements below the heading, in order.</param>
    /// <returns>The same panel.</returns>
    private static StackPanel Section(StackPanel section, TextBlock heading, string key, params UIElement[] body)
    {
        heading.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level3);
        // The text for the current UI language shows at once and stays in a window without a language owner. It is set
        // before the binding is declared, because a later direct assignment would cancel a pending declaration.
        heading.Text = SharedStrings.Create().GetString(key);
        DisplayLocalization.BindShared(heading, TextBlock.TextProperty, key);
        section.Children.Add(heading);
        foreach (var element in body)
        {
            section.Children.Add(element);
        }

        return section;
    }

    /// <summary>Shows the sections again after the host changed a section's content or the reason.</summary>
    /// <param name="sender">The pane.</param>
    /// <param name="args">The committed dependency-property change.</param>
    private static void OnContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var pane = (SceneRenderPane)sender;
        pane.Watch();
        pane.Apply();
    }

    /// <summary>Updates only automation identities when the host assigns its prefix.</summary>
    /// <param name="sender">The pane.</param>
    /// <param name="args">The committed dependency-property change.</param>
    private static void OnAutomationPrefixChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((SceneRenderPane)sender).ApplyAutomationPrefix();
    }

    /// <summary>Converts a decision into a visibility.</summary>
    /// <param name="shown">Whether the element shows.</param>
    /// <returns>Visible or Collapsed.</returns>
    private static Visibility Shown(bool shown)
    {
        return shown ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Says whether a section's content is there and shown.</summary>
    /// <param name="content">The content the host assigned, or null.</param>
    /// <returns>Whether the section has something to show under its heading.</returns>
    private static bool Shows(UIElement? content)
    {
        return content is { Visibility: Visibility.Visible };
    }

    /// <summary>Follows the content's visibility from the moment the pane enters a window.</summary>
    /// <param name="sender">The pane.</param>
    /// <param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _loaded = true;
        Watch();
        Apply();
    }

    /// <summary>Stops following the content, so content that outlives the pane does not keep it alive.</summary>
    /// <param name="sender">The pane.</param>
    /// <param name="args">The native unloaded event.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _loaded = false;
        Watch();
    }

    /// <summary>Shows or collapses a section when its content is shown or collapsed by its owner.</summary>
    /// <param name="sender">The content.</param>
    /// <param name="property">Its visibility property.</param>
    private void OnContentVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        Apply();
    }

    /// <summary>
    ///     Observes the visibility of the content now assigned while the pane is loaded, and of nothing otherwise.
    /// </summary>
    private void Watch()
    {
        foreach (var (element, token) in _watched)
        {
            element.UnregisterPropertyChangedCallback(VisibilityProperty, token);
        }

        _watched.Clear();
        if (!_loaded)
        {
            return;
        }

        foreach (var element in new[] { Capture, Camera, Output })
        {
            if (element is not null)
            {
                _watched.Add((element,
                    element.RegisterPropertyChangedCallback(VisibilityProperty, OnContentVisibilityChanged)));
            }
        }
    }

    /// <summary>Places the host's content and shows each section only while it has something under its heading.</summary>
    private void Apply()
    {
        var reason = UnavailableReason;
        var sections = SceneRenderPaneSections.For(Shows(Capture), Shows(Camera), Shows(Output), reason);
        _capture.Content = Capture;
        _camera.Content = Camera;
        _output.Content = Output;
        _unavailable.Text = sections.Unavailable ? reason ?? string.Empty : string.Empty;
        _unavailable.Visibility = Shown(sections.Unavailable);
        _capture.Visibility = Shown(sections.CaptureContent);
        _captureSection.Visibility = Shown(sections.Capture);
        _cameraSection.Visibility = Shown(sections.Camera);
        _outputSection.Visibility = Shown(sections.Output);
    }

    /// <summary>Applies stable distinct identifiers to the pane, its sections, their headings and the reason.</summary>
    private void ApplyAutomationPrefix()
    {
        var prefix = AutomationPrefix;
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        var pane = prefix + ".Pane";
        AutomationProperties.SetAutomationId(this, pane);
        AutomationProperties.SetAutomationId(_captureSection, pane + ".Capture");
        AutomationProperties.SetAutomationId(_captureHeading, pane + ".Capture.Heading");
        AutomationProperties.SetAutomationId(_cameraSection, pane + ".Camera");
        AutomationProperties.SetAutomationId(_cameraHeading, pane + ".Camera.Heading");
        AutomationProperties.SetAutomationId(_outputSection, pane + ".Output");
        AutomationProperties.SetAutomationId(_outputHeading, pane + ".Output.Heading");
        AutomationProperties.SetAutomationId(_unavailable, prefix + ".Unavailable");
    }
}
