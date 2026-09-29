namespace Slfx77.Multitool.Core.Models;

/// <summary>The declared relationship between source vertex positions and the skin's joint transforms.</summary>
public enum SceneSkinBindMode
{
    /// <summary>Each joint contribution applies its authored inverse bind followed by the joint's world transform.</summary>
    InverseBind,

    /// <summary>Joint contributions apply the joint's world transform directly, without an inverse-bind conversion.</summary>
    /// <remarks>
    ///     Positions are already in the applicable joint coordinate frame. This retains sources whose joint
    ///     transforms may be singular, such as a zero scale, without inventing an inverse. The inverse-bind list is
    ///     either absent or contains exact identities. Authored influences remain separate and unchanged; readers
    ///     must declare this mode only when direct joint-space interpretation is the source behavior. Source-specific
    ///     one-joint assignments or flat hierarchies are not inferred from the mode. Legacy consumers require explicit
    ///     lowering even when all stored matrices happen to be identity.
    /// </remarks>
    JointLocalIdentity
}
