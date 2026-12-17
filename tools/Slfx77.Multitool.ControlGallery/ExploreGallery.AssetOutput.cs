// SPDX-License-Identifier: 0BSD

using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record AssetWrite(Asset File, string Path, string Format, int? Level = null,
        bool Atlas = false, string? Note = null);

    private sealed class AssetRun(string destination)
    {
        public string Destination { get; } = destination;
        public List<string> Rows { get; } = [];
        public string Summary { get; set; } = "";
    }

    private static StackPanel AssetRunResults(AssetRun run)
    {
        var rows = AssetResultList("Assets.Extract.Results");
        foreach (var row in run.Rows) rows.Items.Add(Label(row));
        var summary = Label(run.Summary, "BodyStrongTextBlockStyle");
        AutomationProperties.SetAutomationId(summary, "Assets.Extract.Summary");
        return Column(summary, Label(run.Destination, "ExploreMetadataStyle"), rows);
    }

    private void ArchiveOutput(AssetInspectorView panel, ArchiveAssets source, Func<AssetWrite[]> plan)
    {
        var destination = Label(_assetDestination ?? "Select an output folder", "ExploreMetadataStyle");
        destination.IsTextSelectionEnabled = true;
        AutomationProperties.SetAutomationId(destination, "Assets.Extract.Destination");
        var settings = new StackPanel { Spacing = 10 };
        while (panel.Body.Children.Count > 0)
        {
            var child = panel.Body.Children[0];
            panel.Body.Children.RemoveAt(0);
            settings.Children.Add(child);
        }
        var options = new ContentControl { Content = settings, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        panel.Body.Children.Add(options);
        var change = new Button { Content = _assetDestination == null ? "Choose folder…" : "Change folder…" };
        AutomationProperties.SetAutomationId(change, "Assets.Extract.ChangeDestination");
        panel.AddSection("Destination", Column(destination, change), true);
        var status = Label("Existing files are skipped.", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(status, "Assets.Extract.Status");
        var progress = new ProgressBar { Minimum = 0, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(progress, "Assets.Extract.Progress");
        var results = new StackPanel();
        if (_previousRun != null) results.Children.Add(AssetRunResults(_previousRun));
        var save = new Button { Content = "Extract selected" };
        var cancel = Command("Cancel", () => _assetOutput?.Cancel());
        save.Style = StyleFor("AccentButtonStyle");
        AutomationProperties.SetAutomationId(save, "Assets.Extract");
        AutomationProperties.SetAutomationId(cancel, "Assets.Extract.Cancel");
        cancel.Visibility = Visibility.Collapsed;
        change.Click += (_, _) => Begin(false);
        save.Click += (_, _) => Begin(true);
        panel.Body.Children.Add(ToolBar(save, cancel));
        panel.Body.Children.Add(progress);
        panel.Body.Children.Add(status);
        panel.Body.Children.Add(results);

        void Begin(bool extract)
        {
            if (_assetOutput != null) return;
            _savingAssets = RunAsync(extract);
        }

        async Task RunAsync(bool extract)
        {
            using var owner = _assetOutput = new CancellationTokenSource();
            var token = owner.Token;
            AssetRun? run = null;
            int saved = 0, skipped = 0, failed = 0;
            string outcome = "Complete";
            save.IsEnabled = change.IsEnabled = false;
            cancel.Visibility = Visibility.Visible;
            try
            {
                // Freeze the request before the picker yields, including every filename and per-kind choice.
                AssetWrite[] outputs = extract ? plan() : [];
                if (!extract || _assetDestination == null)
                {
                    string? folder = await _picker.PickFolderAsync();
                    token.ThrowIfCancellationRequested();
                    if (folder == null) return;
                    destination.Text = _assetDestination = folder;
                    change.Content = "Change folder…";
                }
                if (!extract) return;
                options.IsEnabled = false;
                run = new AssetRun(_assetDestination);
                var live = AssetResultList("Assets.Extract.Results");
                results.Children.Clear();
                results.Children.Add(live);
                progress.Maximum = outputs.Length;
                progress.Value = 0;
                progress.Visibility = Visibility.Visible;
                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < outputs.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var output = outputs[i];
                    status.Text = $"Extracting {i + 1} of {outputs.Length} · {output.File.DisplayName}";
                    string result;
                    try
                    {
                        if (!paths.Add(output.Path)) throw new IOException("Duplicate output path");
                        var bytes = await Task.Run(() => ArchiveOutputBytes(source, output, token), token);
                        token.ThrowIfCancellationRequested();
                        if (await SaveOriginalAsync(run.Destination, output.Path, bytes, false, token))
                        {
                            saved++;
                            result = "Written";
                        }
                        else
                        {
                            skipped++;
                            result = "Skipped · file already exists";
                        }
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        failed++;
                        result = "Failed · " + error.Message;
                    }
                    run.Rows.Add(output.Path + "\n" + result);
                    live.Items.Add(Label(run.Rows[^1]));
                    progress.Value = i + 1;
                }
            }
            catch (OperationCanceledException) { outcome = "Canceled"; }
            catch (Exception error) { outcome = error.Message; }
            finally
            {
                _assetOutput = null;
                save.IsEnabled = change.IsEnabled = true;
                cancel.Visibility = progress.Visibility = Visibility.Collapsed;
                options.IsEnabled = true;
                if (run != null)
                {
                    run.Summary = $"{outcome} · {saved} written · {skipped} skipped · {failed} failed";
                    if (ReferenceEquals(source, _assetSource)) _previousRun = run;
                    results.Children.Clear();
                    results.Children.Add(AssetRunResults(run));
                    status.Text = "Existing files are skipped.";
                }
                else if (outcome != "Complete") status.Text = outcome;
                ShowExport();
            }
        }
    }

    private static ReadOnlyMemory<byte> ArchiveOutputBytes(ArchiveAssets source, AssetWrite item, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var member = item.File.Member ?? throw new InvalidDataException("The member has no source bytes.");
        return item.Format switch
        {
            "Original" => source.Data.AsMemory(member.Start, member.Length),
            "Source" when member.Source != null => Encoding.UTF8.GetBytes(member.Source),
            "VM listing" when member.Listing != null => Encoding.UTF8.GetBytes(member.Listing),
            "DDS" or "PNG" when member.HasTexture => AssetTextureBytes(member, source.Data, item, token),
            _ => throw new NotSupportedException($"Cannot export {member.Name} as {item.Format}.")
        };
    }
}
