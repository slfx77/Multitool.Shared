using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Recycled native row for the shared details template, with selectable text and keyboard links.</summary>
[GeneratedWinRTExposedType]
public sealed partial class StructuredDetailsRowView : UserControl
{
    private const int MaximumTraceRecords = 256;

    private static readonly bool TraceEnabled =
        Environment.GetEnvironmentVariable("MULTITOOL_STRUCTURED_ROW_TRACE") == "1";

    private static int _traceRecords;

    private readonly HyperlinkButton _link = new()
    { Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left };

    private readonly TextBlock _linkText = new() { FontSize = 13, LineHeight = 20, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _text = new() { Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"] };
    private readonly ContentPresenter _workflow = new();
    private readonly ExplorePropertyRow _property;
    private StructuredDetailsView? _owner;
    private StructuredDetailRow? _row;

    /// <summary>Creates a reusable row whose controls survive data recycling and language changes.</summary>
    public StructuredDetailsRowView()
    {
        var layout = new Grid();
        layout.Children.Add(_text);
        layout.Children.Add(_link);
        layout.Children.Add(_workflow);
        _link.Content = _linkText;
        _property = new ExplorePropertyRow(string.Empty, layout);
        Content = _property;
        _link.Click += LinkClicked;
        DataContextChanged += ContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Publishes the current row's display values without replacing native focus targets.</summary>
    internal void RefreshText()
    {
        if (_row is not { } row)
        {
            return;
        }

        var text = row.Owner.Resolve(row.Text, row.SharedText);
        _property.Label = row.Value is null ? string.Empty : text;
        if (row.Value is { } value)
        {
            text = row.Owner.Resolve(value);
        }

        var navigable = row.Target is not null;
        var workflow = row.Kind == StructuredDetailRowKind.Workflow;
        _text.Visibility = workflow || navigable ? Visibility.Collapsed : Visibility.Visible;
        _link.Visibility = navigable ? Visibility.Visible : Visibility.Collapsed;
        _workflow.Visibility = workflow ? Visibility.Visible : Visibility.Collapsed;
        _text.Text = text;
        _linkText.Text = text;
        _text.FontFamily = new FontFamily(row.Kind == StructuredDetailRowKind.Text ? "Consolas" : "Segoe UI Variable");
        _text.FontSize = row.Kind is StructuredDetailRowKind.Text or StructuredDetailRowKind.Caption or
            StructuredDetailRowKind.Note or StructuredDetailRowKind.Section
            ? 12
            : 14;
        _text.FontWeight = row.Kind == StructuredDetailRowKind.Title ? FontWeights.SemiBold : FontWeights.Normal;
        _text.Opacity = row.Kind is StructuredDetailRowKind.Caption or StructuredDetailRowKind.Note or
            StructuredDetailRowKind.Section || (row.Kind == StructuredDetailRowKind.Reference && !navigable)
            ? 0.7
            : 1;
        Margin = new Thickness(0, row.Kind is StructuredDetailRowKind.Section or StructuredDetailRowKind.Note ? 10 : 0,
            0, 2);
        var role = row.Kind.ToString();
        string id;
        if (row.Owner.UsesPropertyTree && row.PropertyPath is { } path)
        {
            id = "StructuredDetails.Property." + path;
        }
        else
        {
            var indexed = row.Kind is StructuredDetailRowKind.Property or StructuredDetailRowKind.Reference or
                StructuredDetailRowKind.Section or StructuredDetailRowKind.Line;
            id = "StructuredDetails." + role + (indexed ? "." + row.Index : "");
        }

        AutomationProperties.SetAutomationId(this, id + ".Row");
        var accessibleText = row.Value is null ? text : $"{_property.Label}: {text}";
        AutomationProperties.SetName(this, accessibleText);
        if (row.Owner.UsesPropertyTree)
        {
            RefreshTreeAutomation(id, accessibleText);
        }

        AutomationProperties.SetAutomationId(_text, navigable || workflow ? "" : id);
        AutomationProperties.SetAutomationId(_link, navigable ? id : "");
        AutomationProperties.SetName(_link, accessibleText);
        AutomationProperties.SetAutomationId(_workflow, workflow ? id : "");
        if (workflow)
        {
            row.Owner.MountWorkflow(this, row.Document);
        }
    }

    /// <summary>Names the stock hierarchy item that owns native ExpandCollapse automation, retaining its platform peer.</summary>
    /// <param name="id">The invariant current row or property ordinal-path identity.</param>
    /// <param name="text">The current resolved display text and source value.</param>
    private void RefreshTreeAutomation(string id, string text)
    {
        DependencyObject? ancestor = this;
        while (ancestor is not null)
        {
            if (ancestor is TreeViewItem item)
            {
                AutomationProperties.SetAutomationId(item, id + ".Item");
                AutomationProperties.SetName(item, text);
                return;
            }

            ancestor = VisualTreeHelper.GetParent(ancestor);
        }
    }

    /// <summary>Releases the caller's content before a replacement native row attaches it.</summary>
    internal void ReleaseWorkflowContent()
    {
        var previousContent = TraceEnabled ? _workflow.Content as DependencyObject : null;
        TraceLifecycle("release-before", previousContent: previousContent);
        _workflow.Content = null;
        _row?.Owner.ReleaseWorkflow(this);
        TraceLifecycle("release-after", previousContent: previousContent);
    }

    /// <summary>Attaches content only after the owning view has released any former template parent.</summary>
    /// <param name="content">The caller's retained native workflow content.</param>
    internal void PresentWorkflowContent(UIElement? content)
    {
        TraceLifecycle("present-before", previousContent: content);
        if (!ReferenceEquals(_workflow.Content, content))
        {
            _workflow.Content = content;
        }

        TraceLifecycle("present-after", previousContent: content);
    }

    /// <summary>Detaches an owned row during disposal without disposing the application's workflow content.</summary>
    internal void Detach()
    {
        DetachOwner();
        ReleaseWorkflowContent();
        _row = null;
    }

    /// <summary>Retires content for a changed row while preserving a repeated notification for the exact current item.</summary>
    /// <param name="sender">This native row.</param>
    /// <param name="args">The replacement virtualized data item.</param>
    private void ContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        var wasWorkflow = _row?.Kind == StructuredDetailRowKind.Workflow;
        TraceLifecycle("context-before", args.NewValue);
        if (_row is null || !ReferenceEquals(_row, args.NewValue))
        {
            Detach();
            _row = args.NewValue as StructuredDetailRow;
        }

        if (_row is not null)
        {
            if (IsLoaded)
            {
                AttachOwner();
            }

            RefreshText();
        }

        TraceLifecycle("context-after", args.NewValue, previousWorkflow: wasWorkflow);
    }

    /// <summary>Registers a visible row and resolves the current language after navigation or recycling.</summary>
    /// <param name="sender">This native row.</param>
    /// <param name="args">Native mount notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        TraceLifecycle("loaded-before");
        AttachOwner();
        RefreshText();
        TraceLifecycle("loaded-after");
    }

    /// <summary>Releases a genuinely unmounted row without detaching its newer mount after a delayed notification.</summary>
    /// <param name="sender">This native row.</param>
    /// <param name="args">Native unmount notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        TraceLifecycle("unloaded-before");
        if (IsLoaded)
        {
            TraceLifecycle("unloaded-retained-current-mount");
            return;
        }

        DetachOwner();
        ReleaseWorkflowContent();
        TraceLifecycle("unloaded-after");
    }

    /// <summary>Records bounded, explicitly enabled row-lifecycle evidence without changing native state or retaining owners.</summary>
    /// <param name="stage">The exact callback or content-transfer boundary.</param>
    /// <param name="nextContext">The proposed data context at a context-change boundary.</param>
    /// <param name="previousContent">The borrowed content whose parent is observed before and after a transfer.</param>
    /// <param name="previousWorkflow">Whether this context change began on a workflow row, even if the new role differs.</param>
    /// <remarks>
    ///     MULTITOOL_STRUCTURED_ROW_TRACE=1 enables at most 256 invariant stderr records per process.
    ///     Only current/proposed workflow rows or content transfers are traced. Each record walks at most
    ///     32 ancestors. Runtime hashes correlate observations; reference-equality
    ///     fields independently establish row/item matches. No native layout, template, or playback command runs.
    /// </remarks>
    private void TraceLifecycle(string stage, object? nextContext = null, DependencyObject? previousContent = null,
        bool previousWorkflow = false)
    {
        if (!TraceEnabled || Volatile.Read(ref _traceRecords) >= MaximumTraceRecords)
        {
            return;
        }

        if (!previousWorkflow && _row?.Kind != StructuredDetailRowKind.Workflow &&
            (nextContext as StructuredDetailRow)?.Kind != StructuredDetailRowKind.Workflow &&
            previousContent is null)
        {
            return;
        }

        var sequence = Interlocked.Increment(ref _traceRecords);
        if (sequence > MaximumTraceRecords)
        {
            return;
        }

        try
        {
            ListViewItem? container = null;
            ListView? list = null;
            DependencyObject? ancestor = this;
            for (var depth = 0; ancestor is not null && depth < 32; depth++)
            {
                container ??= ancestor as ListViewItem;
                if (ancestor is ListView owner)
                {
                    list = owner;
                    break;
                }

                ancestor = VisualTreeHelper.GetParent(ancestor);
            }

            var item = container is null || list is null ? null : list.ItemFromContainer(container);
            var next = nextContext as StructuredDetailRow;
            var content = _workflow.Content as DependencyObject;
            Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"STRUCTURED_ROW n={sequence} stage={stage} selfHash={RuntimeHash(this)} loaded={IsLoaded} parentHash={RuntimeHash(VisualTreeHelper.GetParent(this))} rootHash={RuntimeHash(XamlRoot)} rowHash={RuntimeHash(_row)} contextHash={RuntimeHash(DataContext)} documentHash={RuntimeHash(_row?.Document)} kind={_row?.Kind} index={_row?.Index} ownerHash={RuntimeHash(_owner)} rowOwnerHash={RuntimeHash(_row?.Owner)} nextHash={RuntimeHash(nextContext)} nextDocumentHash={RuntimeHash(next?.Document)} sameNext={ReferenceEquals(_row, nextContext)} containerHash={RuntimeHash(container)} itemHash={RuntimeHash(item)} rowIsItem={item is not null && ReferenceEquals(_row, item)} contextIsRow={_row is not null && ReferenceEquals(DataContext, _row)} workflowHash={RuntimeHash(content)} workflowParentHash={RuntimeHash(content is null ? null : VisualTreeHelper.GetParent(content))} previousHash={RuntimeHash(previousContent)} previousParentHash={RuntimeHash(previousContent is null ? null : VisualTreeHelper.GetParent(previousContent))}"));
        }
        catch (Exception error)
        {
            try
            {
                Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"STRUCTURED_ROW n={sequence} stage={stage} diagnosticFailure={error.GetType().Name}"));
            }
            catch (Exception)
            {
                Interlocked.Exchange(ref _traceRecords, MaximumTraceRecords);
            }
        }
    }

    /// <summary>Returns a diagnostic runtime hash without acquiring a reference owner.</summary>
    /// <param name="value">An observed borrowed object, or null.</param>
    /// <returns>Zero for null; otherwise the runtime identity hash, which is not itself an equality proof.</returns>
    private static int RuntimeHash(object? value)
    {
        return value is null ? 0 : RuntimeHelpers.GetHashCode(value);
    }

    /// <summary>Registers this element once with its current shared document control.</summary>
    private void AttachOwner()
    {
        if (ReferenceEquals(_owner, _row?.Owner))
        {
            return;
        }

        DetachOwner();
        _owner = _row?.Owner;
        _owner?.AttachRow(this);
    }

    /// <summary>Removes the native element from display refresh while preserving its recycled data item.</summary>
    private void DetachOwner()
    {
        _owner?.DetachRow(this);
        _owner = null;
    }

    /// <summary>Delegates the exact row to the owning control's source and binding admission checks.</summary>
    /// <param name="sender">The native reference link.</param>
    /// <param name="args">Mouse, keyboard or automation invocation.</param>
    private void LinkClicked(object sender, RoutedEventArgs args)
    {
        if (_row is { } row)
        {
            row.Owner.Navigate(row);
        }
    }
}
