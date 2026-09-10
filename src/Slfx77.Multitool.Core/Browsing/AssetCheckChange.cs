namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Sets one attached node; a container command includes its known descendants.</summary>
/// <param name="Node">The exact object attached to the controller.</param>
/// <param name="IsChecked">The requested state; null is supported only for leaves.</param>
/// <typeparam name="TNode">The application's node type.</typeparam>
public readonly record struct AssetCheckChange<TNode>(TNode Node, bool? IsChecked) where TNode : class;
