namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Controls native byte retention without changing exact typed source semantics.</summary>
public enum ModelNativeDetail
{
    /// <summary>Retain native metadata without optional full raw blocks.</summary>
    Metadata,

    /// <summary>Retain full native blocks within the document's explicit byte budgets.</summary>
    Full
}
