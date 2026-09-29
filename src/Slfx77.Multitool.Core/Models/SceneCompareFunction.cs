namespace Slfx77.Multitool.Core.Models;

/// <summary>Names a scalar comparison independently of any source format's numeric identifiers.</summary>
/// <remarks>
///     The containing state defines the left and right operands. Equal and NotEqual use exact
///     numeric comparison rather than a tolerance.
/// </remarks>
public enum SceneCompareFunction
{
    /// <summary>No comparison passes.</summary>
    Never,

    /// <summary>The left operand is less than the right operand.</summary>
    Less,

    /// <summary>The operands are equal.</summary>
    Equal,

    /// <summary>The left operand is less than or equal to the right operand.</summary>
    LessEqual,

    /// <summary>The left operand is greater than the right operand.</summary>
    Greater,

    /// <summary>The operands are unequal.</summary>
    NotEqual,

    /// <summary>The left operand is greater than or equal to the right operand.</summary>
    GreaterEqual,

    /// <summary>Every comparison passes.</summary>
    Always
}
