// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Dialogs;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ShortcutList(string Name, ShortcutEntry[] Rows);
    private Dictionary<string, ShortcutList>? _shortcuts;

    public DialogFrame? CreateShortcutReference()
    {
        if (View.Visibility != Visibility.Visible || View.XamlRoot is null ||
            ReferenceEquals(_shell.Navigation.SelectedItem, _shell.SettingsNavigationItem)) return null;
        string? app = _application switch
        {
            PreviewApp.Bethesda => "bethesda",
            PreviewApp.Oregon => "oregon",
            PreviewApp.Awe => "awe",
            _ => null
        };
        if (app is null) return null;
        _shortcuts ??= PrivateModel<Dictionary<string, ShortcutList>>("keyboard-shortcuts");
        if (_shortcuts is null || !_shortcuts.TryGetValue(app, out var list)) return null;
        return KeyboardShortcutDialog.Create(_localization, list.Name, list.Rows);
    }
}
