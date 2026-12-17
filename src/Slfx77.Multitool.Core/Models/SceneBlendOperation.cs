namespace Slfx77.Multitool.Core.Models;

/// <summary>Combines the source color times its factor and the destination color times its factor.</summary>
/// <remarks>
///     Every operation, including Min and Max, uses the factored terms. A reader adapting an API
///     whose minimum/maximum operation ignores factors must declare unit factors explicitly.
/// </remarks>
public enum SceneBlendOperation
{
    /// <summary>Adds the two factored terms.</summary>
    Add,

    /// <summary>Subtracts the factored destination from the factored source.</summary>
    Subtract,

    /// <summary>Subtracts the factored source from the factored destination.</summary>
    ReverseSubtract,

    /// <summary>Selects the componentwise minimum of the two factored terms.</summary>
    Min,

    /// <summary>Selects the componentwise maximum of the two factored terms.</summary>
    Max
}
