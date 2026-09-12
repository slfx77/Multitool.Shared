namespace Slfx77.Multitool.DevTools;

/// <summary>Reports one static dependency that runs against the declared layering.</summary>
/// <param name="Rule">Which rule rejected it: <c>layer-order</c> or <c>peer-isolation</c>.</param>
/// <param name="EdgeKind">The inventory edge kind that carried the dependency.</param>
/// <param name="Resolution">
///     How the analyzer resolved the dependency. A <c>declared-target-runtime-dispatch</c> call names the
///     declared target rather than the runtime one, so the reported target is the contract, not the callee.
/// </param>
/// <param name="FromLayer">The depending file's layer.</param>
/// <param name="FromPartition">The pattern that claimed the depending file.</param>
/// <param name="FromFile">The depending file.</param>
/// <param name="From">The depending inventory node identity.</param>
/// <param name="ToLayer">The depended-upon file's layer.</param>
/// <param name="ToPartition">The pattern that claimed the depended-upon file.</param>
/// <param name="ToFile">The depended-upon file.</param>
/// <param name="To">The depended-upon inventory node identity.</param>
/// <param name="Occurrences">How many inventory edges reported this same dependency.</param>
public sealed record LayerViolation(
    string Rule,
    string EdgeKind,
    string Resolution,
    string FromLayer,
    string FromPartition,
    string FromFile,
    string From,
    string ToLayer,
    string ToPartition,
    string ToFile,
    string To,
    int Occurrences);
