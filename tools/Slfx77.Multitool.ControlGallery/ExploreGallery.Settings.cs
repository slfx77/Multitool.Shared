// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.WinUI.Settings;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private Action<PreviewApp>? _showSettings;

    // Retain the gallery's one preference controller and cache, including when changing app on Settings.
    public SettingsView CreateSettings(ApplicationThumbnailCache cache)
    {
        var header = new TextBlock();
        _localization.Bind(header, TextBlock.TextProperty, "Gallery.Settings.Section");
        var note = Label("", "ExploreMetadataStyle");
        note.TextWrapping = TextWrapping.Wrap;
        _localization.Bind(note, TextBlock.TextProperty, "Gallery.Settings.SectionHelp");
        var backdrop = ViewerBackground();
        var audio = AudioPreferences();
        var preview = new StackPanel { Spacing = 10, Children = { backdrop, audio, note } };
        var ffmpeg = ToolLocation("FFmpeg", "FFmpeg", "Automatic · Folder with ffmpeg.exe and ffprobe.exe");
        var blender = ToolLocation("Blender", "Blender", "Automatic · Model conversion", ".exe");
        var tools = new StackPanel { Spacing = 12, Children = { ffmpeg, blender } };
        var toolsHeader = new TextBlock { Text = "External tools" };
        var documentPreferences = DocumentSettings();
        var appPreferences = new StackPanel { Children = { tools, documentPreferences } };
        _showSettings = app =>
        {
            bool documents = app == PreviewApp.Document;
            toolsHeader.Text = documents ? "Documents" : "External tools";
            documentPreferences.Visibility = documents ? Visibility.Visible : Visibility.Collapsed;
            tools.Visibility = documents ? Visibility.Collapsed : Visibility.Visible;
            backdrop.Visibility = app == PreviewApp.Bethesda ? Visibility.Visible : Visibility.Collapsed;
            audio.Visibility = app == PreviewApp.Neversoft ? Visibility.Visible : Visibility.Collapsed;
            blender.Visibility = app == PreviewApp.Oregon ? Visibility.Collapsed : Visibility.Visible;
        };
        _showSettings(_application);
        var view = new SettingsView(_localization, "Slfx77.Multitool.ControlGallery", _shell)
            .UseExploreLayout()
            .AddAppearance()
            .AddSection(new SettingsSection("Gallery.Settings.Section", header, preview))
            .AddLanguage()
            .AddThumbnailCache(cache)
            .AddSection(new SettingsSection("Gallery.ExternalTools", toolsHeader, appPreferences));
        _pages.Children.Add(view);
        return view;
    }

    private StackPanel AudioPreferences()
    {
        var volume = new Slider { Minimum = 0, Maximum = 100, Value = 75, StepFrequency = 1, Width = 174 };
        AutomationProperties.SetName(volume, "Player volume");
        AutomationProperties.SetAutomationId(volume, "Gallery.Audio.Volume");
        var value = Label("75%");
        value.MinWidth = 42;
        value.VerticalAlignment = VerticalAlignment.Center;
        volume.ValueChanged += (_, args) => value.Text = $"{args.NewValue:0}%";
        var name = Label("Player volume");
        name.VerticalAlignment = VerticalAlignment.Center;
        return new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Label("Audio · Proposed settings"),
                ToolBar(name, volume, value),
                ToolLocation("SoundFont", "MIDI SoundFont", "Instrument sounds for MIDI playback", ".sf2", ".sf3"),
                ToolLocation("FluidSynth", "FluidSynth", "MIDI playback library", ".dll")
            }
        };
    }

    private Grid ToolLocation(string id, string name, string hint, params string[] extensions)
    {
        var value = Label(hint, "ExploreMetadataStyle");
        value.TextWrapping = TextWrapping.Wrap;
        var error = Label("", "ExploreMetadataStyle");
        error.TextWrapping = TextWrapping.Wrap;
        error.Visibility = Visibility.Collapsed;
        var labels = new StackPanel { Children = { Label(name), value, error } };
        var choose = new Button { Content = "Browse…" };
        var reset = new Button { Content = "Reset", IsEnabled = false };
        AutomationProperties.SetName(choose, "Browse for " + name);
        AutomationProperties.SetName(reset, "Reset " + name);
        AutomationProperties.SetAutomationId(choose, "Gallery.Tools." + id);
        AutomationProperties.SetAutomationId(reset, "Gallery.Tools." + id + ".Reset");
        choose.Click += async (_, _) =>
        {
            choose.IsEnabled = false;
            try
            {
                bool folder = extensions.Length == 0;
                var path = folder ? await _picker.PickFolderAsync() : await _picker.PickFileAsync(extensions);
                if (_galleryClosing || string.IsNullOrEmpty(path)) return;
                if (folder && (!File.Exists(Path.Combine(path, "ffmpeg.exe")) ||
                    !File.Exists(Path.Combine(path, "ffprobe.exe"))))
                    throw new InvalidDataException("Choose a folder containing both ffmpeg.exe and ffprobe.exe.");
                if (!folder && (!File.Exists(path) ||
                    !extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)))
                    throw new InvalidDataException($"Choose an existing {string.Join(" or ", extensions)} file.");
                value.Text = path;
                reset.IsEnabled = true;
                error.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                if (_galleryClosing) return;
                error.Text = ex.Message;
                error.Visibility = Visibility.Visible;
            }
            finally { if (!_galleryClosing) choose.IsEnabled = true; }
        };
        reset.Click += (_, _) =>
        {
            value.Text = hint;
            reset.IsEnabled = false;
            error.Visibility = Visibility.Collapsed;
        };
        return PreferenceRow(labels, ToolBar(choose, reset), 390);
    }

    private static Grid PreferenceRow(FrameworkElement labels, FrameworkElement commands, double breakpoint)
    {
        var row = new Grid { ColumnSpacing = 12, RowSpacing = 6 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        commands.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(commands, 1);
        row.Children.Add(labels);
        row.Children.Add(commands);
        row.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < breakpoint;
            Grid.SetColumnSpan(labels, narrow ? 2 : 1);
            Grid.SetColumn(commands, narrow ? 0 : 1);
            Grid.SetColumnSpan(commands, narrow ? 2 : 1);
            Grid.SetRow(commands, narrow ? 1 : 0);
        };
        return row;
    }
}
