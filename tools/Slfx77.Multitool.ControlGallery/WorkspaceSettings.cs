// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Settings;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Settings page of one application, with the groups that application has.</summary>
internal static class WorkspaceSettings
{
    private const string Tool = "\uE756";

    /// <summary>Creates the page.</summary>
    /// <param name="site">The folder of the browser concepts.</param>
    /// <param name="localization">The window's display language.</param>
    /// <param name="app">The application as the concept's address names it.</param>
    /// <param name="themeRoot">What the theme choice changes.</param>
    internal static SettingsView Create(string site, LocalizationController localization, string app, FrameworkElement themeRoot)
    {
        var view = new SettingsView(localization, "ControlGallery.Workspaces", themeRoot).UseExploreLayout().AddRestoreDefaults().AddAppearance();
        if (app is "nv" or "bethesda")
        {
            var picture = new Image { Source = new BitmapImage(new Uri(System.IO.Path.Combine(site, "settings", "jukebox.webp"))), Width = 90, Height = 94 };
            AutomationProperties.SetName(picture, "Jukebox");
            var background = new BackgroundPicker(localization, "Gallery.Settings.Background", Parse("1A1A2E"), picture,
                [.. new[] { ("Navy", "1A1A2E"), ("Teal", "008080"), ("Jade", "258869"), ("Cyan", "0775D6"), ("Purple", "5865A3"), ("Amber", "FFB642"), ("Green", "0D2B1E"), ("Tan", "BFA57E") }
                    .Select(color => new BackgroundSwatch(color.Item1, Parse(color.Item2)))]);
            view.AddRow(Row("Gallery.Settings.BackgroundRow", "\uE790", "Viewer background", "Behind the 3D model previews.", background));
        }
        view.AddLanguage();
        if (app == "document") view.AddGroup(Documents(localization));
        view.AddThumbnailCache(new ApplicationThumbnailCache("ControlGallery"));
        if (app == "document") return view;

        List<SettingsRow> tools = [Path("FFmpeg", "Found automatically, or choose ffmpeg and ffprobe.", "Automatic")];
        if (app is not ("ot" or "oregon")) tools.Add(Path("Blender", "Used for model conversion.", "Not set"));
        view.AddGroup(new SettingsGroup(localization, "Gallery.Settings.Tools", _ => "External tools", null, [.. tools]));
        if (app is "t2" or "neversoft")
            view.AddGroup(new SettingsGroup(localization, "Gallery.Settings.Audio", _ => "Audio", null, Volume(),
                Path("MIDI SoundFont", "Instrument sounds for MIDI playback.", "Not set"), Path("FluidSynth", "Playback library.", "Not set")));
        return view;

        SettingsRow Row(string id, string glyph, string name, string? hint, FrameworkElement control) =>
            new(localization, id, glyph, _ => name, hint is null ? null : _ => hint, control);

        SettingsRow Path(string name, string hint, string standard)
        {
            var path = new SettingsPath(localization, "Gallery.Settings." + name, _ => name);
            path.Show(_ => standard, isSet: false);
            path.BrowseRequested += (_, _) => path.Show(_ => name + ".exe", isSet: true);
            path.ResetRequested += (_, _) => path.Show(_ => standard, isSet: false);
            return Row("Gallery.Settings." + name + ".Row", Tool, name, hint, path);
        }

        SettingsRow Volume()
        {
            var amount = new TextBlock { Text = "75%", MinWidth = 40, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var slider = new Slider { Maximum = 100, Value = 75, Width = 168 };
            AutomationProperties.SetName(slider, "Player volume");
            slider.ValueChanged += (_, args) => amount.Text = args.NewValue.ToString("0", CultureInfo.CurrentCulture) + "%";
            return Row("Gallery.Settings.Volume", "\uE767", "Player volume", null,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { slider, amount } });
        }
    }

    private static SettingsGroup Documents(LocalizationController localization)
    {
        Func<IStringCatalog, string> folder = _ => "Classic Mac fonts", origin = _ => "Default text origin", diagnostics = _ => "Developer diagnostics";
        var fonts = new SettingsPath(localization, "Gallery.Settings.Fonts", folder);
        fonts.Show(_ => "Not set", isSet: false);
        fonts.BrowseRequested += (_, _) => fonts.Show(_ => "Fonts", isSet: true);
        fonts.ResetRequested += (_, _) => fonts.Show(_ => "Not set", isSet: false);
        var origins = new ComboBox { Width = 228, Height = 32, SelectedIndex = 0, Items = { "Classic Mac OS", "Windows", "Unix", "No hint" } };
        AutomationProperties.SetName(origins, "Default text origin");
        var show = new ToggleSwitch { MinWidth = 0, OnContent = string.Empty, OffContent = string.Empty };
        AutomationProperties.SetName(show, "Developer diagnostics");
        return new SettingsGroup(localization, "Gallery.Settings.Documents", _ => "Documents", null,
            new SettingsRow(localization, "Gallery.Settings.FontsRow", "\uE8B7", folder, _ => "Used when previewing fixed pages.", fonts),
            new SettingsRow(localization, "Gallery.Settings.OriginRow", "\uF2B7", origin, _ => "Applies the next time the application opens.", origins),
            new SettingsRow(localization, "Gallery.Settings.DiagnosticsRow", "\uE9D9", diagnostics, _ => "File diagnostics in the inspector.", show));
    }

    private static Color Parse(string code)
    {
        uint value = uint.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }
}
