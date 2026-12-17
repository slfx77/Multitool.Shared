// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Dialogs;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Uses every control of a page once, as a screen reader would, and notes which changed the page and which failed.</summary>
/// <remarks>It never touches the clipboard, the sound or another program, and puts choices, checks and texts back.</remarks>
internal sealed class WorkspaceWalk(FrameworkElement root)
{
    private const int MaximumSteps = 260, SameName = 3, SameList = 3, MenuItems = 8;
    private const string Fold = "Collapse";
    private static readonly string[] Outside = ["Copy", "Open folder", "Open log", "Clear cache", "Save log"];
    private readonly HashSet<object> _done = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, int> _names = new(StringComparer.Ordinal);
    private readonly Dictionary<(object List, Type Kind), int> _lists = [];
    private readonly List<string> _lines = [];
    private readonly List<string> _failures = [];

    /// <summary>Walks the page and returns one line per control, failures first.</summary>
    internal async Task<IReadOnlyList<string>> RunAsync()
    {
        Application.Current.UnhandledException += Note;
        try
        {
            for (int step = 0; step < MaximumSteps && Next() is { } control; step++) await UseAsync(control);
        }
        finally
        {
            Application.Current.UnhandledException -= Note;
        }
        return [.. _failures.Select(failure => "FAIL " + failure), .. _lines];
    }

    private void Note(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        args.Handled = true;
        _failures.Add(args.Exception.ToString().ReplaceLineEndings(" | "));
    }

    private static IEnumerable<FrameworkElement> Tree(DependencyObject parent)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            if (VisualTreeHelper.GetChild(parent, i) is not FrameworkElement { Visibility: Visibility.Visible } child) continue;
            yield return child;
            foreach (var inner in Tree(child)) yield return inner;
        }
    }

    private static string Name(FrameworkElement element)
    {
        string name = FrameworkElementAutomationPeer.CreatePeerForElement(element)?.GetName() ?? string.Empty;
        if (name.Length == 0) name = ToolTipService.GetToolTip(element) as string ?? AutomationProperties.GetAutomationId(element) ?? string.Empty;
        return name.ReplaceLineEndings(" ");
    }

    // What a page shows apart from the control just used: its texts, sizes and states.
    private int Look(FrameworkElement except)
    {
        var hash = new HashCode();
        foreach (var element in Tree(root))
        {
            if (Within(element, except)) continue;
            hash.Add(element.GetType().Name);
            hash.Add((int)element.ActualWidth);
            hash.Add((int)element.ActualHeight);
            hash.Add(Math.Round(element.Opacity, 1));
            if (element is TextBlock text) hash.Add(text.Text);
            if (element is TextBox box) hash.Add(box.Text);
            if (element is Control control) hash.Add(control.IsEnabled);
            if (element is ToggleButton toggle) hash.Add(toggle.IsChecked);
            if (element is RangeBase range) hash.Add(range.Value);
            if (element is Image image) hash.Add(image.Source is null ? 0 : RuntimeHelpers.GetHashCode(image.Source));
        }
        return hash.ToHashCode();
    }

    private static bool Within(DependencyObject element, DependencyObject ancestor)
    {
        for (DependencyObject? at = element; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (ReferenceEquals(at, ancestor)) return true;
        }
        return false;
    }

    private static DependencyObject? List(DependencyObject element)
    {
        for (var at = VisualTreeHelper.GetParent(element); at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is ItemsControl or ItemsRepeater or TreeView) return at;
        }
        return null;
    }

    // Tabs come last, so a tab's own controls are used before the next one opens; folding a pane comes before them.
    private FrameworkElement? Next()
    {
        FrameworkElement? later = null;
        int best = int.MaxValue;
        foreach (var element in Tree(root))
        {
            if (element is not Control { IsEnabled: true } control || control.ActualWidth < 4 || _done.Contains(control)) continue;
            if (AutomationProperties.GetAccessibilityView(control) == AccessibilityView.Raw) continue;
            int order = control switch
            {
                TabViewItem => -1,
                SelectorBarItem => 2,
                ButtonBase => Name(control).StartsWith(Fold, StringComparison.OrdinalIgnoreCase) ? 1 : 0,
                ComboBox or Slider or TextBox or ToggleSwitch or ListViewItem or GridViewItem or TreeViewItem => 0,
                _ => -1
            };
            if (order < 0 || order >= best || !Wanted(control)) continue;
            (later, best) = (control, order);
            if (order == 0) break;
        }
        return later;
    }

    private bool Wanted(Control control)
    {
        string name = Name(control);
        bool part = control.Name is "HeaderSite" or "ExpanderHeader" || control is RepeatButton or Thumb || control is ButtonBase && Owner(control) is ComboBox or Slider or TextBox or NumberBox;
        bool sound = name == "Play" && Tree(root).Any(element => element.GetType().Name is "NativeMediaPreview" && Within(control, element));
        bool many = List(control) is { } list && control is SelectorItem or CheckBox && _lists.GetValueOrDefault((list, control.GetType())) >= SameList;
        if (!part && !sound && !many && !Outside.Any(word => name.StartsWith(word, StringComparison.OrdinalIgnoreCase)) && _names.GetValueOrDefault(Key(control, name)) < SameName) return true;
        _done.Add(control);
        return false;
    }

    private static string Place(FrameworkElement element)
    {
        var parts = new List<string>();
        string sign = Tree(element).Select(inner => inner switch { FontIcon icon => icon.Glyph, TextBlock text => text.Text, _ => string.Empty }).FirstOrDefault(text => text.Length > 0) ?? string.Empty;
        for (DependencyObject? at = element; at is not null && parts.Count < 8; at = VisualTreeHelper.GetParent(at))
        {
            if (at is FrameworkElement part && (part.Name.Length > 0 || part is UserControl)) parts.Add(part.GetType().Name + (part.Name.Length > 0 ? "#" + part.Name : string.Empty));
        }
        return string.Join(" < ", parts) + (sign.Length > 0 ? $" ({string.Join(' ', sign.Select(letter => letter < 0x7F ? letter.ToString() : ((int)letter).ToString("X4", CultureInfo.InvariantCulture)))})" : string.Empty);
    }

    private static Control? Owner(DependencyObject element)
    {
        for (var at = VisualTreeHelper.GetParent(element); at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is Control control) return control;
        }
        return null;
    }

    private static string Key(Control control, string name) => control.GetType().Name + "|" + name;

    private async Task UseAsync(FrameworkElement element)
    {
        var control = (Control)element;
        string name = Name(control), kind = control.GetType().Name;
        _done.Add(control);
        _names[Key(control, name)] = _names.GetValueOrDefault(Key(control, name)) + 1;
        if (control is SelectorItem or CheckBox && List(control) is { } list) _lists[(list, control.GetType())] = _lists.GetValueOrDefault((list, control.GetType())) + 1;
        int before = Look(control), failed = _failures.Count;
        string note = string.Empty;
        try
        {
            note = await ActAsync(control, () => Look(control) != before);
        }
        catch (Exception error)
        {
            _failures.Add(error.ToString().ReplaceLineEndings(" | "));
        }
        for (; failed < _failures.Count; failed++) _failures[failed] = $"{kind} \"{name}\": {_failures[failed]}";
        _lines.Add($"{(note.Length > 0 ? note : "same")}\t{kind}\t{(name.Length > 0 ? name : "NO NAME in " + Place(control))}");
    }

    private static async Task<bool> SettledAsync(Func<bool> changed)
    {
        for (int i = 0; i < 4; i++)
        {
            await Task.Delay(70);
            if (changed()) return true;
        }
        return false;
    }

    private async Task<string> ActAsync(Control control, Func<bool> changed)
    {
        switch (control)
        {
            case ComboBox choice:
                int chosen = choice.SelectedIndex, different = 0;
                for (int i = 0; i < Math.Min(choice.Items.Count, MenuItems); i++)
                {
                    if (i == chosen) continue;
                    choice.SelectedIndex = i;
                    if (await SettledAsync(changed)) different++;
                }
                choice.SelectedIndex = chosen;
                await Task.Delay(70);
                return different > 0 ? string.Create(CultureInfo.InvariantCulture, $"changed {different} of {choice.Items.Count}") : string.Empty;
            case Slider slider:
                double value = slider.Value;
                slider.Value = slider.Maximum;
                bool moved = await SettledAsync(changed);
                slider.Value = value;
                return moved ? "changed" : string.Empty;
            case TextBox { IsReadOnly: true }:
                return "read only";
            case TextBox text:
                string was = text.Text;
                text.Text = "zz";
                await Task.Delay(250);
                bool filtered = await SettledAsync(changed);
                text.Text = was;
                await Task.Delay(250);
                return filtered ? "changed" : string.Empty;
            case SelectorBarItem tab:
                tab.IsSelected = true;
                return await SettledAsync(changed) ? "changed" : string.Empty;
            case SelectorItem row:
                row.IsSelected = true;
                return await SettledAsync(changed) ? "changed" : string.Empty;
            case RadioButton radio:
                radio.IsChecked = true;
                return await SettledAsync(changed) ? "changed" : string.Empty;
            case ToggleSwitch or ToggleButton:
                var toggle = (IToggleProvider)Pattern(control, PatternInterface.Toggle)!;
                toggle.Toggle();
                bool switched = await SettledAsync(changed);
                // A choice button stays chosen; a check goes back.
                if (control is CheckBox or ToggleSwitch) toggle.Toggle();
                await Task.Delay(70);
                return switched ? "changed" : string.Empty;
            default:
                return await PressAsync((ButtonBase)control, changed);
        }
    }

    private static object? Pattern(FrameworkElement element, PatternInterface pattern) =>
        FrameworkElementAutomationPeer.CreatePeerForElement(element).GetPattern(pattern);

    private static void Invoke(FrameworkElement button)
    {
        if (Pattern(button, PatternInterface.Invoke) is IInvokeProvider press) press.Invoke();
        else if (Pattern(button, PatternInterface.ExpandCollapse) is IExpandCollapseProvider menu) menu.Expand();
    }

    // A menu's entries are used one after the other, each time in the reopened menu.
    private async Task<string> PressAsync(ButtonBase button, Func<bool> changed)
    {
        if (button is Button { Flyout: { } flyout }) flyout.ShouldConstrainToRootBounds = true;
        // The same button folds a pane and opens it again, and its name says which of the two comes next.
        string name = Name(button), opens = name.StartsWith(Fold, StringComparison.OrdinalIgnoreCase) ? "Expand" + name[Fold.Length..] : string.Empty;
        Invoke(button);
        bool different = await SettledAsync(changed);
        // A folded pane opens again, so its other controls can still be used.
        if (opens.Length > 0 && Tree(root).OfType<ButtonBase>().FirstOrDefault(other => Name(other).Equals(opens, StringComparison.OrdinalIgnoreCase)) is { } unfold)
        {
            _done.Add(unfold);
            Invoke(unfold);
            return await SettledAsync(() => !changed()) ? "folds and opens" : "folds, does not open the same";
        }
        for (int i = 0; i < 5 && Popups().Count == 0 && !different; i++) await Task.Delay(100);
        if (await CloseWindowAsync()) return "opens a window";
        if (Popups().Count == 0) return different ? "changed" : string.Empty;
        int entries = Entries().Count, worked = 0;
        for (int i = 0; i < Math.Min(entries, MenuItems); i++)
        {
            if (Popups().Count == 0)
            {
                Invoke(button);
                await Task.Delay(160);
            }
            var open = Entries();
            if (i >= open.Count || Outside.Any(word => Name(open[i]).StartsWith(word, StringComparison.OrdinalIgnoreCase))) continue;
            if (Pattern(open[i], PatternInterface.Toggle) is IToggleProvider check) check.Toggle();
            else if (Pattern(open[i], PatternInterface.SelectionItem) is ISelectionItemProvider pick) pick.Select();
            else Invoke(open[i]);
            if (await SettledAsync(changed)) worked++;
        }
        foreach (var popup in Popups()) popup.IsOpen = false;
        await Task.Delay(120);
        return string.Create(CultureInfo.InvariantCulture, $"menu {worked} of {entries}");
    }

    // A window is the platform's dialog: closing only its popup would leave the dialog open for the platform.
    private async Task<bool> CloseWindowAsync()
    {
        if (Popups().SelectMany(popup => popup.Child is null ? [] : Tree(popup.Child)).OfType<DialogFrame>().FirstOrDefault() is not { } window) return false;
        window.Close();
        await Task.Delay(300);
        return true;
    }

    private IReadOnlyList<Popup> Popups() => VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot);

    private List<FrameworkElement> Entries() =>
    [
        .. Popups().Where(popup => popup.Child is not null).SelectMany(popup => Tree(popup.Child))
            .Where(element => element is MenuFlyoutItem { IsEnabled: true } or ButtonBase { IsEnabled: true } or SelectorItem { IsEnabled: true })
    ];
}
