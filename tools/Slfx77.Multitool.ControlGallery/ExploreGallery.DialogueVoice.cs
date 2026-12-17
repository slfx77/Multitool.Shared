// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Only the conversation and response ID come from the sample. File choices
    // illustrate the workflow without opening an archive or playing game audio.
    private static StackPanel ConversationVoice(GoodspringsVariant shown, int index, bool greeting)
    {
        const string owner = "FalloutNV.esm", other = "DeadMoney.esm", voice = "femalevoice01";
        string prefix = greeting ? "harbortalk_greeting_" : "harbortalk_topic_";
        string file = $"{prefix}{shown.Info.ToLowerInvariant()}_{index + 1}.ogg";
        var title = Label("", "BodyStrongTextBlockStyle");
        var summary = Label("", "ExploreMetadataStyle");
        var language = Options("Dialogue.Language", "Voice language", ["English", "French"]);
        var plugins = new[] { owner, other, "OldWorldBlues.esm" }
            .Select(p => new CheckBox { Content = p, IsChecked = p == owner }).ToArray();
        var choose = new Expander { Content = Column(plugins), HorizontalAlignment = HorizontalAlignment.Stretch };
        var loose = new CheckBox { Content = "Include a loose file" };
        var find = new Button { Content = "Find audio", HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetAutomationId(find, "Dialogue.FindAudio");
        var recording = Options("Dialogue.Recording", "Voice recording", ["Choose a file"]);
        var path = Label("", "ExploreMetadataStyle");
        var matches = Column(Label("Recording"), recording, path);
        var fields = Column(ExplorePropertyRow.Text("INFO", $"{shown.Info} · {index + 1} of {shown.Lines.Length}"),
            ExplorePropertyRow.Text("Voice type", voice), ExplorePropertyRow.Text("Owner", owner),
            Label("Language"), language, choose, loose, find, matches,
            Label("Sample sources only. This review does not search your files.", "ExploreMetadataStyle"));
        var proof = new Expander { Header = "Source details", Content = fields, HorizontalAlignment = HorizontalAlignment.Stretch };
        var preview = SilentResponse(Math.Clamp(shown.Lines[index].Length / 14d, 2.4, 9), out var reset);
        var panel = Column(title, summary, preview, proof);
        bool changing = false;
        bool Owned() => plugins[0].IsChecked == true;
        void Report(string status, string text)
        {
            title.Text = "Dialogue audio · " + status;
            summary.Text = text;
        }
        void Clear()
        {
            reset();
            preview.Visibility = matches.Visibility = Visibility.Collapsed;
            path.Text = "";
            choose.Header = $"Plugins · {plugins.Count(p => p.IsChecked == true)} of {plugins.Length} checked";
            Report("Search changed", plugins.Any(p => p.IsChecked == true)
                ? "Choose Find audio to update this response." : "Check at least one plugin to search.");
        }
        void SelectRecording()
        {
            reset();
            preview.Visibility = Visibility.Collapsed;
            path.Text = "";
            if (recording.SelectedIndex < 1)
            {
                if (Owned()) { Report("Choose a file", "Two sources match this speaker. Select the recording to preview."); }
                else { Report("Other plugin", "The owner is unchecked. Same-ID files in another plugin belong to other lines."); }
                return;
            }
            if (Owned()) { Report("Matched", $"Mira Holloway · {recording.SelectedItem}"); }
            else { Report("Other plugin", "This example has the same ID in another plugin. It belongs to a different line."); }
            path.Text = $@"sound\voice\{(Owned() ? owner : other)}\{voice}\{file}";
            preview.Visibility = Visibility.Visible;
        }
        void Search()
        {
            Clear();
            if (!plugins.Any(p => p.IsChecked == true)) { Report("No plugins", "Check at least one plugin to search."); return; }
            if (language.SelectedIndex == 1) { Report("Missing", "No French voice archive in this sample. Choose English and find audio again."); return; }
            if (!Owned() && plugins[1].IsChecked != true) { Report("Missing", "No recording in the checked voice folders."); return; }
            var sources = new List<string> { "Choose a file", Owned() ? "Voice archive" : other + " · Other line" };
            if (Owned() && loose.IsChecked == true) { sources.Add("Loose file"); }
            changing = true;
            recording.ItemsSource = sources;
            recording.SelectedIndex = Owned() && sources.Count == 2 ? 1 : 0;
            changing = false;
            matches.Visibility = Visibility.Visible;
            SelectRecording();
        }
        language.SelectionChanged += (_, _) => Clear();
        foreach (var item in plugins.Append(loose)) { item.Click += (_, _) => Clear(); }
        find.Click += (_, _) => Search();
        recording.SelectionChanged += (_, _) => { if (!changing) { SelectRecording(); } };
        Search();
        return panel;
    }

    private static StackPanel SilentResponse(double duration, out Action reset)
    {
        var strip = new Canvas { Height = 48 };
        AutomationProperties.SetName(strip, "Illustrative waveform");
        var play = new Button { Content = "Play" };
        var seek = new Slider { Minimum = 0, Maximum = duration, StepFrequency = .01 };
        AutomationProperties.SetName(seek, "Preview position");
        var loop = new CheckBox { Content = "Loop" };
        var time = Label($"0:00 / 0:{(int)duration:00}", "ExploreMetadataStyle");
        var panel = Column(strip, seek, ToolBar(play, time, loop), Label("Silent timing preview", "ExploreMetadataStyle"));
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        void Pause() { timer.Stop(); play.Content = "Play"; }
        reset = () => { Pause(); seek.Value = 0; };
        strip.SizeChanged += (_, _) =>
        {
            strip.Children.Clear();
            if (!Application.Current.Resources.TryGetValue("ExploreAccentBrush", out var accent) || accent is not Brush brush) { return; }
            for (int x = 0; x < strip.ActualWidth - 1; x += 3)
            {
                double t = x / strip.ActualWidth;
                double height = 3 + 36 * Math.Abs(Math.Sin(t * 12 + duration) * Math.Sin(t * 39 + .4 * duration));
                var bar = new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 2, Height = height, Fill = brush };
                Canvas.SetLeft(bar, x); Canvas.SetTop(bar, (strip.Height - height) / 2);
                strip.Children.Add(bar);
            }
        };
        seek.ValueChanged += (_, _) => time.Text = $"0:{(int)seek.Value:00} / 0:{(int)duration:00}";
        panel.Unloaded += (_, _) => Pause();
        timer.Tick += (_, _) =>
        {
            if (seek.Value + .05 < duration) { seek.Value += .05; }
            else if (loop.IsChecked == true) { seek.Value = 0; }
            else { seek.Value = duration; Pause(); }
        };
        play.Click += (_, _) =>
        {
            if (timer.IsEnabled) { Pause(); return; }
            if (seek.Value >= duration) { seek.Value = 0; }
            play.Content = "Pause"; timer.Start();
        };
        return panel;
    }
}
