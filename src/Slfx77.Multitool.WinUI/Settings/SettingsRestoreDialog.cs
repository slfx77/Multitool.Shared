// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Dialogs;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Asks before every setting goes back to its default.</summary>
internal static class SettingsRestoreDialog
{
    /// <summary>Shows the question.</summary>
    /// <returns>True when the user chose to restore.</returns>
    internal static async Task<bool> AskAsync(LocalizationController localization, XamlRoot root)
    {
        var text = SettingsTextBinding.Current(localization);
        bool restore = false;
        var frame = new DialogFrame(480) { Title = text.GetString("Settings.Restore.Title") };
        frame.Show(new TextBlock { Text = text.GetString("Settings.Restore.Text"), TextWrapping = TextWrapping.Wrap });
        frame.AddCommand(text.GetString("Settings.Restore.Do"), primary: true).Click += (_, _) =>
        {
            restore = true;
            frame.Close();
        };
        frame.AddCommand(text.GetString("Settings.Restore.Cancel")).Click += (_, _) => frame.Close();
        await frame.ShowAsync(root);
        return restore;
    }
}
