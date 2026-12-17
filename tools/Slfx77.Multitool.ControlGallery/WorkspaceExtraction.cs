// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The four tools' Extraction settings over the one shared panel. A run only counts; nothing is read or written.</summary>
internal static class WorkspaceExtraction
{
    internal static ExtractionPanel Create(LocalizationController localization, string tool)
    {
        var panel = new ExtractionPanel(localization, "Workspace.Extract");
        int files = tool switch { "nv" => 145, "ot" => 9, _ => 4 };
        panel.SetCount(ExtractionScope.Checked, files);
        panel.SetCount(ExtractionScope.Shown, tool switch { "nv" => 182198, "ot" => 1129, "jimmy" => 126, _ => 1531 });
        panel.SetCount(ExtractionScope.Opened, tool == "nv" ? 0 : 1);
        panel.SetCount(ExtractionScope.Container, 0);
        panel.Folder.BrowseRequested += (_, _) => panel.Folder.Path = @"C:\Users\Public\Documents\Export";
        switch (tool)
        {
            case "nv":
                panel.Add(new PanelSection("Archives", PanelRow.Check("Recursively extract archives", true)));
                panel.Add(new PanelSection("Textures", Converted("Convert textures", "PNG (highest mip only)", "DDS"), PanelRow.Check("Save texture atlas"), PanelRow.Check("Save mip levels individually")));
                panel.Add(new PanelSection("Audio", Converted("Convert audio", "WAV", "MP3", "FLAC"), PanelRow.Check("Export sequenced tracks as MIDI")));
                panel.Add(new PanelSection("Models", Converted("Convert meshes", "glTF (.glb)", "Blender (.blend)"), PanelRow.Check("Convert console meshes to PC format")));
                foreach (string option in new[] { "Replace existing files", "Put all files in one folder", "Verbose output" }) panel.AddOption(PanelRow.Check(option));
                break;
            case "jimmy":
                panel.Add(new PanelSection("Archives", PanelRow.Check("Expand OMT archives", true, "A container's pictures and sounds go into a folder named after it.")));
                panel.Add(new PanelSection("Textures", PanelRow.Entry("Format", WorkspaceTool.Text("PNG"))));
                panel.Add(new PanelSection("Models", PanelRow.Entry("Format", WorkspaceTool.Choice("GLB", "BLEND")), PanelRow.Entry("Scale", new TextBox { Text = "1" }),
                    PanelRow.Entry("Meters per unit", new TextBox { PlaceholderText = "Unknown" }), PanelRow.Check("Replace existing files"),
                    Commands(new Button { Content = "Convert" }, new Button { Content = "Export textures (.png)…" }, new Button { Content = "Prepare Blender package", IsEnabled = false })));
                panel.Add(new PanelSection("Source JSON", true, false, PanelRow.Check("Include native data"), PanelRow.Check("Replace existing JSON"), Commands(new Button { Content = "Save source JSON…" })));
                break;
            case "ot":
                var (current, change) = (WorkspaceTool.Text("Windows default"), new Button { Content = "Change…" });
                WorkspaceWindows.Opens(change, () => WorkspaceWindows.SoundBank(current.Text, name => current.Text = name));
                var bank = WorkspaceWindows.Beside(current, change);
                panel.Add(new PanelSection("Conversion", PanelRow.Entry("Convertible", WorkspaceTool.Text("9 of 9")), PanelRow.Entry("Output files", WorkspaceTool.Text("7 + 2 manifests")), PanelRow.Entry("MIDI sound bank", bank)));
                panel.AddOption(PanelRow.Check("Replace extracted originals"));
                panel.AddOption(PanelRow.Check("Replace converted files"));
                panel.AddCommand(new Button { Content = "Extract originals" });
                localization.Bind(panel.Extract, ContentControl.ContentProperty, "Workspace.ConvertFiles");
                break;
            default:
                panel.Add(new PanelSection("Textures", PanelRow.Check("Convert bitmaps to PNG", true), PanelRow.Check("Do not convert common formats", true, "Standard PNG and BMP files stay as they are.")));
                panel.Add(new PanelSection("Audio", PanelRow.Check("Convert audio to WAV", true), PanelRow.Entry("VAB rate", WorkspaceTool.Choice("Auto (detected)", "11,025 Hz", "22,050 Hz"))));
                panel.Add(new PanelSection("Models", PanelRow.Check("Export GLB", true), PanelRow.Check("Export Blend"), PanelRow.Check("Include animations", true)));
                panel.AddOption(PanelRow.Check("Create subfolders", true, "Existing files are skipped."));
                panel.Folder.Path = "THPS2 extracted";
                break;
        }
        var report = new Button { Content = "Conversion details", Visibility = Visibility.Collapsed };
        if (tool == "t2")
        {
            WorkspaceWindows.Opens(report, () => WorkspaceWindows.Conversion([.. Enumerable.Range(1, files).Select(i => $"file{i:000}.bmp")]));
            panel.AddCommand(report);
        }
        panel.Extract.Click += async (_, _) =>
        {
            string? folder = await panel.Folder.CaptureAsync(() => Task.FromResult<string?>(@"C:\Users\Public\Documents\Export"), () => true);
            if (folder is null) return;
            panel.SetRunning(true);
            (panel.Progress.Maximum, panel.Progress.Value) = (files, 0);
            for (int i = 1; i <= files; i++)
            {
                await Task.Delay(12);
                panel.Progress.Value = i;
                panel.Status.Text = $"{i:N0} of {files:N0} files";
            }
            panel.SetRunning(false);
            panel.Status.Text = $"{files:N0} files, 0 failed";
            report.Visibility = Visibility.Visible;
            panel.ShowResults(Enumerable.Range(1, files).Select(i => new ExtractionResult($"file{i:000}.bin  →  {folder}\\file{i:000}.bin", "Extracted")));
        };
        return panel;
    }

    private static ResponsiveCommandPanel Commands(params Button[] commands)
    {
        var panel = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap, Margin = new Thickness(0, WorkspaceMetrics.Gap, 0, 0) };
        foreach (var command in commands) panel.Children.Add(command);
        return panel;
    }

    // A conversion and its format, which only counts while the conversion is on.
    private static StackPanel Converted(string text, params string[] formats)
    {
        var check = PanelRow.Check(text);
        var format = WorkspaceTool.Choice(formats);
        format.IsEnabled = false;
        check.Click += (_, _) => format.IsEnabled = check.IsChecked == true;
        return new StackPanel { Spacing = WorkspaceMetrics.Gap, Children = { check, PanelRow.Entry("Format", format) } };
    }
}
