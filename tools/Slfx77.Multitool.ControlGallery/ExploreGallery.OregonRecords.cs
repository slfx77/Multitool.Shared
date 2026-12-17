// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Records;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private RecordBrowserView? _oregonRecords;

    private sealed record OregonControl(string Id, int[] Bounds, string Style, string ExtendedStyle,
        string? WindowClass, string? Title);

    private sealed record OregonDialog(string Module, string Id, string Language, string Title,
        int[] Bounds, string Style, string ExtendedStyle, string? Menu, string? WindowClass, string? Font,
        OregonControl[] Controls)
    {
        public string Caption => string.IsNullOrEmpty(Title) ? Id : Title;
    }

    private static RecordDocument OregonDialogDocument(OregonDialog dialog)
    {
        static string Bounds(int[] rect) => $"({rect[0]}, {rect[1]}) {rect[2]} × {rect[3]}";
        static void Optional(List<RecordField> fields, string name, string? value)
        {
            if (value is not null) fields.Add(new RecordField(name, value));
        }

        var fields = new List<RecordField>
        {
            new("Resource name", dialog.Id), new("Relative path", dialog.Module),
            new("Resource language", dialog.Language), new("Bounds (dialog units)", Bounds(dialog.Bounds)),
            new("Style", dialog.Style), new("Extended style", dialog.ExtendedStyle)
        };
        Optional(fields, "Menu", dialog.Menu);
        Optional(fields, "Class", dialog.WindowClass);
        Optional(fields, "Font", dialog.Font);
        var children = dialog.Controls.Select(control =>
        {
            var properties = new List<RecordField>
            {
                new("Bounds (dialog units)", Bounds(control.Bounds)), new("Style", control.Style),
                new("Extended style", control.ExtendedStyle)
            };
            Optional(properties, "Class", control.WindowClass);
            Optional(properties, "Title", control.Title);
            return new RecordField(control.Id, control.Title ?? control.WindowClass ?? "")
            {
                Children = properties
            };
        }).ToArray();

        return new RecordDocument(dialog.Caption, dialog.Module,
            [new("Template", fields), new("Controls", children) { Count = children.Length }]);
    }

    private (FrameworkElement View, Action<string?> Open) OregonRecords(GuideBook book, GuidebookSample guide, DataTabHost tabs)
    {
        var records = new RecordBrowserView();
        records.Initialize(_localization);
        _oregonRecords = records;
        var path = Path.Combine(_artwork!, "demo", "models", "oregon-dialogs.json.gz");
        OregonDialog[] dialogs = [];
        if (File.Exists(path))
        {
            using var input = File.OpenRead(path);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            dialogs = JsonSerializer.Deserialize<OregonDialog[]>(gzip, JsonSerializerOptions.Web) ?? [];
        }

        var panel = new Grid();
        var guideView = guide.Create(true);
        var pages = new Grid();
        RecordNode? group = null;
        (string Query, RecordNode? Row)? results = null;
        bool jumping = false;
        var restore = Command("Back to results", () =>
        {
            if (results is not { } old) return;
            results = null;
            records.DetailCommands = null;
            records.SearchText = old.Query;
            if (old.Row is { } row)
            {
                records.TryRevealRecord(row, row.Data is int ? group : null);
            }
        });
        var back = Command("All Win95 records", () => OpenEntry(guide.PageIndex));
        pages.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        pages.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        pages.Children.Add(back);
        Grid.SetRow(guideView, 1);
        pages.Children.Add(guideView);
        panel.Children.Add(records);
        panel.Children.Add(pages);
        void Show(bool page)
        {
            records.Visibility = page ? Visibility.Collapsed : Visibility.Visible;
            pages.Visibility = page ? Visibility.Visible : Visibility.Collapsed;
        }
        void OpenEntry(int index)
        {
            if (group?.KnownChildren is not { } entries || (uint)index >= (uint)entries.Count) return;
            var previous = (Query: records.SearchText, Row: records.Selection?.Record);
            Show(false);
            jumping = true;
            try
            {
                if (!records.TryRevealRecord(entries[index], group))
                {
                    Show(true);
                    return;
                }
                if (previous.Query.Length > 0 && records.SearchText.Length == 0) results = previous;
                records.DetailCommands = results.HasValue ? restore : null;
            }
            finally { jumping = false; }
        }
        guide.OpenRecordView = OpenEntry;
        records.SelectionChanged += (_, selection) =>
        {
            if (!jumping)
            {
                results = null;
                records.DetailCommands = null;
            }
            if (selection?.Record.Data is OregonDialog dialog)
                records.ShowRecord(selection, OregonDialogDocument(dialog));
            else if (selection?.Record.Data is int index)
            {
                var page = book.Pages[index];
                RecordField[] body = [new("", "View in Layouts") { LinkTarget = (index, true) },
                    new("", "Browse guidebook entries") { LinkTarget = (index, false) }, new("", page.Body)];
                records.ShowRecord(selection, new RecordDocument(page.Title, $"Page {index + 1} of {book.Pages.Length}",
                    [new("Guide book entry", body), new("Source", [new("Relative path", book.Module),
                        new("Resource name", $"RT_RCDATA 0x{page.Id:X4}"), new("Resource language", "0x0409")])]));
            }
        };
        records.LinkInvoked += (_, link) =>
        {
            if (link.LinkTarget is not ValueTuple<int, bool> target) return;
            guide.SelectPage(target.Item1);
            if (target.Item2) tabs.TrySelect("Layouts");
            else Show(true);
        };

        void Open(string? module)
        {
            group = null;
            results = null;
            records.DetailCommands = null;
            records.SearchText = "";
            var rows = dialogs.Where(d => module is null || string.Equals(d.Module, module, StringComparison.OrdinalIgnoreCase))
                .Select(d => new RecordNode($"{d.Module}/{d.Id}/{d.Language}", d.Caption)
                {
                    Id = d.Id, Detail = d.Module, Count = d.Controls.Length, Data = d
                }).ToList();
            if (module is null)
            {
                group = new RecordNode("guidebook", "Guide Book entries")
                {
                    Detail = book.Module, Count = book.Pages.Length,
                    KnownChildren = book.Pages.Select((page, index) => new RecordNode($"guidebook/{page.Id}", page.Title)
                    {
                        Id = $"0x{page.Id:X4}", Kind = "Guide book entry", Detail = $"Page {index + 1} of {book.Pages.Length}", Data = index
                    }).ToArray()
                };
                rows.Add(group);
            }
            records.SetRecords(rows);
            Show(false);
        }
        return (panel, Open);
    }
}
