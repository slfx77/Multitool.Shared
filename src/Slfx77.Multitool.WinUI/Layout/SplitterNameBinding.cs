using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Data;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Maintains one actual splitter binding while preserving application names and style overrides.</summary>
/// <remarks>Owned only by its styled target. All calls occur on that target's UI thread.</remarks>
internal sealed class SplitterNameBinding : IDisposable
{
    private const string ToolkitDefaultName =
        "ms-resource://CommunityToolkit.WinUI.Controls.Sizers/CommunityToolkit.WinUI.Controls.Sizers/Resources/WCT_SizerBase_AutomationName";
    private readonly FrameworkElement _target;
    private Binding? _binding;
    private readonly long _nameCallback;
    private readonly long _styleCallback;
    private readonly long _textCallback;
    private bool _updating;
    private bool _disposed;

    /// <summary>Observes only the retained target and installs its default when no application override exists.</summary>
    /// <param name="target">The actual splitter, with its existing shared localized text and optional window owner.</param>
    internal SplitterNameBinding(FrameworkElement target)
    {
        _target = target;
        _nameCallback = target.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, OnPropertyChanged);
        _styleCallback = target.RegisterPropertyChangedCallback(FrameworkElement.StyleProperty, OnPropertyChanged);
        _textCallback = target.RegisterPropertyChangedCallback(SplitterPresentation.LocalizedNameProperty, OnPropertyChanged);
        target.Loaded += OnLoaded;
        try { Refresh(); }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Retires all target-local observers and removes only the binding installed by this helper.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _target.Loaded -= OnLoaded;
        _target.UnregisterPropertyChangedCallback(AutomationProperties.NameProperty, _nameCallback);
        _target.UnregisterPropertyChangedCallback(FrameworkElement.StyleProperty, _styleCallback);
        _target.UnregisterPropertyChangedCallback(SplitterPresentation.LocalizedNameProperty, _textCallback);
        if (OwnsCurrentBinding()) _target.ClearValue(AutomationProperties.NameProperty);
    }

    /// <summary>Checks whether the actual native binding still belongs to this default-name helper.</summary>
    /// <returns>False after any application assignment or replacement binding, including an equal-value assignment.</returns>
    private bool OwnsCurrentBinding() =>
        _binding is not null &&
        ReferenceEquals(_target.GetBindingExpression(AutomationProperties.NameProperty)?.ParentBinding, _binding);

    /// <summary>Reconciles native property ownership without replacing application values or bindings.</summary>
    /// <remarks>
    /// The existing localized-text callback replaces only this helper's scalar-source binding when
    /// its text changes. No custom property path is required. Reentrant native callbacks are ignored.
    /// </remarks>
    private void Refresh()
    {
        if (_disposed || _updating) return;
        _updating = true;
        try
        {
            var owned = OwnsCurrentBinding();
            if (HasStyleName(_target.Style))
            {
                if (owned) _target.ClearValue(AutomationProperties.NameProperty);
                return;
            }
            if (!owned && _target.ReadLocalValue(AutomationProperties.NameProperty) != DependencyProperty.UnsetValue) return;
            var text = SplitterPresentation.GetLocalizedName(_target);
            if (owned && string.Equals(_binding!.Source as string, text, StringComparison.Ordinal)) return;
            var previous = _binding;
            _binding = new Binding { Source = text, Mode = BindingMode.OneWay };
            try { _target.SetBinding(AutomationProperties.NameProperty, _binding); }
            catch
            {
                if (!OwnsCurrentBinding()) _binding = previous;
                throw;
            }
        }
        finally { _updating = false; }
    }

    /// <summary>Finds the nearest explicit name setter, preserving application style values above the Toolkit URI.</summary>
    /// <param name="style">The target's currently applied explicit style and its finite BasedOn chain.</param>
    /// <returns>True for any nearest name setter except the exact unresolved Toolkit default.</returns>
    private static bool HasStyleName(Style? style)
    {
        for (var current = style; current is not null; current = current.BasedOn)
            for (var index = current.Setters.Count - 1; index >= 0; index--)
                if (current.Setters[index] is Setter setter && setter.Property == AutomationProperties.NameProperty)
                    return setter.Value is not string text || !string.Equals(text, ToolkitDefaultName, StringComparison.Ordinal);
        return false;
    }

    /// <summary>Rechecks ownership after an actual name, style or localized-default change.</summary>
    /// <param name="sender">The retained target.</param><param name="property">The observed dependency property.</param>
    private void OnPropertyChanged(DependencyObject sender, DependencyProperty property) => Refresh();

    /// <summary>Rechecks the final applied style after native initialization without recreating any control.</summary>
    /// <param name="sender">The retained target.</param><param name="args">Its native loading notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args) => Refresh();
}
