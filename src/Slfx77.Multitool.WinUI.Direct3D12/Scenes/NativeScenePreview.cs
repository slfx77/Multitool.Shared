using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Native camera, viewport, animation and inspection layout shared by model and level previews.</summary>
/// <remarks>This composition owns no session or presentation lifecycle. Its presenter retires the exposed controls.</remarks>
public sealed class NativeScenePreview : UserControl
{
    /// <summary>Identifies the optional prefix used for stable application-specific automation identifiers.</summary>
    public static readonly DependencyProperty AutomationPrefixProperty = DependencyProperty.Register(
        nameof(AutomationPrefix), typeof(string), typeof(NativeScenePreview),
        new PropertyMetadata("Scene.Native", OnAutomationPrefixChanged));

    /// <summary>Creates the retained four-row layout without opening a source or allocating a graphics device.</summary>
    public NativeScenePreview()
    {
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var commands = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        commands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        commands.Children.Add(CameraControls);
        Grid.SetColumn(RenderControls, 1);
        RenderControls.VerticalAlignment = VerticalAlignment.Top;
        commands.Children.Add(RenderControls);
        AnimationControls.Margin = new Thickness(0, 8, 0, 0);
        AnimationControls.Visibility = Visibility.Collapsed;
        InspectionControls.Margin = new Thickness(0, 8, 0, 0);
        Grid.SetRow(View, 1);
        Grid.SetRow(AnimationControls, 2);
        Grid.SetRow(InspectionControls, 3);
        layout.Children.Add(commands);
        layout.Children.Add(View);
        layout.Children.Add(AnimationControls);
        layout.Children.Add(InspectionControls);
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
    /// <summary>The persistent summary text retained for text-only constructor compatibility.</summary>
    public TextBlock InspectionText => InspectionControls.SummaryText;

    /// <summary>The prefix before .Viewport, .Camera, .Render, .Animation and .Inspection; source state is unaffected.</summary>
    public string AutomationPrefix
    {
        get => (string)GetValue(AutomationPrefixProperty);
        set => SetValue(AutomationPrefixProperty, value);
    }

    /// <summary>Updates only automation identities when the host assigns its workflow prefix.</summary>
    /// <param name="sender">The exact composition control.</param>
    /// <param name="args">The committed dependency-property change.</param>
    private static void OnAutomationPrefixChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((NativeScenePreview)sender).ApplyAutomationPrefix();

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
    }
}
