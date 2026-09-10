namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Reports only final changed states after an entire selection operation is committed.</summary>
/// <typeparam name="TNode">The application's node type.</typeparam>
public sealed class AssetChecksChangedEventArgs<TNode> : EventArgs where TNode : class
{
    internal AssetChecksChangedEventArgs(IReadOnlyList<AssetCheckChange<TNode>> changes, int selectedCount)
    {
        Changes = changes;
        SelectedCount = selectedCount;
    }

    /// <summary>Changed nodes in attached tree order, with their final states.</summary>
    public IReadOnlyList<AssetCheckChange<TNode>> Changes { get; }

    /// <summary>The number of checked export identities after the operation.</summary>
    public int SelectedCount { get; }
}
