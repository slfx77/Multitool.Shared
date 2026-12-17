using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks deferred display ownership using native dependency properties on the window's UI thread.</summary>
/// <remarks>This opt-in probe uses no application settings or game assets. Its caller must impose a process timeout.</remarks>
internal sealed class DeferredLocalizationProbeWindow : Window, IAsyncDisposable
{
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalogs =
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string>
            {
                ["First"] = "Alpha", ["Second"] = "Beta", ["Replacement"] = "Replacement", ["Format"] = "Value {0}"
            },
            ["fr-FR"] = new Dictionary<string, string>
            {
                ["First"] = "Un", ["Second"] = "Deux", ["Replacement"] = "Remplacement", ["Format"] = "Valeur {0}"
            }
        };

    private readonly string _reportPath;
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { Text = "Running deferred localization probe." };
    private readonly TextBlock _ancestorTarget = new() { Text = "unowned" };
    private readonly LocalizationController _first = new(CreateLanguage());
    private readonly LocalizationController _second = new(CreateLanguage());
    private readonly TaskCompletionSource _ancestorLoaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<object> _cases = [];
    private readonly List<string> _errors = [];
    private readonly WindowLifetime _lifetime;
    private readonly bool _unownedDeclarationRetained;
    private Task? _run;
    private int _assertions;
    private bool _completed;
    private bool _closing;
    private bool _released;
    private bool _closed;

    /// <summary>Reserves a fresh report and mounts one pending declaration beneath its eventual native owner.</summary>
    /// <param name="reportPath">A new JSON file in an existing directory; existing evidence is never overwritten.</param>
    /// <exception cref="IOException">The report cannot be exclusively created.</exception>
    public DeferredLocalizationProbeWindow(string reportPath)
    {
        _reportPath = Path.GetFullPath(reportPath);
        using var reservation = File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        DisplayLocalization.BindKeys(_ancestorTarget, "Text=First");
        _unownedDeclarationRetained = _ancestorTarget.Text == "unowned" &&
            DisplayLocalization.GetContext(_ancestorTarget) is null;
        _ancestorTarget.Loaded += OnAncestorLoaded;
        var ancestor = new StackPanel { Spacing = 12 };
        ancestor.Children.Add(_ancestorTarget);
        DisplayLocalization.SetContext(ancestor, _first);
        var layout = new StackPanel { Padding = new Thickness(24), Spacing = 12 };
        layout.Children.Add(_state);
        layout.Children.Add(ancestor);
        _root.Content = layout;
        Content = _root;
        Title = "Deferred localization probe";
        AutomationProperties.SetAutomationId(_state, "DeferredLocalization.State");
        AppWindow.Resize(new SizeInt32(640, 400));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Creates an independent language owner from two tiny, deterministic display catalogs.</summary>
    /// <returns>A language service initially displaying explicit en-US strings.</returns>
    private static DisplayLanguage CreateLanguage() => new(CreateCatalog, language: "en-US");

    /// <summary>Builds the requested fixture catalog without changing process culture or persisted settings.</summary>
    /// <param name="culture">The explicit display culture selected by the owner.</param>
    /// <param name="pseudo">Whether the language service requested pseudo-localization.</param>
    /// <returns>The selected immutable catalog view.</returns>
    private static StringCatalog CreateCatalog(CultureInfo culture, bool pseudo) => new StringCatalog(Catalogs, culture, pseudo);

    /// <summary>Observes the real child Loaded event after its deferred binding's own registration.</summary>
    /// <param name="sender">The target mounted beneath the explicitly owned ancestor.</param>
    /// <param name="args">The native loaded notification.</param>
    private void OnAncestorLoaded(object sender, RoutedEventArgs args)
    {
        _ancestorTarget.Loaded -= OnAncestorLoaded;
        _ancestorLoaded.TrySetResult();
    }

    /// <summary>Runs the opt-in assertions once and requests coordinated native closure after they finish.</summary>
    /// <param name="sender">The actual mounted root.</param>
    /// <param name="args">The native loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Waits for real ancestor adoption, then exercises eleven isolated native property scenarios.</summary>
    /// <returns>Completion after all attempted cases and a bounded report, including failures.</returns>
    private async Task RunAsync()
    {
        try
        {
            await _ancestorLoaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
            RunCase("ancestor-loaded", CheckAncestorLoaded);
            RunCase("toggle-content", CheckToggleContent);
            RunCase("detached-closed-menu", CheckDetachedMenu);
            RunCase("copied-arguments", CheckCopiedArguments);
            RunCase("last-declaration-wins", CheckRepeatedDeclaration);
            RunCase("equal-shared-raw", CheckEqualRaw);
            RunCase("changed-direct-raw", CheckChangedRaw);
            RunCase("direct-controller-overrides", CheckDirectControllerOverrides);
            RunCase("reentrant-later-property", CheckReentrantProperties);
            RunCase("independent-controllers", CheckIndependentControllers);
            await RunTableCaseAsync();
            RunCase("disposed-controller", CheckDisposedController);
            _completed = true;
            _state.Text = _errors.Count == 0 ? "Deferred localization probe passed." : "Deferred localization probe failed.";
        }
        catch (Exception exception)
        {
            ReportFailure(exception);
        }
        WriteReport();
    }

    /// <summary>Runs one case with explicit initial languages, retaining its assertion count and any actual failure.</summary>
    /// <param name="name">The invariant scenario identifier.</param>
    /// <param name="check">Native property assertions to execute synchronously on the owning thread.</param>
    private void RunCase(string name, Action check)
    {
        var start = _assertions;
        try
        {
            Require(DispatcherQueue.HasThreadAccess && !_closing, "The case must run on its live owning UI thread.");
            _first.Language.SetLanguage("en-US");
            _second.Language.SetLanguage("en-US");
            check();
            _cases.Add(new { name, passed = true, assertions = _assertions - start });
        }
        catch (Exception exception)
        {
            _cases.Add(new { name, passed = false, assertions = _assertions - start, error = exception.ToString() });
            ReportFailure(new InvalidOperationException($"Deferred localization case failed: {name}.", exception));
        }
    }

    /// <summary>Checks mounted table captions while retaining both successful and failed native lookup observations.</summary>
    /// <returns>Completion after the two table fixtures release their behavior and native parents.</returns>
    private async Task RunTableCaseAsync()
    {
        const string name = "mounted-table-headers";
        var start = _assertions;
        var observations = new List<object>();
        try
        {
            Require(DispatcherQueue.HasThreadAccess && !_closing, "The table case must run on its live owning UI thread.");
            _first.Language.SetLanguage("en-US");
            await TableLocalizationProbe.RunAsync((Panel)_root.Content, _first, observations, Require);
            _cases.Add(new { name, passed = true, assertions = _assertions - start, observations });
        }
        catch (Exception exception)
        {
            _cases.Add(new { name, passed = false, assertions = _assertions - start, observations, error = exception.ToString() });
            ReportFailure(new InvalidOperationException($"Deferred localization case failed: {name}.", exception));
        }
    }

    /// <summary>Requires an initially unowned declaration to resolve through an ancestor on the actual Loaded path.</summary>
    private void CheckAncestorLoaded()
    {
        Require(_unownedDeclarationRetained, "A declaration before ownership must leave the existing raw text intact.");
        Require(_ancestorTarget.IsLoaded && _ancestorTarget.XamlRoot is not null, "The target must be mounted in native XAML.");
        Require(ReferenceEquals(DisplayLocalization.GetContext(_ancestorTarget), _first), "The loaded target must adopt its ancestor owner.");
        Require(_ancestorTarget.Text == "Alpha", "Loaded adoption must resolve the pending resource.");
        _first.Language.SetLanguage("fr-FR");
        Require(_ancestorTarget.Text == "Un", "The same loaded target must refresh without replacement.");
    }

    /// <summary>Refreshes both native toggle captions while preserving the existing toggle and its state.</summary>
    private void CheckToggleContent()
    {
        var identity = new object();
        var target = new ToggleSwitch
        {
            OnContent = "raw on", OffContent = "raw off", IsOn = true, IsEnabled = false, Tag = identity
        };
        var toggled = 0;
        target.Toggled += (_, _) => toggled++;
        DisplayLocalization.BindKeys(target, "OnContent=First;OffContent=Second");
        Require(Equals(target.OnContent, "raw on") && Equals(target.OffContent, "raw off"),
            "Unowned toggle declarations must preserve their original captions.");
        DisplayLocalization.SetContext(target, _first);
        Require(Equals(target.OnContent, "Alpha") && Equals(target.OffContent, "Beta"),
            "Both toggle captions must resolve through the explicit native vocabulary.");
        _first.Language.SetLanguage("fr-FR");
        Require(Equals(target.OnContent, "Un") && Equals(target.OffContent, "Deux"),
            "Both captions must refresh on the same native toggle.");
        Require(target.IsOn && !target.IsEnabled && ReferenceEquals(target.Tag, identity) && toggled == 0,
            "Caption refresh must preserve toggle state, enabled state and caller identity without raising Toggled.");
        DisplayLocalization.SetRaw(target, ToggleSwitch.OffContentProperty, "explicit off");
        _first.Language.SetLanguage("en-US");
        Require(Equals(target.OnContent, "Alpha") && Equals(target.OffContent, "explicit off"),
            "Replacing one caption must leave the other live while retiring the replaced binding.");
    }

    /// <summary>Checks explicit localization of detached menu items before their flyout has ever opened.</summary>
    private void CheckDetachedMenu()
    {
        var menu = new MenuFlyout();
        var first = new MenuFlyoutItem();
        var second = new MenuFlyoutItem();
        menu.Items.Add(first);
        menu.Items.Add(second);
        DisplayLocalization.BindKeys(first, "Text=First");
        DisplayLocalization.BindKeys(second, "Text=Second");
        Require(first.Text.Length == 0 && second.Text.Length == 0, "Detached declarations must wait for explicit ownership.");
        DisplayLocalization.SetContext(menu, _first);
        DisplayLocalization.SetContext(first, _first);
        DisplayLocalization.SetContext(second, _first);
        Require(first.Text == "Alpha" && second.Text == "Beta", "Both explicitly owned closed menu captions must resolve.");
        _first.Language.SetLanguage("fr-FR");
        Require(first.Text == "Un" && second.Text == "Deux", "Never-opened items must follow their retained language owner.");
        Require(!first.IsLoaded && !second.IsLoaded, "The menu test must not depend on opening or mounting its items.");
    }

    /// <summary>Changes a caller-owned argument array after declaration and verifies its original values remain captured.</summary>
    private void CheckCopiedArguments()
    {
        var target = new TextBlock();
        object?[] arguments = ["captured"];
        DisplayLocalization.Bind(target, TextBlock.TextProperty, "Format", arguments);
        arguments[0] = "mutated";
        DisplayLocalization.SetContext(target, _first);
        Require(target.Text == "Value captured", "Owner adoption must use the declaration-time argument values.");
        _first.Language.SetLanguage("fr-FR");
        Require(target.Text == "Valeur captured", "Later language updates must retain the captured arguments.");
    }

    /// <summary>Queues two declarations for one property and requires only the latest resource to survive.</summary>
    private void CheckRepeatedDeclaration()
    {
        var target = new TextBlock();
        DisplayLocalization.Bind(target, TextBlock.TextProperty, "First");
        DisplayLocalization.Bind(target, TextBlock.TextProperty, "Second");
        DisplayLocalization.SetContext(target, _first);
        Require(target.Text == "Beta", "The last declaration must win at owner adoption.");
        _first.Language.SetLanguage("fr-FR");
        Require(target.Text == "Deux", "The retired declaration must not return on language change.");
    }

    /// <summary>Retires a pending declaration using an equal raw value that need not raise a dependency-property notification.</summary>
    private void CheckEqualRaw()
    {
        var target = new TextBlock { Text = "raw" };
        DisplayLocalization.Bind(target, TextBlock.TextProperty, "First");
        DisplayLocalization.SetRaw(target, TextBlock.TextProperty, "raw");
        DisplayLocalization.SetContext(target, _first);
        Require(target.Text == "raw", "Equal SetRaw before ownership must cancel pending translation.");
        _first.Language.SetLanguage("fr-FR");
        Require(target.Text == "raw", "Language changes must preserve the equal raw replacement.");
    }

    /// <summary>Uses a real direct property write to retire a pending resource before any owner exists.</summary>
    private void CheckChangedRaw()
    {
        var target = new TextBlock { Text = "before" };
        DisplayLocalization.Bind(target, TextBlock.TextProperty, "First");
        target.Text = "raw changed";
        DisplayLocalization.SetContext(target, _first);
        Require(target.Text == "raw changed", "A changed direct value must cancel the queued declaration.");
        _first.Language.SetLanguage("fr-FR");
        Require(target.Text == "raw changed", "A later language change must not resurrect the queued declaration.");
    }

    /// <summary>Requires direct controller calls to supersede queued declarations while resolving other pending properties once.</summary>
    private void CheckDirectControllerOverrides()
    {
        var bound = new TextBlock();
        DisplayLocalization.Bind(bound, TextBlock.TextProperty, "First");
        DisplayLocalization.Bind(bound, AutomationProperties.NameProperty, "Second");
        _first.Bind(bound, TextBlock.TextProperty, "Replacement");
        Require(bound.Text == "Replacement" && AutomationProperties.GetName(bound) == "Beta",
            "Direct Bind must replace its pending property and resolve the other pending property without recursion.");
        var raw = new TextBlock { Text = "raw" };
        DisplayLocalization.Bind(raw, TextBlock.TextProperty, "First");
        _first.SetRaw(raw, TextBlock.TextProperty, "raw");
        DisplayLocalization.SetContext(raw, _first);
        _first.Language.SetLanguage("fr-FR");
        Require(bound.Text == "Remplacement" && AutomationProperties.GetName(bound) == "Deux",
            "The retained direct bindings must both track language changes.");
        Require(raw.Text == "raw", "Direct controller SetRaw must retire equal pending text before ownership.");
    }

    /// <summary>Checks both cancellation and replacement of a later queued property during an earlier property's native callback.</summary>
    private void CheckReentrantProperties()
    {
        CheckReentrantProperty(false);
        _first.Language.SetLanguage("en-US");
        CheckReentrantProperty(true);
    }

    /// <summary>Changes a later pending property synchronously from the first property's registered native callback.</summary>
    /// <param name="replace">True installs a newer resource; false returns the later property to raw data.</param>
    private void CheckReentrantProperty(bool replace)
    {
        var target = new TextBlock { Text = "initial" };
        DisplayLocalization.Bind(target, TextBlock.TextProperty, "First");
        DisplayLocalization.Bind(target, AutomationProperties.NameProperty, "Second");
        var callbacks = 0;
        var registration = target.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) =>
        {
            if (target.Text != "Alpha") return;
            callbacks++;
            if (replace) DisplayLocalization.Bind(target, AutomationProperties.NameProperty, "Replacement");
            else DisplayLocalization.SetRaw(target, AutomationProperties.NameProperty, "raw name");
        });
        try
        {
            DisplayLocalization.SetContext(target, _first);
            Require(callbacks == 1 && target.Text == "Alpha", "The earlier property must invoke its native callback exactly once.");
            Require(AutomationProperties.GetName(target) == (replace ? "Replacement" : "raw name"),
                "An old queued entry must not overwrite a callback's newer resource or raw value.");
        }
        finally
        {
            target.UnregisterPropertyChangedCallback(TextBlock.TextProperty, registration);
        }
        _first.Language.SetLanguage("fr-FR");
        Require(target.Text == "Un" && AutomationProperties.GetName(target) == (replace ? "Remplacement" : "raw name"),
            "Only the bindings retained after reentry may refresh on language change.");
    }

    /// <summary>Changes each of two existing owners independently while retaining both original native controls.</summary>
    private void CheckIndependentControllers()
    {
        var first = new TextBlock();
        var second = new TextBlock();
        DisplayLocalization.BindKeys(first, "Text=First");
        DisplayLocalization.BindKeys(second, "Text=Second");
        DisplayLocalization.SetContext(first, _first);
        DisplayLocalization.SetContext(second, _second);
        Require(first.Text == "Alpha" && second.Text == "Beta", "The separate owners must initially resolve their own controls.");
        _first.Language.SetLanguage("fr-FR");
        Require(first.Text == "Un" && second.Text == "Beta", "Changing the first owner must leave the second control untouched.");
        _second.Language.SetLanguage("fr-FR");
        _first.Language.SetLanguage("en-US");
        Require(first.Text == "Alpha" && second.Text == "Deux", "Changing the second owner must not cross local display languages.");
        Require(ReferenceEquals(DisplayLocalization.GetContext(first), _first) &&
            ReferenceEquals(DisplayLocalization.GetContext(second), _second), "Each retained control must keep its explicit owner.");
    }

    /// <summary>Disposes one actual controller while retaining its native target and verifies the other owner remains live.</summary>
    private void CheckDisposedController()
    {
        var retained = new TextBlock();
        var other = new TextBlock();
        _first.Bind(retained, TextBlock.TextProperty, "First");
        _second.Bind(other, TextBlock.TextProperty, "Second");
        Require(retained.Text == "Alpha", "The target must have an active display binding before disposal.");
        _first.Dispose();
        _first.Language.SetLanguage("fr-FR");
        Require(retained.Text == "Alpha", "A disposed controller must no longer refresh its retained native target.");
        retained.Text = "retained raw";
        _first.Language.SetLanguage("en-US");
        _second.Language.SetLanguage("fr-FR");
        Require(retained.Text == "retained raw" && other.Text == "Deux",
            "Disposal must leave raw edits intact without detaching another controller's language subscriptions.");
    }

    /// <summary>Counts an actual native assertion and reports its precise invariant when it fails.</summary>
    /// <param name="condition">The observed property or lifecycle invariant.</param>
    /// <param name="message">The specific behavior required by the assertion.</param>
    /// <exception cref="InvalidOperationException">The observed invariant is false.</exception>
    private void Require(bool condition, string message)
    {
        _assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Stops pending startup, drains the bounded run and detaches both independent display owners.</summary>
    /// <returns>Completion of the one coordinated cleanup before native window closure.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        _ancestorTarget.Loaded -= OnAncestorLoaded;
        _ancestorLoaded.TrySetCanceled();
        if (_run is not null) await _run;
        if (!_completed) ReportFailure(new InvalidOperationException("The native window closed before all probe cases completed."));
        _first.Dispose();
        _second.Dispose();
        _released = true;
    }

    /// <summary>Records normal native closure after coordinated disposal, completing the same fresh report file.</summary>
    /// <param name="sender">The window being destroyed.</param>
    /// <param name="args">The final native close notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _closed = true;
        WriteReport();
    }

    /// <summary>Retains bounded failure evidence and marks the process unsuccessful without suppressing native cleanup.</summary>
    /// <param name="exception">The actual failed assertion, startup, shutdown or report operation.</param>
    private void ReportFailure(Exception exception)
    {
        Environment.ExitCode = 1;
        if (_errors.Count < 16) _errors.Add(exception.ToString());
        Console.Error.WriteLine(exception);
    }

    /// <summary>Writes native observations and assembly identities to the report reserved by this probe.</summary>
    private void WriteReport()
    {
        try
        {
            var report = new
            {
                probe = "deferred-localization", processId = Environment.ProcessId, uiThread = DispatcherQueue.HasThreadAccess,
                galleryAssembly = typeof(DeferredLocalizationProbeWindow).Assembly.FullName,
                sharedAssembly = typeof(LocalizationController).Assembly.FullName,
                completed = _completed, released = _released, closed = _closed,
                passed = _completed && _released && _closed && _errors.Count == 0 && _cases.Count == 11,
                assertions = _assertions, cases = _cases, errors = _errors
            };
            File.WriteAllText(_reportPath, JsonSerializer.Serialize(report, ReportOptions));
        }
        catch (Exception exception)
        {
            ReportFailure(exception);
        }
    }

    /// <summary>Drains the same owner cleanup if the application explicitly disposes this opt-in window.</summary>
    /// <returns>The retained shared window shutdown operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
