// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>One actor of the browser concept's data.</summary>
internal sealed class WorkspaceActor : ThumbnailItem<string>
{
    /// <summary>The kind or group it is listed under.</summary>
    internal required string Kind { get; init; }

    /// <summary>The line under its name on a card and in the list.</summary>
    internal required (string Card, string Row) Captions { get; init; }

    /// <summary>The line beside its name over the stage.</summary>
    internal required string Origin { get; init; }

    /// <summary>What the search looks through besides its name.</summary>
    internal required string[] Words { get; init; }

    /// <summary>Its picture on the sheet, or null for none.</summary>
    internal required Rect? Art { get; init; }

    /// <summary>The right end of a card's second line, such as a file type.</summary>
    internal string Type { get; init; } = string.Empty;

    /// <summary>The concept's record of it.</summary>
    internal required JsonElement Data { get; init; }

    public override string Caption => Captions.Card;
    public override string ListCaption => Captions.Row;
    public override string Detail => Type;
    public override string AutomationKey => Reference;
    public override string Badge => string.Empty;
    public override bool CanRequestThumbnail => Art is not null;
    public override string NoArtworkGlyph => "\uE77B";
}

/// <summary>What one application puts into the shared Actors page.</summary>
internal abstract class WorkspaceActorSource(string site)
{
    private Dictionary<string, JsonElement> _models = [];

    internal string Site { get; } = site;

    /// <summary>The actors in list order.</summary>
    internal IReadOnlyList<WorkspaceActor> Rows { get; private protected set; } = [];

    /// <summary>The sheet with every actor's picture.</summary>
    internal abstract string Sheet { get; }

    /// <summary>The picture of the first actor on the stage.</summary>
    internal abstract string Still { get; }

    /// <summary>The hint of the search box.</summary>
    internal abstract string SearchHint { get; }

    /// <summary>Kinds in the list's head, when the application tells them apart there.</summary>
    internal virtual IReadOnlyList<WorkspaceChoice> Kinds => [];

    /// <summary>Groups in a choice above the search box; the first one holds every actor.</summary>
    internal virtual IReadOnlyList<(string Id, string Name)> Groups => [];

    /// <summary>The actors checked at the start.</summary>
    internal virtual IReadOnlyList<string> Checked => [];

    internal virtual UIElement? Filters => null;
    internal virtual IReadOnlyList<UIElement> Commands => [];
    internal virtual IReadOnlyList<UIElement> Display => [];
    internal abstract IReadOnlyList<string> Cameras { get; }

    /// <summary>Whether the floor grid starts shown.</summary>
    internal virtual bool ShowsGrid => true;

    /// <summary>Whether clips come from files beside the model, with Browse and steps through them.</summary>
    internal virtual bool BrowsesClips => false;

    /// <summary>Whether a clip repeats at the start.</summary>
    internal virtual bool Loops => true;

    /// <summary>The panel's pages; <see cref="Show" /> fills them.</summary>
    internal abstract IReadOnlyList<WorkspacePage> Pages { get; }

    /// <summary>Whether the list opens with its cards.</summary>
    internal virtual bool StartsWithCards => false;

    internal virtual string StageStatus(WorkspaceActor actor) => "Drag to orbit · Scroll to zoom";

    /// <summary>Reads the actors and the facts of the models that the concept drew.</summary>
    internal virtual async Task LoadAsync()
    {
        string models = Path.GetFullPath(Path.Combine(Site, "..", "native-pictures", "actor-models.json"));
        if (File.Exists(models))
            _models = JsonDocument.Parse(await File.ReadAllTextAsync(models)).RootElement.EnumerateObject().ToDictionary(model => model.Name, model => model.Value.Clone());
    }

    /// <summary>Follows the number of checked actors.</summary>
    internal virtual void CheckedChanged(int count)
    {
    }

    /// <summary>Fills the panel's pages with an actor.</summary>
    internal abstract void Show(WorkspaceActor actor);

    /// <summary>The Model page: the model's facts, its parts, and its exports.</summary>
    protected UIElement[] Model(WorkspaceActor actor, PanelTableColumn[] columns, params UIElement[] exports)
    {
        if (!_models.TryGetValue(actor.Reference, out var model)) return [PanelSection.Untitled(PanelRow.Note("No parts."))];
        var sections = new List<UIElement>();
        if (Text(model, "note") is { Length: > 0 } note)
        {
            var line = PanelRow.Note(note);
            line.TextWrapping = TextWrapping.Wrap;
            sections.Add(PanelSection.Untitled(line));
        }
        var facts = model.GetProperty("facts").EnumerateArray().Select(fact => (fact[0].GetString()!, fact[1].GetString()!)).ToArray();
        if (facts.Length > 0) sections.Add(PanelSection.Untitled(PanelRow.Facts(facts)));
        var table = new PanelTable(columns);
        table.Show(model.GetProperty("rows").EnumerateArray().Skip(1).Select(row => row.EnumerateArray().Select(cell => cell.GetString()!).ToArray()));
        sections.Add(new PanelSection("Parts", table));
        if (exports.Length > 0) sections.Add(new PanelSection("Export", exports));
        return [.. sections];
    }

    protected static void Fill(StackPanel page, params UIElement[] sections)
    {
        page.Children.Clear();
        foreach (var section in sections) page.Children.Add(section);
    }

    protected static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString() : string.Empty;

    internal static ToggleButton Toggle(string label, bool on) => new() { Content = label, IsChecked = on };

    /// <summary>A command as wide as the panel.</summary>
    protected static Button Command(string text, bool main = false)
    {
        var button = WorkspaceTool.Command(text, main);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        return button;
    }

    /// <summary>A batch's fields, its summary and command, and the actors it takes in a group of their own.</summary>
    protected static UIElement[] Batch(string who, string[] scopes, string[] formats, string summary, string command, string review, string actors)
    {
        var names = new TextBlock { Text = actors, Style = (Style)Application.Current.Resources["BodyTextBlockStyle"], IsTextSelectionEnabled = true };
        return
        [
            new PanelSection("Batch", PanelRow.Entry(who, WorkspaceTool.Choice(scopes)), PanelRow.Entry("Output format", WorkspaceTool.Choice(formats)),
                WorkspaceTool.Text(summary, strong: true), Command(command, main: true)),
            new PanelSection(review, folds: true, open: false, names)
        ];
    }

    /// <summary>A grid's cell on a sheet.</summary>
    protected static Rect Cell(int index, int columns, int width, int height) =>
        new(index % columns * width, index / columns * height, width, height);

    /// <summary>Copies a part of a decoded sheet.</summary>
    internal static DecodedImage Cut(DecodedImage sheet, Rect part)
    {
        int x = (int)part.X, y = (int)part.Y, width = (int)part.Width, height = (int)part.Height;
        byte[] pixels = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
            sheet.Pixels.Span.Slice(((y + row) * sheet.Width + x) * 4, width * 4).CopyTo(pixels.AsSpan(row * width * 4));
        return new DecodedImage(width, height, pixels);
    }
}
