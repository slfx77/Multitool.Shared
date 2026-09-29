namespace Slfx77.Multitool.Core.Operations;

/// <summary>Reports admission identity and a confirmed adapter return without copying accumulated results.</summary>
/// <typeparam name="TResult">The adapter's opaque result type.</typeparam>
/// <param name="JobId">The controller's monotonic admitted identity.</param>
/// <param name="PlannedCount">The number of captured input occurrences.</param>
/// <param name="ConfirmedCount">The number of normally returned adapter results.</param>
/// <param name="HasResult">Whether this update includes a newly returned result.</param>
/// <param name="Result">That result, or the type's default value for the initial update.</param>
/// <remarks>The result reference is borrowed; this record does not deep-copy mutable application data.</remarks>
public sealed record OperationJobProgress<TResult>(
    long JobId,
    int PlannedCount,
    int ConfirmedCount,
    bool HasResult,
    TResult? Result);
