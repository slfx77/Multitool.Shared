namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Reports only final changed states after an entire selection operation is committed.</summary>
/// <typeparam name="TNode">The application's node type.</typeparam>
public sealed class AssetChecksChangedEventArgs<TNode> : EventArgs where TNode : class
{
    /// <summary>Stores the controller's immutable final change list and committed export count.</summary>
    /// <param name="changes">Only nodes whose final state differs from their state before the operation.</param>
    /// <param name="selectedCount">The committed count of checked export identities.</param>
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
