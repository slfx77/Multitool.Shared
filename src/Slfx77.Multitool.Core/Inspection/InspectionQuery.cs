namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Opaque single-use query admission token minted by one inspection selection controller.</summary>
/// <remarks>
///     The provider separately captures the actual camera, sample, viewport and visibility
///     context. This token neither certifies a rendered frame nor owns source or pose memory.
/// </remarks>
public sealed class InspectionQuery
{
    /// <summary>Retains the exact domain admitted by the creating controller.</summary>
    /// <param name="domain">Current stable source/catalog mapping.</param>
    internal InspectionQuery(InspectionDomain domain)
    {
        Domain = domain;
    }

    /// <summary>Gets the stable source/catalog domain of this query.</summary>
    public InspectionDomain Domain { get; }
}
