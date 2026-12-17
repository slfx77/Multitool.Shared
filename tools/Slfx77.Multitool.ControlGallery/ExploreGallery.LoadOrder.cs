// SPDX-License-Identifier: 0BSD
using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.ControlGallery;

// The file choices and order rules belong to the Bethesda sample. The toolbar,
// dialog, list and responsive command layout are supplied by Shared and WinUI.
internal sealed partial class ExploreGallery
{
    private sealed record SamplePlugin(string Id, string File, string[] Masters, long Bytes, int Records,
        Dictionary<string, int> Types);

    private sealed record DuplicateGroup(string Owner, string[] Files, int Count, OrderRecord[]? Records = null);
    private sealed record OrderRecord(string Local, string Type, PhysicalVersion[] Versions);
    private sealed record PhysicalVersion(long Offset, uint Flags, string Editor, bool Onam);
    private sealed record PluginCatalog(SamplePlugin[] Plugins, DuplicateGroup[] Overlaps, NewForm[]? Mapping = null);
    private sealed record NewForm(string File, string Stored, string Editor);
    private sealed record PluginSelection(string? Primary, string[] Files, string Csv = "");
    private sealed record OrderPreview(string Message, bool Valid, string[]? Order = null, string[]? Missing = null);
    private PluginCatalog? _plugins;
    private PluginSelection _exploreOrder = new("FalloutNV.esm", []);
    private AppBarButton? _orderCommand;
    private ContentDialog? _orderDialog;

    private PluginCatalog? Plugins => _plugins ??= PrivateModel<PluginCatalog>("bethesda-files/load-order");

    private static ReviewFile PluginOverview(SamplePlugin plugin) =>
        new(plugin.Id, plugin.File, "PC",
            [new FileFact("File", plugin.File), new FileFact("Size", $"{plugin.Bytes:N0} bytes"),
             new FileFact("Masters", string.Join(", ", plugin.Masters))],
            $"{plugin.Records:N0} physical record headers",
            [new FileGroup("Record types", plugin.Types.Select(t => new FileCount(t.Key, t.Value)).ToArray(), true)],
            null, null, "Fallout New Vegas/Data");

    private static OrderPreview PreviewOrder(PluginCatalog catalog, PluginSelection selection)
    {
        var primary = catalog.Plugins.FirstOrDefault(p => p.File == selection.Primary);
        if (primary is null)
        {
            return new($"{selection.Files.Length} supplementary files", true);
        }

        var plugins = catalog.Plugins.ToDictionary(p => p.File, StringComparer.OrdinalIgnoreCase);
        if (selection.Files.Any(file => !plugins.ContainsKey(file)))
        {
            return new("A memory dump cannot be merged into a plugin selection.", false);
        }

        for (int i = 0; i <= selection.Files.Length; i++)
        {
            var order = selection.Files.ToList();
            order.Insert(i, primary.File);
            if (order.Any(file => plugins[file].Masters.Any(master => order.IndexOf(master) >= order.IndexOf(file))))
            {
                continue;
            }

            var missing = order.SelectMany(file => plugins[file].Masters).Except(order).ToArray();
            int count = catalog.Overlaps.Where(g => g.Files.Count(order.Contains) >= 2).Sum(g => g.Count);
            var message = $"{count:N0} overlapping Form IDs · " + string.Join(" → ", order);
            if (missing.Length > 0)
            {
                message += "\nReserved missing masters · " + string.Join(", ", missing);
            }
            return new(message, true, order.ToArray(), missing);
        }
        return new("Place FalloutNV.esm before plugins that require it.", false);
    }

    private async Task<PluginSelection?> EditOrderAsync(XamlRoot root, PluginSelection initial, bool folder)
    {
        if (Plugins is not { } catalog || _orderDialog is not null)
        {
            return null;
        }

        bool batch = initial.Primary is null;
        var names = catalog.Plugins.Select(p => p.File).ToArray();
        var primary = Options("Order.Primary", "Primary plugin", names);
        primary.Header = "Primary plugin";
        primary.SelectedItem = initial.Primary;
        string? Current() => folder ? primary.SelectedItem as string : initial.Primary;
        var files = new ObservableCollection<string>(initial.Files);
        var list = new ListView
        {
            ItemsSource = files,
            MinHeight = 62,
            MaxHeight = 172,
            CanDragItems = true,
            CanReorderItems = true,
            AllowDrop = true,
            SelectionMode = ListViewSelectionMode.Single
        };
        AutomationProperties.SetName(list, "Supplementary files");
        var csv = new TextBox { Header = "Subtitles CSV", Text = initial.Csv, PlaceholderText = "Path to a transcriber export" };
        var browse = new Button { Content = "Browse for CSV" };
        browse.Click += async (_, _) =>
        {
            var file = await _picker.PickFileAsync([".csv"]);
            if (!string.IsNullOrEmpty(file)) csv.Text = file;
        };
        var panel = Column(Label(batch
            ? "Choose supplementary files for the batch settings."
            : "The primary file takes the first valid slot. Review versions of the same mapped Form ID before applying."));
        if (folder) panel.Children.Add(primary);
        else if (!batch) panel.Children.Add(Label(initial.Primary!, "BodyStrongTextBlockStyle"));

        var available = new ComboBox
        {
            Header = folder ? "Discovered supplementary plugins" : "Add a sample file",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 0
        };
        var add = Command("Add selected", () =>
        {
            if (available.SelectedItem is string name && !files.Contains(name) && name != Current())
            {
                files.Add(name);
                list.SelectedItem = name;
            }
        });
        void Move(int delta)
        {
            int position = list.SelectedIndex;
            if (position < 0 || position + delta < 0 || position + delta >= files.Count) return;
            files.Move(position, position + delta);
            list.SelectedIndex = position + delta;
        }
        var up = Command("Move up", () => Move(-1));
        var down = Command("Move down", () => Move(1));
        var remove = Command("Remove", () =>
        {
            if (list.SelectedIndex >= 0) files.RemoveAt(list.SelectedIndex);
        });
        var preview = Label("");
        AutomationProperties.SetAutomationId(available, "Order.Available");
        AutomationProperties.SetAutomationId(add, "Order.Add");
        AutomationProperties.SetAutomationId(up, "Order.Up");
        AutomationProperties.SetAutomationId(down, "Order.Down");
        AutomationProperties.SetAutomationId(preview, "Order.Summary");
        var compare = new Button { Content = "Review overlaps" };
        AutomationProperties.SetAutomationId(compare, "Order.Compare");
        var count = Label("", "BodyStrongTextBlockStyle");
        panel.Children.Add(available);
        panel.Children.Add(add);
        panel.Children.Add(count);
        panel.Children.Add(list);
        panel.Children.Add(ToolBar(up, down, remove));
        panel.Children.Add(preview);
        panel.Children.Add(compare);
        if (!batch)
        {
            panel.Children.Add(csv);
            panel.Children.Add(browse);
        }

        var scroll = Scroll(panel);
        scroll.MaxHeight = 540;
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = "Load order",
            Content = scroll,
            PrimaryButtonText = "Apply",
            SecondaryButtonText = initial.Files.Length > 0 || initial.Csv.Length > 0 ? "Clear all" : "",
            CloseButtonText = "Cancel"
        };
        // Viewer is a second page of this dialog. Keep the draft, primary and CSV intact.
        OrderReview? review = null;
        void Back()
        {
            dialog.Content = scroll;
            dialog.Title = "Load order";
            dialog.PrimaryButtonText = "Apply";
            dialog.SecondaryButtonText = initial.Files.Length > 0 || initial.Csv.Length > 0 ? "Clear all" : "";
            dialog.CloseButtonText = "Cancel";
            review?.Dispose();
            review = null;
            compare.Focus(FocusState.Programmatic);
        }
        dialog.Closing += (_, args) =>
        {
            if (review is null || _galleryClosing) { return; }
            args.Cancel = true;
            if (!review.Saving) { Back(); }
        };
        compare.Click += (_, _) =>
        {
            var resolved = PreviewOrder(catalog, Draft());
            var overlaps = OrderOverlaps(catalog, resolved);
            if (overlaps.Length == 0) { return; }
            review = new OrderReview(this, overlaps, catalog.Mapping ?? [], resolved.Order!);
            dialog.Title = "Overlapping Form IDs";
            dialog.PrimaryButtonText = dialog.SecondaryButtonText = "";
            dialog.CloseButtonText = "Back to order";
            dialog.Content = review.View;
        };
        if (!batch && !initial.Primary!.EndsWith(".dmp", StringComparison.OrdinalIgnoreCase))
        {
            dialog.Resources["ContentDialogMaxWidth"] = 880d;
        }
        PluginSelection Draft() => new(Current(), files.ToArray(), batch ? "" : csv.Text.Trim());
        void Selection()
        {
            up.IsEnabled = list.SelectedIndex > 0;
            down.IsEnabled = list.SelectedIndex >= 0 && list.SelectedIndex < files.Count - 1;
            remove.IsEnabled = list.SelectedIndex >= 0;
        }
        void Refresh()
        {
            var samples = batch || initial.Primary!.EndsWith(".dmp", StringComparison.OrdinalIgnoreCase)
                ? names.Concat(ReviewDumps) : names;
            available.ItemsSource = samples.Where(file => !files.Contains(file) && file != Current()).ToArray();
            available.SelectedIndex = -1;
            add.IsEnabled = false;
            count.Text = $"Supplementary files · {files.Count}";
            var result = PreviewOrder(catalog, Draft());
            preview.Text = result.Message;
            compare.Visibility = result.Order is { Length: > 1 } resolved &&
                catalog.Overlaps.Any(g => g.Records is { Length: > 0 } && g.Files.Count(f => resolved.Contains(f)) > 1)
                ? Visibility.Visible : Visibility.Collapsed;
            dialog.IsPrimaryButtonEnabled = result.Valid && (!folder || Current() is not null);
            Selection();
        }
        list.SelectionChanged += (_, _) => Selection();
        files.CollectionChanged += (_, _) => Refresh();
        primary.SelectionChanged += (_, _) =>
        {
            if (Current() is { } file) files.Remove(file);
            Refresh();
        };
        available.SelectionChanged += (_, _) => add.IsEnabled = available.SelectedItem is string;
        Refresh();
        _orderDialog = dialog;
        try
        {
            return await dialog.ShowAsync() switch
            {
                ContentDialogResult.Primary => Draft(),
                ContentDialogResult.Secondary => new PluginSelection(initial.Primary, []),
                _ => null
            };
        }
        finally
        {
            review?.Dispose();
            _orderDialog = null;
        }
    }
}
