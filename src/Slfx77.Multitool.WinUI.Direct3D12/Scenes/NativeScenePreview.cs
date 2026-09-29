using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Maps;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Native camera, viewport, animation and inspection layout shared by model and level previews.</summary>
/// <remarks>This composition owns no session or presentation lifecycle. Its presenter retires the exposed controls.</remarks>
public sealed class NativeScenePreview : UserControl
{
    /// <summary>Identifies the optional prefix used for stable application-specific automation identifiers.</summary>
    public static readonly DependencyProperty AutomationPrefixProperty = DependencyProperty.Register(
        nameof(AutomationPrefix), typeof(string), typeof(NativeScenePreview),
        new PropertyMetadata("Scene.Native", OnAutomationPrefixChanged));

    /// <summary>Creates the retained native layout without opening a source or allocating a graphics device.</summary>
    public NativeScenePreview()
    {
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var commands = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ViewMode.Items.Add(SceneModeItem);
        ViewMode.Items.Add(MapModeItem);
        ViewMode.SelectedIndex = 0;
        var sourceCommands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        sourceCommands.Children.Add(ViewMode);
        sourceCommands.Children.Add(SceneSelector);
        commands.Children.Add(sourceCommands);
        Grid.SetColumn(CameraControls, 1);
        commands.Children.Add(CameraControls);
        Grid.SetColumn(RenderControls, 2);
        RenderControls.VerticalAlignment = VerticalAlignment.Top;
        commands.Children.Add(RenderControls);
        AnimationControls.Margin = new Thickness(0, 8, 0, 0);
        AnimationControls.Visibility = Visibility.Collapsed;
        InspectionControls.Margin = new Thickness(0, 8, 0, 0);
        DiagnosticControls.Margin = new Thickness(0, 0, 0, 8);
        Grid.SetRow(commands, 1);
        Grid.SetRow(View, 2);
        Grid.SetRow(Map, 2);
        Grid.SetRow(AnimationControls, 3);
        Grid.SetRow(InspectionControls, 4);
        Grid.SetRow(Map.InspectionPanel, 4);
        Map.InspectionPanel.Visibility = Visibility.Collapsed;
        Map.InspectionPanel.Margin = new Thickness(0, 8, 0, 0);
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var messages = new StackPanel();
        messages.Children.Add(MapMessage);
        messages.Children.Add(SceneSelectionMessage);
        Grid.SetRow(messages, 5);
        layout.Children.Add(DiagnosticControls);
        layout.Children.Add(commands);
        layout.Children.Add(View);
        layout.Children.Add(Map);
        layout.Children.Add(AnimationControls);
        layout.Children.Add(InspectionControls);
        layout.Children.Add(Map.InspectionPanel);
        layout.Children.Add(messages);
        Content = layout;
        ApplyAutomationPrefix();
    }

    /// <summary>The existing native viewport whose lifetime belongs to the presenter.</summary>
    public NativeSceneView View { get; } = new();

    /// <summary>The shared camera command controls bound to the presenter's input owner.</summary>
    public NativeSceneCameraControls CameraControls { get; } = new();

    /// <summary>The shared fill controls borrowing the same source and renderer as the viewport.</summary>
    public NativeSceneRenderControls RenderControls { get; } = new();

    /// <summary>The shared animation controls bound to the adopted native source.</summary>
    public NativeSceneAnimationControls AnimationControls { get; } = new();

    /// <summary>The retained shared inspection panel borrowing the view's selection and history.</summary>
    public NativeSceneInspectionControls InspectionControls { get; } = new();

    /// <summary>The retained shared warning panel for incomplete scenes, with presenter-owned binding and disposal.</summary>
    public NativeSceneDiagnosticControls DiagnosticControls { get; } = new();

    /// <summary>The persistent summary text retained for text-only constructor compatibility.</summary>
    public TextBlock InspectionText => InspectionControls.SummaryText;

    /// <summary>Optional native map/scene mode selection; the presenter supplies capability and localization.</summary>
    public ComboBox ViewMode { get; } = new() { MinWidth = 96, Visibility = Visibility.Collapsed };

    /// <summary>Selects admitted roots within one retained multi-scene document in the existing command row.</summary>
    public ComboBox SceneSelector { get; } =
        new() { MinWidth = 140, MaxWidth = 240, Visibility = Visibility.Collapsed };

    /// <summary>The retained native map borrowing copied geometry and the current scene's inspection domain.</summary>
    public MapPreviewControl Map { get; } = new() { Visibility = Visibility.Collapsed };

    /// <summary>Gets the ordinary 3D mode item without using its localized caption as an identifier.</summary>
    internal ComboBoxItem SceneModeItem { get; } = new();

    /// <summary>Gets the optional derived-map mode item without using its caption as an identifier.</summary>
    internal ComboBoxItem MapModeItem { get; } = new();

    /// <summary>Gets the retained workflow diagnostic for a map that exceeds its fidelity or size limits.</summary>
    internal TextBlock MapMessage { get; } =
        new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    /// <summary>Reports a failed scene choice without discarding the document or its available choices.</summary>
    internal TextBlock SceneSelectionMessage { get; } =
        new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    /// <summary>The prefix before .Viewport, .Camera, .Render, .Animation and .Inspection; source state is unaffected.</summary>
    public string AutomationPrefix
    {
        get => (string)GetValue(AutomationPrefixProperty);
        set => SetValue(AutomationPrefixProperty, value);
    }

    /// <summary>Switches retained native controls without replacing the scene, map or their owners.</summary>
    /// <param name="showMap">True presents the map and its inspector; false presents the existing scene controls.</param>
    /// <param name="hasAnimation">Whether this adopted scene has implemented animation controls.</param>
    internal void SetMapMode(bool showMap, bool hasAnimation)
    {
        View.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        CameraControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        RenderControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        AnimationControls.Visibility = !showMap && hasAnimation ? Visibility.Visible : Visibility.Collapsed;
        InspectionControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        Map.Visibility = showMap ? Visibility.Visible : Visibility.Collapsed;
        Map.InspectionPanel.Visibility = Map.Visibility;
    }

    /// <summary>Updates only automation identities when the host assigns its workflow prefix.</summary>
    /// <param name="sender">The exact composition control.</param>
    /// <param name="args">The committed dependency-property change.</param>
    private static void OnAutomationPrefixChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((NativeScenePreview)sender).ApplyAutomationPrefix();
    }

    /// <summary>Applies stable distinct identifiers to the four retained native controls.</summary>
    private void ApplyAutomationPrefix()
    {
        var prefix = AutomationPrefix;
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        AutomationProperties.SetAutomationId(View, prefix + ".Viewport");
        AutomationProperties.SetAutomationId(CameraControls, prefix + ".Camera");
        AutomationProperties.SetAutomationId(RenderControls, prefix + ".Render");
        AutomationProperties.SetAutomationId(AnimationControls, prefix + ".Animation");
        AutomationProperties.SetAutomationId(InspectionControls, prefix + ".InspectionControls");
        AutomationProperties.SetAutomationId(InspectionText, prefix + ".Inspection");
        AutomationProperties.SetAutomationId(ViewMode, prefix + ".ViewMode");
        AutomationProperties.SetAutomationId(SceneSelector, prefix + ".SceneSelector");
        AutomationProperties.SetAutomationId(SceneSelectionMessage, prefix + ".SceneSelectionMessage");
        AutomationProperties.SetAutomationId(SceneModeItem, prefix + ".ViewMode.Scene");
        AutomationProperties.SetAutomationId(MapModeItem, prefix + ".ViewMode.Map");
        AutomationProperties.SetAutomationId(Map, prefix + ".Map");
        AutomationProperties.SetAutomationId(MapMessage, prefix + ".MapMessage");
    }
}
