// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private Task _repackWork = Task.CompletedTask;
    private CancellationTokenSource? _repackJob;

    private FrameworkElement RepackerSample(BrowserWorkspace view, ToolCatalog data, Dictionary<string, CheckBox> options)
    {
        var pack = PrivateModel<RepackIndex>("bethesda-repack/index");
        var pc = PrivateModel<ReviewPack<BethesdaPack>>("bethesda-archives/index");
        var misc = pc?.Sources.FirstOrDefault(s => s.Name == "Fallout - Misc.bsa");
        if (pack == null || pc == null || misc == null) { return MissingModel(); }
        var source = Options("Repack.Source", "Source", data.Installs.Select(i => i.Title).ToArray());
        source.Header = "Source";
        var output = Options("Repack.Output", "Output", ["Review / New Vegas", "Review / Test build"]);
        output.Header = "Output";
        var ffmpeg = Options("Repack.FFmpeg", "FFmpeg", ["Available", "Missing"]);
        ffmpeg.Header = "FFmpeg";
        var donor = Options("Repack.Donor", "PC menu donor",
            ["None · Xbox only", "PC / Data", "PC / Data / Fallout - Misc.bsa", "PC / Data / menus"]);
        donor.Header = "PC menu donor";
        var section = new SelectorBar();
        AutomationProperties.SetAutomationId(section, "Repack.View");
        foreach (string title in new[] { "Categories", "Menu files", "INI changes" })
        {
            section.Items.Add(new SelectorBarItem { Text = title });
        }
        section.SelectedItem = section.Items[0];
        var profile = options["UpdateUserIni"];
        profile.Content = Label("Update sample Fallout.ini and keep a backup");
        AutomationProperties.SetName(profile, "Update sample Fallout.ini and keep a backup");
        ToolTipService.SetToolTip(profile, "Uses a copy of the shipped PC default INI inside the review ZIP.");
        var categories = Column();
        var details = Column();
        var status = Label("", "ExploreMetadataStyle");
        var validation = Label("", "BodyStrongTextBlockStyle");
        var note = Label("", "ExploreMetadataStyle");
        var dependencies = Label("", "ExploreMetadataStyle");
        var archiveList = Column();
        var expand = new Expander { Content = archiveList, IsExpanded = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        var groups = new Dictionary<string, (CheckBox Box, string[] Files)>();
        var archives = new Dictionary<string, CheckBox>();
        var files = new List<RepackFile>();
        var save = SaveSample("Save repack plan", "repack-plan.json", status, () =>
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                source = source.SelectedItem,
                output = output.SelectedItem,
                donor = donor.SelectedItem,
                ffmpeg = ffmpeg.SelectedItem,
                options = new { UpdateUserIni = profile.IsEnabled && profile.IsChecked == true },
                files = Selected(),
                processBsa = Selected().GetValueOrDefault("BSA archives", []).Length > 0,
                warnings = note.Text,
                preview = files.Select(f => new { f.Path, f.Kind }),
                dependencies = dependencies.Text
            }));
        var run = new Button { Content = "Export review ZIP" };
        var cancel = new Button { Content = "Cancel", IsEnabled = false };
        AutomationProperties.SetAutomationId(run, "Repack.ExportReview");
        var filter = new TextBox { PlaceholderText = "Find a menu" };
        var kind = Options("Repack.MenuSource", "Menu source",
            ["All sources", "Xbox", "Xbox fallback", "PC replacement", "PC addition"]);
        var results = new ListView { MaxHeight = 640, SelectionMode = ListViewSelectionMode.Single };
        var single = new Button { Content = "Save selected menu", IsEnabled = false };
        var visible = Label("", "ExploreMetadataStyle");
        var matches = Array.Empty<RepackFile>();
        void SelectedMenu() => single.IsEnabled = _repackJob == null && results.SelectedIndex >= 0;
        results.SelectionChanged += (_, _) => SelectedMenu();
        single.Click += (_, _) =>
        {
            int index = results.SelectedIndex;
            if (index >= 0 && index < matches.Length) { _repackWork = ExportAsync(matches[index]); }
        };
        void Filter()
        {
            matches = files.Where(f => f.Member != null &&
                    (kind.SelectedIndex == 0 || f.Kind == kind.SelectedItem as string) &&
                    f.Path.Contains(filter.Text, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToArray();
            results.SelectedIndex = -1;
            results.ItemsSource = matches.Select(f => $"{f.Path}   ·   {f.Kind}   ·   {f.Member!.Length:N0} B").ToArray();
            visible.Text = $"{matches.Length} of {files.Count(f => f.Member != null)} menu files";
            SelectedMenu();
        }
        filter.TextChanged += (_, _) => Filter();
        kind.SelectionChanged += (_, _) => Filter();
        Dictionary<string, string[]> Selected() => groups.Where(g => g.Value.Box.IsChecked == true)
            .ToDictionary(g => g.Key, g => g.Key == "BSA archives"
                ? archives.Where(a => a.Value.IsChecked == true).Select(a => a.Key).ToArray() : g.Value.Files);

        void Sync()
        {
            var item = data.Installs[source.SelectedIndex];
            var build = pack.Sources.FirstOrDefault(b => b.Title == item.Title);
            var selection = Selected();
            bool menus = selection.ContainsKey("Interface menus");
            bool ini = selection.ContainsKey("INI configuration");
            var selected = selection.GetValueOrDefault("BSA archives", []);
            bool usePc = donor.SelectedIndex is 1 or 2;
            bool busy = _repackJob != null;
            donor.IsEnabled = menus && !busy;
            profile.IsEnabled = ini && !busy;
            int count = selection.Values.Sum(items => items.Length);
            int tracks = selection.GetValueOrDefault("Music files", []).Length;
            int embedded = build?.Archives.Where(a => selected.Contains(a.Name)).Sum(a => a.Xma) ?? 0;
            bool audio = tracks + embedded > 0 && ffmpeg.SelectedIndex != 0;
            dependencies.Text = $"{tracks:N0} music tracks · {embedded:N0} archived XMA files" +
                (audio ? "\nFFmpeg is required for the selected audio." : "");
            expand.Header = $"BSA archives · {selected.Length} of {archives.Count}";
            expand.Visibility = selection.ContainsKey("BSA archives") ? Visibility.Visible : Visibility.Collapsed;
            files = build == null ? [] : RepackFiles(pack, build, misc, menus, usePc, ini, profile.IsChecked == true);
            bool valid = build != null && item.Xex && item.Esm;
            status.Text = valid ? $"{count:N0} source files selected · {files.Count} review files" : "Choose an Xbox 360 installation.";
            save.IsEnabled = !busy && valid && count > 0;
            run.IsEnabled = !busy && valid && files.Count > 0;
            cancel.IsEnabled = busy;
            source.IsEnabled = output.IsEnabled = section.IsEnabled = ffmpeg.IsEnabled = categories.IsHitTestVisible = !busy;
            foreach (var tick in groups.Values) { tick.Box.IsEnabled = tick.Files.Length > 0 && !busy; }
            foreach (var tick in archives.Values) { tick.IsEnabled = !busy; }
            details.Children.Clear();
            categories.Visibility = section.SelectedItem == section.Items[0] && valid ? Visibility.Visible : Visibility.Collapsed;
            note.Text = "";
            if (build == null || !valid) { return; }
            var notices = new List<string>();
            int fallback = files.Count(f => f.Kind == "Xbox fallback");
            int missing = pack.Absent.Count(path => !files.Any(f => f.Path.Equals("Data/" + path, StringComparison.OrdinalIgnoreCase)));
            if (menus && donor.SelectedIndex == 3)
            {
                notices.Add("The menus folder has no Fallout - Misc.bsa. Choose PC Data or the archive itself.");
            }
            if (fallback > 0)
            {
                notices.Add($"{fallback} incompatible menus · {missing} PC menus missing. Choose PC Data or Fallout - Misc.bsa.");
            }
            if (ini && selected.Length < archives.Count)
            {
                notices.Add("The INI includes all source archives, even unchecked ones.");
            }
            if (selection.ContainsKey("BSA archives") && selected.Length == 0)
            {
                notices.Add("Turn off BSA archives to skip them in the desktop repacker. An empty filter processes all archives.");
            }
            note.Text = string.Join("\n", notices);
            if (section.SelectedItem == section.Items[1])
            {
                details.Children.Add(Label(menus ? $"{files.Count(f => f.Member != null)} menu files · " +
                    $"{files.Count(f => f.Kind == "PC replacement")} PC replacements · " +
                    $"{files.Count(f => f.Kind == "PC addition")} PC additions" : "Select Interface menus to include them."));
                if (menus)
                {
                    details.Children.Add(filter);
                    details.Children.Add(kind);
                    details.Children.Add(visible);
                    details.Children.Add(results);
                    details.Children.Add(single);
                    Filter();
                }
            }
            if (section.SelectedItem == section.Items[2])
            {
                if (!ini) { details.Children.Add(Label("Select INI configuration to include it.")); }
                else
                {
                    foreach (var file in files.Where(f => f.Content != null))
                    {
                        var download = new Button { Content = "Save " + file.Path, IsEnabled = !busy };
                        download.Click += (_, _) => _repackWork = ExportAsync(file);
                        details.Children.Add(download);
                    }
                    void Changes(string title, string before, bool convert)
                    {
                        details.Children.Add(Label(title, "BodyStrongTextBlockStyle"));
                        var after = ReviewIni(before, item.Archives, convert).Split('\n');
                        int i = 0;
                        foreach (string line in before.Split('\n'))
                        {
                            string next = after[i++].TrimEnd('\r');
                            if (next == line.TrimEnd('\r')) { continue; }
                            details.Children.Add(Label(line, "ExploreMetadataStyle"));
                            details.Children.Add(Label(next));
                        }
                    }
                    Changes("Fallout_default.ini", build.Ini, true);
                    if (profile.IsChecked == true) { Changes("Profile sample · Fallout.ini", pack.Profile, false); }
                }
            }
        }

        void Open()
        {
            categories.Children.Clear();
            archiveList.Children.Clear();
            groups.Clear();
            archives.Clear();
            var item = data.Installs[source.SelectedIndex];
            var build = pack.Sources.FirstOrDefault(s => s.Title == item.Title);
            validation.Text = !item.Xex ? "default.xex missing" : !item.Esm ? "FalloutNV.esm missing" : "Valid Xbox 360 installation";
            if (build != null && item.Xex && item.Esm)
            {
                void Group(string caption, string[] entries)
                {
                    var tick = ToolCheck($"{caption} · {entries.Length}", entries.Length != 0);
                    groups.Add(caption, (tick, entries));
                    tick.Click += (_, _) => Sync();
                    categories.Children.Add(tick);
                }
                Group("Video files", item.Video);
                Group("Music files", item.Music);
                Group("BSA archives", item.Archives);
                foreach (var archive in build.Archives)
                {
                    var tick = ToolCheck($"{archive.Name} · {archive.Count:N0} files", true);
                    archives.Add(archive.Name, tick);
                    tick.Click += (_, _) => Sync();
                    archiveList.Children.Add(tick);
                    archiveList.Children.Add(Label($"{archive.Xma:N0} XMA · {archive.Ddx:N0} DDX · {archive.Models:N0} models and animations",
                        "ExploreMetadataStyle"));
                }
                var all = new Button { Content = "Select all" };
                var clear = new Button { Content = "Clear" };
                void SetArchives(bool value)
                {
                    if (_repackJob != null) { return; }
                    foreach (var box in archives.Values) { box.IsChecked = value; }
                    Sync();
                }
                all.Click += (_, _) => SetArchives(true);
                clear.Click += (_, _) => SetArchives(false);
                archiveList.Children.Insert(0, ToolBar(all, clear));
                categories.Children.Add(expand);
                Group("Interface menus", item.Menus);
                Group("ESM master files", item.Masters);
                Group("ESP plugin files", item.Plugins);
                Group("INI configuration", item.Ini);
            }
            Sync();
        }

        async Task ExportAsync(RepackFile? individual = null)
        {
            if (_repackJob != null) { return; }
            using var job = _repackJob = CancellationTokenSource.CreateLinkedTokenSource(_toolLifetime.Token);
            Sync();
            List<RepackFile> chosen = individual == null ? files : [individual];
            string result;
            try
            {
                var progress = new Progress<string>(text => { if (_repackJob == job) { status.Text = text; } });
                await SaveRepackOutputAsync(pack, pc, chosen, individual != null, progress, job.Token);
                result = individual == null ? $"Saved {chosen.Count} files in the review ZIP." : "Saved " + individual.Path;
            }
            catch (OperationCanceledException) { result = "Export canceled."; }
            catch (Exception error) { result = error.Message; }
            finally { _repackJob = null; }
            if (!_toolLifetime.IsCancellationRequested) { Sync(); status.Text = result; }
        }
        source.SelectionChanged += (_, _) => Open();
        section.SelectionChanged += (_, _) => Sync();
        donor.SelectionChanged += (_, _) => Sync();
        ffmpeg.SelectionChanged += (_, _) => Sync();
        profile.Click += (_, _) => Sync();
        run.Click += (_, _) => _repackWork = ExportAsync();
        cancel.Click += (_, _) => _repackJob?.Cancel();
        view.BrowserContent = JobLayout(Column(source, output, validation, section),
            Scroll(Column(categories, details)), Column(status, ToolBar(save, run, cancel)));
        view.InspectorContent = Scroll(Column(ffmpeg, dependencies, donor, profile, note,
            Label("The ZIP includes menus and settings only. Profile changes use the shipped PC defaults in an isolated sample.",
                "ExploreMetadataStyle")));
        Open();
        return view;
    }
}
