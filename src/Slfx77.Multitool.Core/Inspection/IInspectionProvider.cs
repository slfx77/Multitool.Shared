namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Produces owned scalar inspection results under one stable source/target domain.</summary>
/// <typeparam name="TContext">Provider-specific borrowed query context, whose lifetime belongs to the caller.</typeparam>
/// <remarks>
///     Providers define geometry, visibility, ranking and resource admission. This contract adds
///     no clock, source lease, asynchronous dispatch, observer or selection mutation.
/// </remarks>
public interface IInspectionProvider<in TContext>
{
    /// <summary>Gets the exact stable identity and selectable occurrence domain.</summary>
    InspectionDomain Domain { get; }

    /// <summary>Completes one bounded query without exposing a partially populated result collection.</summary>
    /// <param name="context">The exact provider-specific query inputs and borrowed lifetime.</param>
    /// <param name="cancellationToken">Cancellation observed before returning a complete batch.</param>
    /// <returns>Read-only owned scalar evidence, with at most one result per target in provider order.</returns>
    IReadOnlyList<InspectionResult> Query(TContext context, CancellationToken cancellationToken = default);
}
