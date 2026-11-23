using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using WinRT;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Retains a native row identity with copied presentation values and exact reference authorization.</summary>
/// <remarks>
///     The owning UI thread may replace immutable presentation values for the same admitted row topology.
///     The native row and visual role remain stable. A workflow's ordinal may move as surrounding metadata
///     changes; this does not make source documents mutable or change reference identities.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class StructuredDetailRow : INotifyPropertyChanged
{
    private ObservableCollection<StructuredDetailRow>? _children;
    private bool _expanded;
    private ReadOnlyObservableCollection<StructuredDetailRow>? _readOnlyChildren;

    /// <summary>Creates a row without resolving game objects or acquiring a source owner.</summary>
    /// <param name="owner">The retained shared control.</param>
    /// <param name="document">The exact binding, or null for the empty placeholder.</param>
    /// <param name="kind">The native visual role.</param>
    /// <param name="text">The raw or localized row text.</param>
    /// <param name="index">The stable row ordinal within this document.</param>
    /// <param name="value">Optional property value, separate from its label.</param>
    /// <param name="target">Optional source-bound reference.</param>
    /// <param name="propertyPath">Optional group-qualified property occurrence path.</param>
    /// <param name="parentPath">Optional immediate parent property path.</param>
    /// <param name="sharedText">Whether the text key belongs to the shared catalog.</param>
    internal StructuredDetailRow(StructuredDetailsView owner, StructuredDocument? document,
        StructuredDetailRowKind kind, DocumentText text, int index, DocumentText? value = null,
        InspectionTarget? target = null, bool sharedText = false,
        string? propertyPath = null, string? parentPath = null)
    {
        Owner = owner;
        Document = document;
        Kind = kind;
        Text = text;
        Index = index;
        Value = value;
        Target = target;
        SharedText = sharedText;
        PropertyPath = propertyPath;
        ParentPath = parentPath;
    }

    /// <summary>Gets native data-bound child rows; only the owning inspector mutates this presentation collection.</summary>
    public IReadOnlyList<StructuredDetailRow> Children =>
        _readOnlyChildren is null ? Array.Empty<StructuredDetailRow>() : _readOnlyChildren;

    /// <summary>Gets the owning UI thread's mutable collection behind the native read-only binding.</summary>
    internal ObservableCollection<StructuredDetailRow> MutableChildren
    {
        get
        {
            if (_children is null)
            {
                _children = [];
                _readOnlyChildren = new ReadOnlyObservableCollection<StructuredDetailRow>(_children);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Children)));
            }

            return _children;
        }
    }

    /// <summary>Gets or sets stock TreeView expansion after the owning document/source admission checks.</summary>
    public bool IsExpanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value || !Owner.ChangePropertyExpansion(this, value))
            {
                return;
            }

            _expanded = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
        }
    }

    /// <summary>Gets the invariant property occurrence path, or null for an existing nonproperty row.</summary>
    internal string? PropertyPath { get; }

    /// <summary>Gets the immediate property parent's path, or null for a root or a nonproperty row.</summary>
    internal string? ParentPath { get; }

    /// <summary>Gets the retained tree key; labels and translated strings never determine identity.</summary>
    internal string TreeKey => PropertyPath ?? (Kind == StructuredDetailRowKind.Workflow
        ? "workflow"
        : string.Create(CultureInfo.InvariantCulture, $"row.{Kind}.{Index}"));

    internal StructuredDetailsView Owner { get; }
    internal StructuredDocument? Document { get; private set; }
    internal StructuredDetailRowKind Kind { get; }
    internal DocumentText Text { get; private set; }
    internal DocumentText? Value { get; private set; }
    internal InspectionTarget? Target { get; private set; }
    internal bool SharedText { get; private set; }
    internal int Index { get; private set; }

    /// <summary>Notifies the stock TreeView when current binding expansion changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Updates expansion from already admitted controller state without dispatching another native gesture.</summary>
    /// <param name="expanded">The retained state for this exact ordinal path.</param>
    internal void RestoreExpansion(bool expanded)
    {
        if (_expanded == expanded)
        {
            return;
        }

        _expanded = expanded;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
    }

    /// <summary>Refreshes copied values and binding authority without replacing the row's native container identity.</summary>
    /// <param name="replacement">
    ///     A row with the same owner, role and exact optional reference target; only workflow ordinals
    ///     may move.
    /// </param>
    /// <exception cref="ArgumentException">The replacement changes the retained row's topology.</exception>
    internal void UpdatePresentation(StructuredDetailRow replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (!ReferenceEquals(Owner, replacement.Owner) ||
            (Index != replacement.Index && Kind != StructuredDetailRowKind.Workflow && PropertyPath is null) ||
            Kind != replacement.Kind ||
            !Equals(Target, replacement.Target) || PropertyPath != replacement.PropertyPath ||
            ParentPath != replacement.ParentPath)
        {
            throw new ArgumentException("Retained detail rows require unchanged presentation topology.",
                nameof(replacement));
        }

        Document = replacement.Document;
        Index = replacement.Index;
        Text = replacement.Text;
        Value = replacement.Value;
        Target = replacement.Target;
        SharedText = replacement.SharedText;
    }
}
