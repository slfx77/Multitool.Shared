// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Layouts;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private const string BookModel = "daggerfall-books/index";
    private const string BookFolder = "Daggerfall/ARENA2";
    private BookSample? _books;
    private bool _booksActive;
    private int _bookRequest;
    private Task _openingBooks = Task.CompletedTask;

    private sealed record BookPage(string Text, int Offset, bool Unterminated);
    private sealed record BookRecord(string File, string Id, string Title, string Author, uint Price,
        bool IsNaughty, int Unknown1, BookPage[] Pages, byte[] Overlay)
    {
        public string Editor => Path.GetFileNameWithoutExtension(File);
        public string Name => string.IsNullOrWhiteSpace(Title) ? Editor : Title;
    }

    private sealed record BookLibrary(int Width, int Height, byte[] Paper, byte[] Palette, BookRecord[] Books);

    private sealed class BookProvider(BookLibrary library) : ILayoutProvider
    {
        public string Kind => "daggerfall-book";
        public IReadOnlyList<LayoutEntry> Entries { get; } = library.Books.Select(book =>
            new LayoutEntry("daggerfall-book", book.Id, book.Name, book.Editor, book.Id)).ToArray();

        public ILayoutDocument Open(LayoutEntry entry, IAssetSource source, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var book = library.Books.Single(row => row.Id == entry.Id);
            if (library.Width != 320 || library.Height != 200 || library.Paper.Length != 64000 ||
                library.Palette.Length != 1024 || book.Pages.Length is < 1 or > 256)
                throw new InvalidDataException("Invalid book preview dimensions.");
            byte[] pages = new byte[book.Pages.Length * library.Paper.Length];
            using var stream = new MemoryStream(book.Overlay, writable: false);
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            for (int i = 0; i < book.Pages.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                gzip.ReadExactly(pages.AsSpan(i * library.Paper.Length, library.Paper.Length));
            }
            if (gzip.ReadByte() != -1) throw new InvalidDataException("Extra book page data.");
            return new BookDocument(library, pages);
        }
    }

    private sealed class BookDocument(BookLibrary library, byte[] pages) : ILayoutDocument
    {
        public int Width => library.Width;
        public int Height => library.Height;
        public int PageCount => pages.Length / library.Paper.Length;

        public byte[] Draw(int pageIndex, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pixels = pages.AsSpan(pageIndex * library.Paper.Length, library.Paper.Length);
            var bgra = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                int src = 4 * (pixels[i] == 0 ? library.Paper[i] : pixels[i]);
                bgra[i * 4] = library.Palette[src + 2];
                bgra[i * 4 + 1] = library.Palette[src + 1];
                bgra[i * 4 + 2] = library.Palette[src];
                bgra[i * 4 + 3] = 255;
            }
            return bgra;
        }
    }

    // Use the same retained LayoutsView, catalog, document lifecycle and image controls as the application.
    private sealed class BookSample : IAsyncDisposable
    {
        private readonly BrowserSession _session = new();
        private readonly LayoutsView _layouts = new();
        private readonly ListView _list = new()
        {
            ItemContainerStyle = StyleFor("ExploreLayoutEntryItemStyle"),
            ItemTemplate = (DataTemplate)Application.Current.Resources["ExploreLayoutEntryTemplate"]
        };
        private readonly TextBox _search = new() { PlaceholderText = "Find books", MinWidth = 0 };
        private readonly LayoutCatalog _catalog;
        private readonly BookLibrary _library;
        // ExploreGallery.Workspace registers this pane with the other retained workspaces for disposal.
        private readonly BrowserWorkspace _records;
        private LayoutEntry? _record;
        private int _page;
        private bool _pagesExpanded, _advancedExpanded;
        public DataTabHost Tabs { get; } = new();

        public BookSample(ExploreGallery gallery, BookLibrary library)
        {
            _library = library;
            _catalog = new LayoutCatalog([new BookProvider(library)]);
            _layouts.Initialize(gallery._localization);
            _records = gallery.Workspace("Records", "Books", "Record details", .48, .64);
            AutomationProperties.SetName(_search, "Find a book by title, editor ID, author or Form ID");
            AutomationProperties.SetAutomationId(_list, "Books.Records");
            var order = Options("Books.Sort", "Record sort order", ["By name", "By editor ID", "By Form ID"]);
            _records.BrowserContent = WithToolbar(Column(_search, order), _list);
            void Filter()
            {
                string term = _search.Text.Trim();
                var matches = _catalog.Entries.Where((e, index) =>
                    e.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    _library.Books[index].Editor.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    _library.Books[index].Author.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    e.Id.Contains(term, StringComparison.OrdinalIgnoreCase));
                _list.ItemsSource = matches.OrderBy(e => order.SelectedIndex switch
                {
                    1 => e.Detail, 2 => e.Id, _ => e.Title
                }, StringComparer.OrdinalIgnoreCase).ToArray();
                if (_record is not null && _list.Items.Contains(_record))
                {
                    _list.SelectedItem = _record;
                    _list.ScrollIntoView(_record);
                }
            }
            order.SelectionChanged += (_, _) => Filter();
            _search.TextChanged += (_, _) => Filter();
            Filter();
            _list.SelectionChanged += (_, _) =>
            {
                if (_list.SelectedItem is LayoutEntry entry && entry != _record) ShowRecord(entry, 0);
            };
            Tabs.Initialize(gallery._localization);
            Tabs.SetTabs([new("Records", "Data.Tab.Records", () => _records),
                          new("Layouts", "Data.Tab.Layouts", () => _layouts)]);
            Tabs.SelectionChanged += (_, key) =>
            {
                if (key == "Records" && _layouts.Current is { } current) ShowRecord(current.Entry, current.Page);
                if (key == "Layouts" && _record is { } entry) _layouts.Show(entry, _page);
            };
        }

        public async Task InitializeAsync(string folder)
        {
            // BrowserSession owns the source from publication until this sample is disposed.
            var source = new FolderAssetSource(folder);
            try { await _session.ReplaceAsync(source); }
            catch
            {
                if (!ReferenceEquals(_session.Current?.Source, source)) await source.DisposeAsync();
                throw;
            }
            _layouts.SetSource(_session.Current, _catalog);
            var first = _catalog.FindForRecord("13000067") ?? _catalog.Entries[0];
            ShowRecord(first, 0);
            Tabs.TrySelect("Layouts");
        }

        private void ShowRecord(LayoutEntry entry, int page)
        {
            _record = entry;
            if (!_list.Items.Contains(entry)) _search.Text = "";
            _list.SelectedItem = entry;
            _list.ScrollIntoView(entry);
            var book = _library.Books.Single(b => b.Id == entry.Id);
            _page = Math.Clamp(page, 0, book.Pages.Length - 1);
            var current = book.Pages[_page];
            _records.PreviewHeader = Label(book.Name, "ExploreSectionHeadingStyle");
            var choice = Options("Books.Page", "Book page", Enumerable.Range(1, book.Pages.Length)
                .Select(i => $"Page {i} of {book.Pages.Length}").ToArray());
            choice.SelectedIndex = _page;
            choice.SelectionChanged += (_, _) =>
            {
                if (choice.SelectedIndex >= 0 && choice.SelectedIndex != _page) ShowRecord(entry, choice.SelectedIndex);
            };
            var transcript = Label(current.Text.Length > 0 ? current.Text : "No text on this page.");
            transcript.IsTextSelectionEnabled = true;
            var preview = Column(transcript);
            if (current.Unterminated)
                preview.Children.Add(Label("This transcript ends at the next page offset. Layouts follows the original renderer.", "ExploreMetadataStyle"));
            _records.PreviewContent = WithToolbar(choice, Scroll(preview));
            var entries = Column();
            for (int i = 0; i < book.Pages.Length; i++)
            {
                int target = i;
                var jump = Command("", () => ShowRecord(entry, target));
                jump.Content = new TextBlock
                {
                    Text = $"{i + 1}   {book.Pages[i].Text.ReplaceLineEndings(" ")}",
                    MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap
                };
                jump.HorizontalAlignment = HorizontalAlignment.Stretch;
                jump.HorizontalContentAlignment = HorizontalAlignment.Left;
                jump.IsEnabled = target != _page;
                entries.Children.Add(jump);
            }
            var pages = new Expander
            {
                Header = $"Pages ({book.Pages.Length})", Content = entries, IsExpanded = _pagesExpanded,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            pages.Expanding += (_, _) => _pagesExpanded = true;
            pages.Collapsed += (_, _) => _pagesExpanded = false;
            var advanced = new Expander
            {
                Header = "Advanced", IsExpanded = _advancedExpanded, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = Column(ExplorePropertyRow.Text("Record", "DBOK"),
                    ExplorePropertyRow.Text("Form ID", book.Id),
                    ExplorePropertyRow.Text("Editor ID", book.Editor),
                    ExplorePropertyRow.Text("Minimum random-book tier", $"{book.Unknown1}"),
                    ExplorePropertyRow.Text("File", "BOOKS/" + book.File),
                    ExplorePropertyRow.Text("Page offset", $"0x{current.Offset:X}"))
            };
            advanced.Expanding += (_, _) => _advancedExpanded = true;
            advanced.Collapsed += (_, _) => _advancedExpanded = false;
            _records.InspectorContent = Scroll(Column(Command("View in Layouts", () => Tabs.TrySelect("Layouts")),
                ExplorePropertyRow.Text("Author", book.Author),
                ExplorePropertyRow.Text("Stored price", $"{book.Price:N0}"),
                ExplorePropertyRow.Text("Marked naughty", book.IsNaughty ? "Yes" : "No"), pages, advanced));
        }

        public async ValueTask DisposeAsync()
        {
            await _layouts.DisposeAsync();
            await _session.DisposeAsync();
        }
    }

    private async Task OpenBooksAsync()
    {
        int request = ++_bookRequest;
        try
        {
            if (_books is null)
            {
                var library = await Task.Run(() => PrivateModel<BookLibrary>(BookModel));
                if (request != _bookRequest || library is not { Books.Length: > 0 }) return;
                var sample = new BookSample(this, library);
                try { await sample.InitializeAsync(Path.Combine(_artwork!, "demo", "models", "daggerfall-books")); }
                catch { await sample.DisposeAsync(); throw; }
                if (request != _bookRequest) { await sample.DisposeAsync(); return; }
                _books = sample;
            }
            if (_explore.SelectedView != "data") return;
            _travelsActive = false;
            _booksActive = true;
            _explore.DataContent = _books.Tabs;
            UpdateTerminalHeader();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            if (request == _bookRequest && _header.Toolbar?.ContextContent is InfoBar notice)
            {
                notice.Message = "Cannot open the review books. " + ex.Message;
                notice.Severity = InfoBarSeverity.Error;
                notice.IsOpen = true;
            }
        }
    }

    private void RestoreDataTabs()
    {
        ++_bookRequest;
        if (!_booksActive && !_travelsActive) return;
        _travelsActive = false;
        _header.PlatformLabel = "PC";
        _booksActive = false;
        _explore.DataContent = _tabs;
        _header.Toolbar!.SourcePath = "FalloutNV.esm";
        _header.SourceLabel = Game;
        if (_orderCommand is not null) _orderCommand.IsEnabled = true;
    }
}
