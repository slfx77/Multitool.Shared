namespace Slfx77.Multitool.DevTools;

/// <summary>Counts how much one recorded allowance actually permitted.</summary>
/// <param name="From">The allowance's depending-file pattern.</param>
/// <param name="To">The allowance's depended-upon-file pattern.</param>
/// <param name="Reason">The recorded reason.</param>
/// <param name="Occurrences">
///     How many dependencies it covered. A zero here is an allowance that no longer applies and can be removed;
///     a growing number is an allowance widening without anyone deciding to widen it.
/// </param>
public sealed record LayerAllowanceUse(string From, string To, string Reason, int Occurrences);
