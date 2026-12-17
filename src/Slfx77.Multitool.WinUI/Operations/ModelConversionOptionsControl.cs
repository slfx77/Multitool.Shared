// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Native shared writer, scale and overwrite options with a slot for application-owned source interpretation.</summary>
/// <remarks>
///     The existing window owns localization. Changing language never rebuilds controls or resets values.
///     No source, job, external executable or persisted setting is created by this control.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class ModelConversionOptionsControl : UserControl
{
    /// <summary>Hosts application content without adding an application dependency to Shared.</summary>
    public static readonly DependencyProperty WorkflowOptionsProperty = DependencyProperty.Register(
        nameof(WorkflowOptions), typeof(object), typeof(ModelConversionOptionsControl),
        new PropertyMetadata(null, OnWorkflowOptionsChanged));

    private readonly ComboBox _format = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _overwrite = new() { MinWidth = 0 };

    private readonly NumberBox _scale = new()
    {
        MinWidth = 0, Value = 1, Minimum = double.Epsilon,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
    };

    private readonly ContentControl _workflow = new()
        { MinWidth = 0, HorizontalContentAlignment = HorizontalAlignment.Stretch };

    private bool _initialized;

    /// <summary>Creates retained native controls with the application's inherited styles and spacing.</summary>
    public ModelConversionOptionsControl()
    {
        var panel = new StackPanel { Spacing = 8, MinWidth = 0 };
        panel.Children.Add(_format);
        panel.Children.Add(_scale);
        panel.Children.Add(_overwrite);
        panel.Children.Add(_workflow);
        Content = panel;
    }

    /// <summary>The optional native content for source-unit declarations or other game-specific read options.</summary>
    public object? WorkflowOptions
    {
        get => GetValue(WorkflowOptionsProperty);
        set => SetValue(WorkflowOptionsProperty, value);
    }

    /// <summary>Lists only executable writer registrations and binds live common captions once.</summary>
    /// <param name="writers">The application's actual Shared writer registry; discovery does not launch tools.</param>
    /// <param name="localization">The existing window language owner.</param>
    /// <param name="automationPrefix">The stable ID prefix for this workflow instance.</param>
    /// <exception cref="InvalidOperationException">The control was already initialized or no writers are registered.</exception>
    public void Initialize(ModelWriterRegistry writers, LocalizationController localization,
        string automationPrefix = "ModelConversion")
    {
        ArgumentNullException.ThrowIfNull(writers);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_initialized)
        {
            throw new InvalidOperationException("Model conversion options are already initialized.");
        }

        if (writers.Writers.Count == 0)
        {
            throw new InvalidOperationException("Model conversion requires a registered writer.");
        }

        foreach (var writer in writers.Writers)
        {
            _format.Items.Add(new ComboBoxItem { Content = writer.Format.ToUpperInvariant(), Tag = writer.Format });
        }

        _format.SelectedIndex = 0;
        Bind(_format, ComboBox.HeaderProperty, "ModelConversion.Format", localization);
        Bind(_scale, NumberBox.HeaderProperty, "ModelConversion.Scale", localization);
        Bind(_scale, ToolTipService.ToolTipProperty, "ModelConversion.ScaleHelp", localization);
        Bind(_overwrite, ContentControl.ContentProperty, "ModelConversion.Overwrite", localization);
        Bind(_format, AutomationProperties.NameProperty, "ModelConversion.Format", localization);
        Bind(_scale, AutomationProperties.NameProperty, "ModelConversion.Scale", localization);
        AutomationProperties.SetAutomationId(_format, automationPrefix + ".Format");
        AutomationProperties.SetAutomationId(_scale, automationPrefix + ".Scale");
        AutomationProperties.SetAutomationId(_overwrite, automationPrefix + ".Overwrite");
        _initialized = true;
    }

    /// <summary>Copies current native choices into the same immutable options used by CLI conversion.</summary>
    /// <returns>A request-independent snapshot, unaffected by later language or selection changes.</returns>
    /// <exception cref="InvalidOperationException">Initialization or writer selection has not completed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not finite and positive.</exception>
    public ModelConvertOptions CaptureOptions()
    {
        if (!_initialized || _format.SelectedItem is not ComboBoxItem { Tag: string format })
        {
            throw new InvalidOperationException("Select a registered model writer before conversion.");
        }

        return new ModelConvertOptions(format, _scale.Value, _overwrite.IsChecked == true);
    }

    /// <summary>Updates only the native content slot; common options and their values remain mounted.</summary>
    private static void OnWorkflowOptionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((ModelConversionOptionsControl)sender)._workflow.Content = args.NewValue;
    }

    /// <summary>Renders common resources through the owning window without capturing a second language owner.</summary>
    private static void Bind(DependencyObject target, DependencyProperty property, string key,
        LocalizationController localization)
    {
        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }
}
