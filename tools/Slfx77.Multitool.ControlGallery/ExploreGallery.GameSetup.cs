// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record SetupChoice(string Folder, bool Restore, int Steps, string Wrapper, string Hook, bool Force);
    private sealed record SetupOutcome(string File, string Action, string Detail, Action? Change = null);

    private IEnumerable<SetupOutcome> PlanSetup(SetupChoice choice, Dictionary<string, string> files)
    {
        if (choice.Restore || choice.Steps != 2)
        {
            foreach (var name in _operations.Executables)
            {
                if (!files.TryGetValue(name, out var version)) continue;
                var original = name + ".orig";
                if (choice.Restore)
                {
                    if (version != "Retail" && files.TryGetValue(original, out var backup))
                        yield return new(name, "Restored", "From " + original, () => files[name] = backup);
                    else yield return version == "Retail" ? new(name, "Already done", "Retail build") : new(name, "Skipped", "No original backup");
                }
                else if (version == "Patched") yield return new(name, "Already done", "Previously configured");
                else if (version == "Unknown" && !choice.Force)
                {
                    yield return new(name, "Error", "Unrecognized executable build");
                    yield break;
                }
                else yield return new(name, "Patched", "Original backup retained", () => {
                    files.TryAdd(original, version);
                    files[name] = "Patched";
                });
            }
        }
        if (choice.Restore)
        {
            foreach (var name in _operations.Configuration.Concat(["ddraw.dll", "dinput8.dll"]))
                yield return files.ContainsKey(name) ? new(name, "Removed", "Installed support file", () => files.Remove(name)) : new(name, "Skipped", "File absent");
            yield break;
        }
        foreach (var (key, name, path) in new[] { ("wrapper", "ddraw.dll", choice.Wrapper), ("hook", "dinput8.dll", choice.Hook) })
        {
            if (path.Length > 0)
            {
                var source = Path.GetFileName(path);
                if (files.ContainsKey(name) && !choice.Force) yield return new(name, "Skipped", "Existing support file kept");
                else if (!_operations.Components[key].Contains(source, StringComparer.OrdinalIgnoreCase))
                {
                    yield return new(name, "Error", "Choose a component included in the demo.");
                    yield break;
                }
                else yield return new(name, "Installed", source, () => files[name] = "Installed");
            }
            else if (choice.Steps == 0 && !files.ContainsKey(name)) yield return new(name, "Missing component", "Optional file not supplied");
        }
        if (choice.Steps == 1) yield break;
        foreach (var name in _operations.Configuration)
            yield return files.ContainsKey(name) && !choice.Force ? new(name, "Skipped", "Existing file kept") :
                new(name, "Written", "Default configuration", () => files[name] = "Installed");
    }

    private FrameworkElement SetupSample()
    {
        var view = Workspace("GameSetup", "Setup options", "Game setup results", .7, hasInspector: false);
        var installations = _operations.Installations.ToDictionary(i => i.Folder, i => new Dictionary<string, string>(i.Files), StringComparer.OrdinalIgnoreCase);
        var folder = new TextBox { Text = _operations.Installations[0].Folder };
        AutomationProperties.SetAutomationId(folder, "Operation.Setup.Folder");
        var browse = SampleBrowse("Operation.Setup.Browse", "Choose game folder", _operations.Installations.Select(i =>
            (i.Title, (Action)(() => folder.Text = i.Folder))));
        var mode = Options("Operation.Setup.Mode", "Action", ["Apply setup", "Restore installation"]);
        var steps = Options("Operation.Setup.Steps", "Selected steps", ["Complete setup", "Disc check only", "Launcher/configuration only"]);
        mode.Header = "Action"; steps.Header = "Selected steps";
        var wrapper = new TextBox { PlaceholderText = "Optional" };
        var hook = new TextBox { PlaceholderText = "Optional" };
        Grid Component(string key, string label, TextBox input)
        {
            var entries = _operations.Components[key].Select(s => (s, (Action)(() => input.Text = s)))
                .Append(("Clear selection", (Action)(() => input.Text = "")));
            return PathField(label, input, SampleBrowse("Operation.Setup." + key, "Choose " + key + " file", entries));
        }
        var force = new CheckBox { Content = "Force unknown builds and replace existing support files" };
        var options = Column(steps, Component("wrapper", "DDrawCompat ZIP or ddraw.dll", wrapper),
            Component("hook", "JimmyHook dinput8.dll", hook), force);
        var hint = Label("", "ExploreMetadataStyle");
        var preview = new Button { Content = "Preview changes" };
        var apply = new Button { Style = StyleFor("AccentButtonStyle") };
        var cancel = Command("Cancel", _operationPlayback.Cancel);
        AutomationProperties.SetAutomationId(preview, "Operation.Setup.Preview");
        AutomationProperties.SetAutomationId(apply, "Operation.Setup.Apply");
        AutomationProperties.SetAutomationId(cancel, "Operation.Setup.Cancel");
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        commands.Children.Add(preview); commands.Children.Add(apply);
        var form = new ContentControl {
            Content = Column(PathField("Installed game folder", folder, browse), mode, options, hint, commands),
            IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        view.BrowserContent = Scroll(form);
        var rows = new OperationRows();
        var table = OperationTable("Operation.Setup.Outcomes", ["File", "Outcome", "Detail"], rows, row => row.Cells, out _);
        var summary = Label("Preview the selected steps to see their file outcomes.", "ExploreMetadataStyle");
        var status = Label("", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(status, "Operation.Setup.Status");
        var progress = new ProgressBar { IsIndeterminate = true };
        view.PreviewHeader = Label("Jimmy Neutron: Boy Genius · Game setup", "ExploreSectionHeadingStyle");
        view.PreviewContent = JobLayout(summary, table, Column(progress, status, cancel));
        SetupChoice? reported = null;
        SetupChoice Choice() => new(folder.Text.Trim(), mode.SelectedIndex == 1, steps.SelectedIndex, wrapper.Text.Trim(), hook.Text.Trim(), force.IsChecked == true);
        void RefreshControls()
        {
            bool restore = mode.SelectedIndex == 1;
            options.Visibility = restore ? Visibility.Collapsed : Visibility.Visible;
            apply.Content = restore ? "Restore installation" : "Apply setup";
            hint.Text = restore ? "Restore from .orig backups and remove installed support files. Backups are kept." :
                "Try changes on the sample installation. File changes last for this gallery session.";
            form.IsEnabled = !_operationPlayback.Running;
            preview.IsEnabled = apply.IsEnabled = folder.Text.Trim().Length > 0;
            progress.Visibility = cancel.Visibility = _operationPlayback.Running ? Visibility.Visible : Visibility.Collapsed;
            if (reported is not null && !_operationPlayback.Running && Choice() != reported)
                status.Text = "Options changed. Preview to update the file outcomes.";
        }
        void Run(bool dry)
        {
            var request = Choice();
            reported = request;
            var results = new List<string[]>();
            int changed = 0;
            string title = dry ? "Planned setup changes" : "Game setup results";
            view.PreviewHeader = Label(title, "ExploreSectionHeadingStyle");
            void UpdateSummary() => summary.Text = $"{request.Folder} · {mode.SelectedItem} · {changed} changed files";
            UpdateSummary();
            rows.Set(results);
            if (!installations.TryGetValue(request.Folder, out var files))
            {
                status.Text = "Choose a game folder included in the demo.";
                return;
            }
            status.Text = dry ? "Previewing changes…" : "Updating the sample installation…";
            IEnumerable<Action> RunSteps()
            {
                foreach (var outcome in PlanSetup(request, files))
                    yield return () => {
                        string action = outcome.Action;
                        if (outcome.Change is { } change)
                        {
                            if (dry) action = "Would be " + action.ToLowerInvariant();
                            else { change(); changed++; }
                        }
                        results.Add([outcome.File, action, outcome.Detail]);
                        rows.Set(results);
                        UpdateSummary();
                    };
            }
            _operationPlayback.Start(RunSteps(), canceled => {
                status.Text = canceled ? $"Canceled · {changed} completed file changes retained." :
                    results.LastOrDefault()?[1] == "Error" ? "Stopped · review the file outcome." :
                    dry ? "Preview complete · 0 files changed." : $"Finished · {changed} files changed in the sample installation.";
                RefreshControls();
            }, dry ? 65 : 190);
            RefreshControls();
        }
        mode.SelectionChanged += (_, _) => RefreshControls();
        steps.SelectionChanged += (_, _) => RefreshControls();
        foreach (var input in new[] { folder, wrapper, hook }) input.TextChanged += (_, _) => RefreshControls();
        force.Click += (_, _) => RefreshControls();
        preview.Click += (_, _) => Run(true);
        apply.Click += (_, _) => Run(false);
        RefreshControls();
        return view;
    }
}
