using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Presentation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks native inline and flyout layer input against one borrowed selection and live language owner.</summary>
internal sealed class LayerSelectionProbeWindow : Window, IAsyncDisposable
{
    private readonly string _receipt;
    private readonly LayerSelectionControl _inline = new();
    private readonly LayerSelectionControl _flyoutControl = new();
    private readonly LayerSelection _selection = new();
    private readonly DisplayLanguage _language = new(GalleryStrings.Create, language: "en-US");
    private readonly LocalizationController _localization;
    private readonly StackPanel _root = new() { Spacing = 16, Padding = new Thickness(24) };
    private readonly Button _anchor = new() { Content = "Open layer flyout" };
    private readonly Flyout _flyout = new();
    private int _modelChanges;
    private int _inlineActions;
    private int _flyoutActions;
    private int _checks;
    private bool _userObservedUpdate;
    private bool _flyoutOpen;
    private bool _disposed;

    /// <summary>Initializes both presentations while detached, then changes language before mounting either checklist.</summary>
    /// <param name="receipt">Fresh JSON-lines output path in an existing directory.</param>
    internal LayerSelectionProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _localization = new LocalizationController(_language);
        _selection.ReplaceOptions([
            new("primary", DocumentText.Raw("Duplicate layer"), description: DocumentText.Raw("First source")),
            new("Primary", DocumentText.Raw("Duplicate layer"), false, DocumentText.Raw("Second source"))]);
        _selection.Changed += OnModelChanged;
        _inline.UserSelectionChanged += OnInlineChanged;
        _flyoutControl.UserSelectionChanged += OnFlyoutChanged;
        _inline.Initialize(_selection, _localization, "Probe.Inline");
        _flyoutControl.Initialize(_selection, _localization, "Probe.Flyout");
        _language.SetLanguage(DisplayLanguage.PseudoLanguage);
        _flyout.Content = _flyoutControl;
        _flyout.Opened += OnFlyoutOpened;
        _flyout.Closed += OnFlyoutClosed;
        _anchor.Flyout = _flyout;
        _root.Children.Add(_inline);
        _root.Children.Add(_anchor);
        Content = _root;
        Title = "Shared native layer selection probe";
        _root.Loaded += OnLoaded;
    }

    /// <summary>Counts committed model notifications independently of actual user actions.</summary>
    private void OnModelChanged(object? sender, EventArgs args) => _modelChanges++;

    /// <summary>Records native inline callbacks and whether they ran before model synchronization completed.</summary>
    private void OnInlineChanged(object? sender, EventArgs args)
    {
        _inlineActions++;
        _userObservedUpdate |= _selection.IsUpdating;
    }

    /// <summary>Records native flyout callbacks independently of the inline presentation's synchronization.</summary>
    private void OnFlyoutChanged(object? sender, EventArgs args)
    {
        _flyoutActions++;
        _userObservedUpdate |= _selection.IsUpdating;
    }

    /// <summary>Records an actual native flyout opening for bounded asynchronous observation.</summary>
    private void OnFlyoutOpened(object? sender, object args) => _flyoutOpen = true;

    /// <summary>Records actual native flyout closure without disposing its retained content.</summary>
    private void OnFlyoutClosed(object? sender, object args) => _flyoutOpen = false;

    /// <summary>Exercises real accessibility input, retained metadata, closed-flyout localization and presentation retirement.</summary>
    /// <param name="sender">Mounted fixture root.</param><param name="args">Its first native load notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        var passed = false;
        try
        {
            await RunAsync();
            passed = true;
        }
        catch (Exception error) { Record("failure", false, error.ToString()); }
        finally
        {
            try { await DisposeAsync(); }
            catch (Exception error) { passed = false; Record("cleanup-failure", false, error.ToString()); }
            Record("completed", passed, $"checks={_checks};inlineActions={_inlineActions};flyoutActions={_flyoutActions}");
            if (!passed) Environment.ExitCode = 1;
            Close();
        }
    }

    /// <summary>Runs a bounded checklist scenario while both controls retain one authoritative selection.</summary>
    /// <returns>Completion of actual dispatcher, focus and flyout work.</returns>
    private async Task RunAsync()
    {
        var first = Find<ToggleButton>(_inline, "Layer.primary");
        var second = Find<ToggleButton>(_inline, "Layer.Primary");
        var flyFirst = Find<ToggleButton>(_flyoutControl, "Layer.primary");
        var flySecond = Find<ToggleButton>(_flyoutControl, "Layer.Primary");
        var summary = Find<TextBlock>(_inline, "Summary");
        Check("duplicate-labels-distinct-ordinal-identities", !ReferenceEquals(first, second) &&
            AutomationProperties.GetName(first) == "Duplicate layer" && AutomationProperties.GetName(second) == "Duplicate layer" &&
            first.IsChecked == true && second.IsChecked == false);
        Check("detached-pseudo-labels-before-first-flyout-open", !_flyoutOpen && !_flyoutControl.IsLoaded &&
            ((string)Find<Button>(_inline, "All").Content).StartsWith('[') &&
            ((string)Find<Button>(_flyoutControl, "All").Content).StartsWith('[') &&
            summary.Text.StartsWith('['));
        Check("initial-binding-without-user-or-model-echo", _modelChanges == 0 && NoUserActions());
        Toggle(first);
        Check("native-row-commits-once-after-update", _inlineActions == 1 && _flyoutActions == 0 &&
            _modelChanges == 1 && !_selection.IsSelected("primary") && flyFirst.IsChecked == false && !_userObservedUpdate);
        _selection.SelectAll(true);
        Check("programmatic-bulk-only-synchronizes", _modelChanges == 2 && _inlineActions == 1 && _flyoutActions == 0 &&
            first.IsChecked == true && second.IsChecked == true && flySecond.IsChecked == true);
        await InvokeAsync(Find<Button>(_inline, "None"));
        Check("native-none-commits-once", _inlineActions == 2 && _flyoutActions == 0 && _modelChanges == 3 &&
            _selection.SelectedCount == 0 && !_userObservedUpdate);
        await InvokeAsync(Find<Button>(_inline, "None"));
        Check("native-bulk-no-op-without-action", _inlineActions == 2 && _modelChanges == 3);
        await InvokeAsync(Find<Button>(_inline, "All"));
        Check("native-all-commits-once", _inlineActions == 3 && _modelChanges == 4 && _selection.SelectedCount == 2 && !_userObservedUpdate);
        Check("native-focus-admitted", first.Focus(FocusState.Programmatic));
        await WaitAsync(() => ReferenceEquals(FocusManager.GetFocusedElement(_root.XamlRoot), first), "Inline row focus");
        _selection.ReplaceOptions([
            new("primary", DocumentText.Raw("Updated layer"), false, DocumentText.Resource("Gallery.AudioGroups.GroupSummary", 7)),
            new("Primary", DocumentText.Raw("Duplicate layer"), false, DocumentText.Raw("Second source"))], retainSelection: true);
        Check("programmatic-replacement-retains-rows-focus-and-decisions", ReferenceEquals(first, Find<ToggleButton>(_inline, "Layer.primary")) &&
            ReferenceEquals(flyFirst, Find<ToggleButton>(_flyoutControl, "Layer.primary")) &&
            ReferenceEquals(FocusManager.GetFocusedElement(_root.XamlRoot), first) && _selection.SelectedCount == 2 &&
            _modelChanges == 5 && _inlineActions == 3 && _flyoutActions == 0);
        Check("metadata-updates-visible-accessible-and-tooltip", AutomationProperties.GetName(first) == "Updated layer" &&
            AutomationProperties.GetHelpText(first).Contains("7 generated audio entries", StringComparison.Ordinal) &&
            ((string)ToolTipService.GetToolTip(first)).Contains("7 generated audio entries", StringComparison.Ordinal) &&
            ((TextBlock)((Grid)first.Content).Children[0]).Text == "Updated layer");
        _language.SetLanguage("en-US");
        _inline.Initialize(_selection, _localization, "Probe.Inline");
        Check("language-and-reinitialize-retain-focus-state", ReferenceEquals(first, Find<ToggleButton>(_inline, "Layer.primary")) &&
            ReferenceEquals(FocusManager.GetFocusedElement(_root.XamlRoot), first) && _selection.SelectedCount == 2 &&
            AutomationProperties.GetHelpText(first) == "7 generated audio entries" && _modelChanges == 5 && _inlineActions == 3);
        _inline.ShowSummary = false;
        _inline.ShowBulkActions = false;
        Check("optional-summary-and-actions-hide-without-selection", summary.Visibility == Visibility.Collapsed &&
            ((FrameworkElement)VisualTreeHelper.GetParent(Find<Button>(_inline, "All"))).Visibility == Visibility.Collapsed &&
            _selection.SelectedCount == 2 && _modelChanges == 5);
        _inline.ShowSummary = true;
        _inline.ShowBulkActions = true;
        _language.SetLanguage(DisplayLanguage.PseudoLanguage);
        Check("closed-flyout-metadata-localizes-without-recreation", !_flyoutOpen && !_flyoutControl.IsLoaded &&
            ReferenceEquals(flyFirst, Find<ToggleButton>(_flyoutControl, "Layer.primary")) &&
            AutomationProperties.GetHelpText(flyFirst).StartsWith('[') && _modelChanges == 5);
        _flyout.ShowAt(_anchor);
        await WaitAsync(() => _flyoutOpen && _flyoutControl.IsLoaded, "First actual flyout opening");
        Check("actual-flyout-mounts-retained-rows", ReferenceEquals(_flyout.Content, _flyoutControl) &&
            ReferenceEquals(flyFirst, Find<ToggleButton>(_flyoutControl, "Layer.primary")) && flyFirst.IsChecked == true);
        Toggle(flySecond);
        Check("flyout-row-commands-only-its-user-event", _flyoutActions == 1 && _inlineActions == 3 && _modelChanges == 6 &&
            !_selection.IsSelected("Primary") && second.IsChecked == false && !_userObservedUpdate);
        await InvokeAsync(Find<Button>(_flyoutControl, "None"));
        Check("flyout-bulk-commits-once-after-update", _flyoutActions == 2 && _inlineActions == 3 && _modelChanges == 7 &&
            _selection.SelectedCount == 0 && first.IsChecked == false && !_userObservedUpdate);
        _flyout.Hide();
        await WaitAsync(() => !_flyoutOpen, "First actual flyout closure");
        _language.SetLanguage("en-US");
        Check("closed-flyout-language-preserves-decisions", ReferenceEquals(flyFirst, Find<ToggleButton>(_flyoutControl, "Layer.primary")) &&
            AutomationProperties.GetHelpText(flyFirst) == "7 generated audio entries" && _selection.SelectedCount == 0 && _modelChanges == 7);
        _flyout.ShowAt(_anchor);
        await WaitAsync(() => _flyoutOpen && _flyoutControl.IsLoaded, "Retained flyout reopening");
        Check("flyout-reopens-same-content-and-selection", ReferenceEquals(_flyout.Content, _flyoutControl) &&
            ReferenceEquals(flyFirst, Find<ToggleButton>(_flyoutControl, "Layer.primary")) && flyFirst.IsChecked == false && _flyoutActions == 2);
        _flyout.Hide();
        await WaitAsync(() => !_flyoutOpen, "Second actual flyout closure");
        _selection.ReplaceOptions([new("replacement", DocumentText.Raw("Replacement"))]);
        Toggle(first);
        Toggle(flyFirst);
        Check("removed-native-rows-ignore-toggle", _selection.SelectedIds.SetEquals(["replacement"]) &&
            _modelChanges == 8 && _inlineActions == 3 && _flyoutActions == 2);
        var replacement = Find<ToggleButton>(_inline, "Layer.replacement");
        _inline.UseSharedLabels = true;
        _flyoutControl.UseSharedLabels = true;
        _selection.ReplaceOptions([new("replacement", DocumentText.Resource("Layers.ShowAll"),
            description: DocumentText.Resource("Layers.Empty"))], retainSelection: true);
        _inline.SetLocalization(null);
        _inline.SetLocalization(_localization);
        Check("shared-labels-and-localization-rebinding-retain-state", ReferenceEquals(replacement, Find<ToggleButton>(_inline, "Layer.replacement")) &&
            AutomationProperties.GetName(replacement) == (string)Find<Button>(_inline, "All").Content &&
            !AutomationProperties.GetHelpText(replacement).Contains("Layers.Empty", StringComparison.Ordinal) &&
            _selection.SelectedCount == 1 && _modelChanges == 9 && _inlineActions == 3 && _flyoutActions == 2);
        var retainedName = AutomationProperties.GetName(replacement);
        var retainedFly = Find<ToggleButton>(_flyoutControl, "Layer.replacement");
        _inline.Dispose();
        _flyoutControl.Dispose();
        Toggle(replacement);
        Toggle(retainedFly);
        Check("disposed-native-rows-ignore-input", _selection.SelectedCount == 1 && _modelChanges == 9 &&
            _inlineActions == 3 && _flyoutActions == 2);
        _selection.SelectAll(false);
        _language.SetLanguage(DisplayLanguage.PseudoLanguage);
        Check("borrowed-state-and-language-survive-presentation-disposal", _selection.SelectedCount == 0 && _modelChanges == 10 &&
            AutomationProperties.GetName(replacement) == retainedName && _inlineActions == 3 && _flyoutActions == 2 && !_userObservedUpdate);
    }

    /// <summary>Reports whether neither native presentation has emitted a user action.</summary>
    /// <returns>True before any actual native input.</returns>
    private bool NoUserActions() => _inlineActions == 0 && _flyoutActions == 0;

    /// <summary>Finds an actual retained native element in mounted or not-yet-open flyout content by exact automation identity.</summary>
    /// <typeparam name="T">Required native control type.</typeparam><param name="control">Inline or flyout production control.</param>
    /// <param name="suffix">Bulk, summary or layer suffix beneath that control's exact prefix.</param><returns>The existing element.</returns>
    private static T Find<T>(LayerSelectionControl control, string suffix) where T : DependencyObject
    {
        var identity = AutomationProperties.GetAutomationId(control) + "." + suffix;
        var pending = new Stack<DependencyObject>();
        pending.Push(control);
        while (pending.TryPop(out var node))
        {
            if (node is T match && AutomationProperties.GetAutomationId(node) == identity) return match;
            if (node is UserControl user && user.Content is DependencyObject body) pending.Push(body);
            else if (node is Panel panel)
                foreach (var child in panel.Children) pending.Push(child);
            else if (node is ContentControl content && content.Content is DependencyObject child) pending.Push(child);
        }
        throw new InvalidOperationException("Missing native layer element: " + identity);
    }

    /// <summary>Requests a real native toggle of a layer row through the accessibility provider.</summary>
    /// <param name="box">An actual retained or retired production layer row.</param>
    private static void Toggle(ToggleButton box) =>
        ((IToggleProvider)new ToggleButtonAutomationPeer(box).GetPattern(PatternInterface.Toggle)).Toggle();

    /// <summary>Invokes a production bulk button through native automation and observes its dispatched action.</summary>
    /// <param name="button">An enabled actual bulk command.</param>
    private async Task InvokeAsync(Button button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
        await AdvanceLayoutAsync();
    }

    /// <summary>Observes native focus or flyout animation over rendered frames with a finite wall-clock deadline.</summary>
    /// <param name="condition">Required current native state.</param><param name="description">Failure boundary.</param>
    private static async Task WaitAsync(Func<bool> condition, string description)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline) throw new InvalidOperationException(description + " did not complete.");
            await AdvanceRenderingAsync();
        }
    }

    /// <summary>Awaits an actual compositor frame so native transitions can advance; the callback always detaches.</summary>
    /// <returns>Completion after one frame, or a bounded failure if presentation stops.</returns>
    private static async Task AdvanceRenderingAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<object> rendered = (_, _) => completion.TrySetResult();
        CompositionTarget.Rendering += rendered;
        try { await completion.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { CompositionTarget.Rendering -= rendered; }
    }

    /// <summary>Awaits one low-priority dispatcher callback and performs layout without blocking the native thread.</summary>
    /// <returns>The observed callback completion, failing if the dispatcher cannot progress.</returns>
    private async Task AdvanceLayoutAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            try { _root.UpdateLayout(); completion.TrySetResult(); }
            catch (Exception error) { completion.TrySetException(error); }
        })) throw new InvalidOperationException("The native dispatcher rejected layer-probe observation.");
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    /// <summary>Records and enforces a concrete observed native invariant.</summary>
    /// <param name="name">Stable assertion identity.</param><param name="passed">Actual observed condition.</param>
    private void Check(string name, bool passed)
    {
        _checks++;
        Record(name, passed);
        if (!passed) throw new InvalidOperationException(name);
    }

    /// <summary>Appends bounded structured evidence without replacing a previous run.</summary>
    /// <param name="name">Assertion or terminal identity.</param><param name="passed">Observed result.</param>
    /// <param name="detail">Optional exception or terminal counts.</param>
    private void Record(string name, bool passed, string? detail = null) =>
        File.AppendAllText(_receipt, JsonSerializer.Serialize(new { name, passed, detail }) + Environment.NewLine);

    /// <summary>Retires the presentations and flyout before releasing their borrowed localization owner.</summary>
    /// <returns>Completed idempotent managed/native retirement.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposed) return ValueTask.CompletedTask;
        _disposed = true;
        _root.Loaded -= OnLoaded;
        _flyout.Hide();
        _flyout.Opened -= OnFlyoutOpened;
        _flyout.Closed -= OnFlyoutClosed;
        _selection.Changed -= OnModelChanged;
        _inline.UserSelectionChanged -= OnInlineChanged;
        _flyoutControl.UserSelectionChanged -= OnFlyoutChanged;
        _inline.Dispose();
        _flyoutControl.Dispose();
        _localization.Dispose();
        _anchor.Flyout = null;
        _flyout.Content = null;
        _root.Children.Clear();
        return ValueTask.CompletedTask;
    }
}
