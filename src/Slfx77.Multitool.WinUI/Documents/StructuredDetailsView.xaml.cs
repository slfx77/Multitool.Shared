using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Shared native, virtualized properties, references and text with an application workflow slot.</summary>
/// <remarks>
///     Use on the window UI thread. Documents contain copied presentation values and borrowed
///     source markers; callers retain their existing source owner. Navigation remains with the caller.
///     Language changes update realized text without replacing the document, focus or workflow content.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class StructuredDetailsView : UserControl, IDisposable
{
    /// <summary>Retained native application content, such as a dialogue player, within the details flow.</summary>
    public static readonly DependencyProperty WorkflowContentProperty = DependencyProperty.Register(
        nameof(WorkflowContent), typeof(UIElement), typeof(StructuredDetailsView),
        new PropertyMetadata(null, WorkflowContentChanged));

    private readonly HashSet<StructuredDetailsRowView> _realized = [];
    private bool _active = true;
    private long _binding;
    private bool _disposed;
    private StructuredDocument? _document;
    private LocalizationController? _localization;
    private Action<InspectionTarget>? _navigate;
    private ObservableCollection<StructuredDetailRow> _rows = [];
    private IStringCatalog _shared = SharedStrings.Create();
    private CancellationToken _sourceCancellation;
    private CancellationTokenRegistration _sourceRetired;
    private StructuredDetailsRowView? _workflowHost;

    /// <summary>Creates one native list with recycled row controls and no independent selection history.</summary>
    public StructuredDetailsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        RebuildRows();
    }

    /// <summary>Whether to include the title row; embedded inspectors may supply a fixed external title before binding.</summary>
    internal bool ShowTitle { get; set; } = true;

    /// <summary>Whether document resource expressions belong to Shared rather than the application catalog.</summary>
    /// <remarks>Set before binding the first document. The existing window remains the only language owner.</remarks>
    public bool UseSharedCatalog { get; set; }

    /// <summary>Gets or assigns the native workflow slot; the caller owns its playback and disposal.</summary>
    public UIElement? WorkflowContent
    {
        get => (UIElement?)GetValue(WorkflowContentProperty);
        set => SetValue(WorkflowContentProperty, value);
    }

    /// <summary>Revokes links and drops owned presentation references; the caller disposes workflow content.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        DetachLanguage();
        Rows.ItemsSource = null;
        foreach (var row in _realized.ToArray()) row.Detach();
        _realized.Clear();
        WorkflowContent = null;
    }

    /// <summary>Exposes the application's inspector identity while preserving accessible property and reference rows.</summary>
    /// <returns>A native group peer for the retained shared inspector.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new StructuredDetailsViewAutomationPeer(this);
    }

    /// <summary>Installs an immutable description and revokes links from the previous binding.</summary>
    /// <param name="document">Copied values and exact source/catalog identity.</param>
    /// <param name="navigate">The application's existing reference-navigation command.</param>
    /// <param name="sourceCancellation">The existing source lifetime, not a new source owner.</param>
    /// <exception cref="ObjectDisposedException">The control has retired.</exception>
    /// <exception cref="OperationCanceledException">The source has already retired.</exception>
    public void SetDocument(StructuredDocument document, Action<InspectionTarget>? navigate = null,
        CancellationToken sourceCancellation = default)
    {
        SetDocument(document, false, navigate, sourceCancellation);
    }

    /// <summary>Installs a description with optional retention of the same occurrence's native presentation state.</summary>
    /// <param name="document">Copied values and exact source/catalog identity.</param>
    /// <param name="preserveView">
    ///     Whether to retain rows and native view state for the same exact domain and nonnull target.
    ///     A retained workflow stays mounted when surrounding metadata changes; other rows retain
    ///     their containers only while their ordinal, kind and optional navigation target are unchanged.
    /// </param>
    /// <param name="navigate">The application's existing reference-navigation command.</param>
    /// <param name="sourceCancellation">The existing source lifetime, not a new source owner.</param>
    /// <exception cref="ObjectDisposedException">The control has retired.</exception>
    /// <exception cref="OperationCanceledException">The source has already retired.</exception>
    public void SetDocument(StructuredDocument document, bool preserveView, Action<InspectionTarget>? navigate = null,
        CancellationToken sourceCancellation = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(document);
        sourceCancellation.ThrowIfCancellationRequested();
        var retain = preserveView && _document is { Target: { } previousTarget } previous &&
                     ReferenceEquals(previous.Domain, document.Domain) && previousTarget.Equals(document.Target);
        _sourceRetired.Dispose();
        var binding = ++_binding;
        _document = document;
        _navigate = navigate;
        _sourceCancellation = sourceCancellation;
        RebuildRows(retain);
        _sourceRetired = sourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && _binding == binding && sourceCancellation.IsCancellationRequested) Clear();
        }));
    }

    /// <summary>Releases copied details and immediately invalidates all former reference commands.</summary>
    public void Clear()
    {
        if (_disposed) return;
        ++_binding;
        _sourceRetired.Dispose();
        _sourceRetired = default;
        _document = null;
        _navigate = null;
        _sourceCancellation = default;
        RebuildRows();
    }

    /// <summary>Suspends commands while retaining document, scroll position and the caller's content.</summary>
    /// <param name="active">Whether the owning workflow currently presents this pane.</param>
    public void SetPresentationActive(bool active)
    {
        if (_disposed) return;
        _active = active;
        Rows.IsEnabled = active;
    }

    /// <summary>Checks binding, visibility and source lifetime before invoking the existing navigator.</summary>
    /// <param name="row">The exact realized row issuing the command, including obsolete recycled rows.</param>
    internal void Navigate(StructuredDetailRow row)
    {
        if (_disposed || !_active || !IsLoaded || _sourceCancellation.IsCancellationRequested ||
            !ReferenceEquals(_document, row.Document) || row.Target is null) return;
        _navigate?.Invoke(row.Target);
    }

    /// <summary>Resolves display text through the window catalog or the common shared vocabulary.</summary>
    /// <param name="text">Immutable raw/resource text.</param>
    /// <param name="shared">Whether the resource belongs to Shared rather than the application.</param>
    /// <returns>Current display text; raw source values remain unchanged.</returns>
    internal string Resolve(DocumentText text, bool shared = false)
    {
        return text.Resolve(shared || UseSharedCatalog ? _shared : _localization?.Language.Catalog ?? _shared);
    }

    /// <summary>Registers only a currently realized native row for live localization.</summary>
    /// <param name="row">The recycled row being mounted.</param>
    internal void AttachRow(StructuredDetailsRowView row)
    {
        _realized.Add(row);
    }

    /// <summary>Detaches a recycled or unmounted row from the current language refresh.</summary>
    /// <param name="row">The departing native row.</param>
    internal void DetachRow(StructuredDetailsRowView row)
    {
        _realized.Remove(row);
    }

    /// <summary>Transfers the single borrowed content slot even when a template is prepared before Loaded.</summary>
    /// <param name="host">The recycled row requesting native parenting.</param>
    /// <param name="document">The exact document that produced the row.</param>
    internal void MountWorkflow(StructuredDetailsRowView host, StructuredDocument? document)
    {
        if (_disposed || !ReferenceEquals(document, _document) || document is null) return;
        if (!ReferenceEquals(_workflowHost, host))
        {
            _workflowHost?.ReleaseWorkflowContent();
            _workflowHost = host;
        }

        host.PresentWorkflowContent(WorkflowContent);
    }

    /// <summary>Forgets an obsolete host without detaching a newer row's content.</summary>
    /// <param name="host">The row that released its native parent.</param>
    internal void ReleaseWorkflow(StructuredDetailsRowView host)
    {
        if (ReferenceEquals(_workflowHost, host)) _workflowHost = null;
    }

    /// <summary>Publishes bounded rows, retaining native containers only for an admitted unchanged topology.</summary>
    /// <param name="preserveView">Whether the caller has already admitted the same exact domain and nonnull target.</param>
    private void RebuildRows(bool preserveView = false)
    {
        var rows = CreateRows();
        if (preserveView && HasSameTopology(rows))
        {
            for (var index = 0; index < rows.Count; index++) _rows[index].UpdatePresentation(rows[index]);
            foreach (var realized in _realized.ToArray()) realized.RefreshText();
            return;
        }

        if (preserveView && RetainWorkflow(rows))
        {
            foreach (var realized in _realized.ToArray()) realized.RefreshText();
            return;
        }

        _workflowHost?.ReleaseWorkflowContent();
        _rows = new ObservableCollection<StructuredDetailRow>(rows);
        Rows.ItemsSource = _rows;
        if (_document is not null && _rows.Count > 0) Rows.ScrollIntoView(_rows[0], ScrollIntoViewAlignment.Leading);
    }

    /// <summary>Updates metadata around an existing workflow without removing its native list container.</summary>
    /// <param name="rows">The replacement rows for the already admitted same source, domain and target.</param>
    /// <returns>Whether both documents have a workflow row whose native identity was retained.</returns>
    /// <remarks>
    ///     Collection notifications preserve the workflow item while facts or sections grow and shrink.
    ///     Resetting ItemsSource would reparent media during asynchronous preparation and lose native
    ///     load state. Navigation authority is replaced before any collection callback can use old rows.
    /// </remarks>
    private bool RetainWorkflow(List<StructuredDetailRow> rows)
    {
        var previousIndex = -1;
        for (var index = 0; index < _rows.Count; index++)
            if (_rows[index].Kind == StructuredDetailRowKind.Workflow)
            {
                previousIndex = index;
                break;
            }
        var nextIndex = rows.FindIndex(row => row.Kind == StructuredDetailRowKind.Workflow);
        if (previousIndex < 0 || nextIndex < 0) return false;

        var workflow = _rows[previousIndex];
        workflow.UpdatePresentation(rows[nextIndex]);
        for (var index = 0; index < Math.Min(previousIndex, nextIndex); index++)
            UpdateRetainedRow(index, rows[index]);
        while (previousIndex > nextIndex) _rows.RemoveAt(--previousIndex);
        while (previousIndex < nextIndex)
        {
            _rows.Insert(previousIndex, rows[previousIndex]);
            previousIndex++;
        }
        for (var index = nextIndex + 1; index < rows.Count; index++)
        {
            if (index < _rows.Count) UpdateRetainedRow(index, rows[index]);
            else _rows.Add(rows[index]);
        }
        while (_rows.Count > rows.Count) _rows.RemoveAt(_rows.Count - 1);
        return true;
    }

    /// <summary>Retains an unchanged row role or replaces just that metadata item's native container.</summary>
    /// <param name="index">The current collection ordinal, excluding the retained workflow item.</param>
    /// <param name="replacement">Copied metadata and current reference authorization for that ordinal.</param>
    private void UpdateRetainedRow(int index, StructuredDetailRow replacement)
    {
        var previous = _rows[index];
        if (previous.Index == replacement.Index && previous.Kind == replacement.Kind &&
            Equals(previous.Target, replacement.Target)) previous.UpdatePresentation(replacement);
        else _rows[index] = replacement;
    }

    /// <summary>Checks every row before changing any retained presentation or reference authorization.</summary>
    /// <param name="rows">The complete replacement presentation in flattened source order.</param>
    /// <returns>Whether existing containers have the same roles and exact optional navigation targets.</returns>
    private bool HasSameTopology(List<StructuredDetailRow> rows)
    {
        if (_rows.Count != rows.Count) return false;
        for (var index = 0; index < rows.Count; index++)
            if (_rows[index].Kind != rows[index].Kind || !Equals(_rows[index].Target, rows[index].Target))
                return false;
        return true;
    }

    /// <summary>Flattens bounded copied data without creating native elements or modifying the currently displayed rows.</summary>
    /// <returns>The complete candidate row presentation for the current immutable document.</returns>
    private List<StructuredDetailRow> CreateRows()
    {
        List<StructuredDetailRow> rows = [];
        if (_document is not { } document)
        {
            rows.Add(new StructuredDetailRow(this, null, StructuredDetailRowKind.Title,
                DocumentText.Resource("StructuredDetails.NothingSelected"), 0, sharedText: true));
            return rows;
        }

        if (ShowTitle) AddRow(rows, StructuredDetailRowKind.Title, document.Title);
        if (document.Caption is { } caption) AddRow(rows, StructuredDetailRowKind.Caption, caption);
        foreach (var property in document.Facts) AddProperty(rows, property);
        if (WorkflowContent is not null) AddRow(rows, StructuredDetailRowKind.Workflow, DocumentText.Raw(""));
        AddReferences(rows, "StructuredDetails.Links", document.Links);
        AddReferences(rows, "StructuredDetails.Incoming", document.Incoming);
        if (document.Properties.Count > 0)
        {
            AddRow(rows, StructuredDetailRowKind.Section, DocumentText.Resource("StructuredDetails.Properties"), true);
            foreach (var property in document.Properties) AddProperty(rows, property);
        }

        foreach (var section in document.Sections)
        {
            if (section.Properties.Count == 0 && section.Lines.Count == 0) continue;
            AddRow(rows, StructuredDetailRowKind.Section, section.Title);
            foreach (var property in section.Properties) AddProperty(rows, property);
            foreach (var line in section.Lines) AddRow(rows, StructuredDetailRowKind.Line, line);
        }

        if (document.Text is { } text)
        {
            AddRow(rows, StructuredDetailRowKind.Section, DocumentText.Resource("StructuredDetails.Text"), true);
            AddRow(rows, StructuredDetailRowKind.Text, text);
        }

        if (document.Note is { } note) AddRow(rows, StructuredDetailRowKind.Note, note);
        return rows;
    }

    /// <summary>Appends one copied display row in source order.</summary>
    /// <param name="rows">The bounded row collection being constructed.</param>
    /// <param name="kind">Native visual role.</param>
    /// <param name="text">Immutable display text.</param>
    /// <param name="shared">Whether to use the common catalog.</param>
    private void AddRow(List<StructuredDetailRow> rows, StructuredDetailRowKind kind, DocumentText text,
        bool shared = false)
    {
        rows.Add(new StructuredDetailRow(this, _document, kind, text, rows.Count, sharedText: shared));
    }

    /// <summary>Appends a label/value row without interpreting its source data.</summary>
    /// <param name="rows">Rows being constructed.</param>
    /// <param name="property">Copied display label and value.</param>
    private void AddProperty(List<StructuredDetailRow> rows, DocumentProperty property)
    {
        rows.Add(new StructuredDetailRow(this, _document, StructuredDetailRowKind.Property, property.Name, rows.Count,
            property.Value));
    }

    /// <summary>Appends a common heading and resolved or non-navigable reference rows.</summary>
    /// <param name="rows">Rows being constructed.</param>
    /// <param name="heading">Shared resource key.</param>
    /// <param name="references">Copied source references in authored order.</param>
    private void AddReferences(List<StructuredDetailRow> rows, string heading,
        IReadOnlyList<DocumentReference> references)
    {
        if (references.Count == 0) return;
        AddRow(rows, StructuredDetailRowKind.Section, DocumentText.Resource(heading), true);
        foreach (var reference in references)
            rows.Add(new StructuredDetailRow(this, _document, StructuredDetailRowKind.Reference, reference.Label,
                rows.Count, target: reference.Target));
    }

    /// <summary>Rebinds the slot row when the caller replaces its retained native workflow content.</summary>
    /// <param name="sender">The retained shared control.</param>
    /// <param name="args">The changed content slot.</param>
    private static void WorkflowContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var view = (StructuredDetailsView)sender;
        if (view._disposed) return;
        if (view.Rows is not null) view.RebuildRows();
    }

    /// <summary>Connects the existing window's catalog when this retained view enters its native tree.</summary>
    /// <param name="sender">This view.</param>
    /// <param name="args">Mount notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed) return;
        RefreshLocalizationContext();
    }

    /// <summary>Connects a newly supplied window context when a containing shared control initializes after mounting.</summary>
    /// <remarks>This reuses the existing display owner and preserves document, page, focus and native row identities.</remarks>
    internal void RefreshLocalizationContext()
    {
        if (_disposed) return;
        DetachLanguage();
        _localization = Localization.Localization.GetContext(this);
        if (_localization is not null) _localization.Language.Changed += LanguageChanged;
        RefreshLanguage();
    }

    /// <summary>Releases language observers while retaining native view state for navigation back.</summary>
    /// <param name="sender">This view.</param>
    /// <param name="args">Unmount notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        DetachLanguage();
    }

    /// <summary>Updates display text without invoking a parser, navigator or media source replacement.</summary>
    /// <param name="sender">The window language service.</param>
    /// <param name="args">Display-only language notification.</param>
    private void LanguageChanged(object? sender, EventArgs args)
    {
        RefreshLanguage();
    }

    /// <summary>Refreshes only realized elements; virtualized rows resolve the current catalog on mounting.</summary>
    private void RefreshLanguage()
    {
        _shared = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        foreach (var row in _realized.ToArray()) row.RefreshText();
    }

    /// <summary>Removes the display observer without touching the application-owned playback slot.</summary>
    private void DetachLanguage()
    {
        if (_localization is not null) _localization.Language.Changed -= LanguageChanged;
        _localization = null;
    }
}
