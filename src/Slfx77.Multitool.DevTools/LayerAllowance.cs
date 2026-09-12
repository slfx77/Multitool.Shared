namespace Slfx77.Multitool.DevTools;

/// <summary>Permits one dependency the layering would otherwise reject, and records why.</summary>
/// <remarks>
///     An allowance suppresses a violation but never hides it: every applied allowance is reported with the
///     number of dependencies it covered, so one that silently widens is a visible number rather than a quiet
///     permission. The reason is required.
/// </remarks>
/// <param name="From">A <see cref="PathGlob" /> pattern matching the depending file.</param>
/// <param name="To">A <see cref="PathGlob" /> pattern matching the depended-upon file.</param>
/// <param name="Reason">Why this dependency is permitted; an empty reason is a configuration error.</param>
public sealed record LayerAllowance(string From, string To, string Reason);
