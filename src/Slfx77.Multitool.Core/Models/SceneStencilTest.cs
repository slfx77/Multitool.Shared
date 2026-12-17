namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains stencil-test enablement, reference, masks and outcome-specific updates.</summary>
/// <remarks>
///     The comparison's left operand is Reference &amp; ReadMask and its right operand is the stored
///     stencil value &amp; ReadMask. Only bits selected by WriteMask may change. Values are retained as unsigned
///     32-bit declarations, without assuming an eight-bit backend surface or truncating high bits.
/// </remarks>
public sealed class SceneStencilTest
{
    /// <summary>Creates immutable stencil state without selecting a stencil surface or mapping source enum identifiers.</summary>
    /// <param name="compare">The comparison between the masked reference and masked stored value.</param>
    /// <param name="reference">The exact unsigned reference, used by the comparison and Replace operation.</param>
    /// <param name="readMask">The mask applied to both comparison operands.</param>
    /// <param name="writeMask">The mask selecting which stored bits an update may change.</param>
    /// <param name="failOperation">The operation when the stencil comparison fails.</param>
    /// <param name="depthFailOperation">The operation when stencil passes but an enabled depth test fails.</param>
    /// <param name="passOperation">The operation when stencil passes and the depth test passes or is disabled.</param>
    /// <param name="enabled">Whether stencil testing is enabled; disabling it retains all other fields.</param>
    /// <exception cref="ArgumentOutOfRangeException">A comparison or operation is undefined.</exception>
    public SceneStencilTest(SceneCompareFunction compare, uint reference, uint readMask, uint writeMask,
        SceneStencilOperation failOperation = SceneStencilOperation.Keep,
        SceneStencilOperation depthFailOperation = SceneStencilOperation.Keep,
        SceneStencilOperation passOperation = SceneStencilOperation.Keep, bool enabled = true)
    {
        if (!Enum.IsDefined(compare))
        {
            throw new ArgumentOutOfRangeException(nameof(compare));
        }

        if (!Enum.IsDefined(failOperation))
        {
            throw new ArgumentOutOfRangeException(nameof(failOperation));
        }

        if (!Enum.IsDefined(depthFailOperation))
        {
            throw new ArgumentOutOfRangeException(nameof(depthFailOperation));
        }

        if (!Enum.IsDefined(passOperation))
        {
            throw new ArgumentOutOfRangeException(nameof(passOperation));
        }

        Compare = compare;
        Reference = reference;
        ReadMask = readMask;
        WriteMask = writeMask;
        FailOperation = failOperation;
        DepthFailOperation = depthFailOperation;
        PassOperation = passOperation;
        Enabled = enabled;
    }

    /// <summary>The comparison between masked reference and masked stored stencil.</summary>
    public SceneCompareFunction Compare { get; }

    /// <summary>The exact source reference, without truncation to the current backend surface.</summary>
    public uint Reference { get; }

    /// <summary>The mask selecting reference and stored bits used by the comparison.</summary>
    public uint ReadMask { get; }

    /// <summary>The mask selecting stored bits that may be changed by an operation.</summary>
    public uint WriteMask { get; }

    /// <summary>The operation when the stencil comparison fails.</summary>
    public SceneStencilOperation FailOperation { get; }

    /// <summary>The operation when stencil passes and an enabled depth comparison fails.</summary>
    public SceneStencilOperation DepthFailOperation { get; }

    /// <summary>The operation when stencil passes and depth passes or is disabled.</summary>
    public SceneStencilOperation PassOperation { get; }

    /// <summary>Whether stencil testing is enabled; disabled state retains all authored parameters.</summary>
    public bool Enabled { get; }
}
