namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains reader work required before a source material has an executable interpretation.</summary>
/// <remarks>
///     Inspection may carry encoded candidates without resolving texture choice or pixel-dependent alpha.
///     A writer or renderer must not treat the material's ordinary summary as the completed interpretation.
///     This value describes required work; it does not retain a decoder, callback or source owner.
/// </remarks>
public sealed class SceneMaterialPreparationRequirement
{
    /// <summary>The inclusive UTF-16 character limit for the invariant requirement identifier.</summary>
    public const int MaximumCodeLength = 128;

    /// <summary>The inclusive UTF-16 character limit for the explanation.</summary>
    public const int MaximumReasonLength = 4096;

    /// <summary>Retains an invariant code and explanation exactly, without executing or inferring preparation.</summary>
    /// <param name="code">A nonblank reader-defined machine identifier.</param>
    /// <param name="reason">The specific unresolved interpretation and required preparation.</param>
    /// <exception cref="ArgumentException">Either value is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Either value exceeds its character budget.</exception>
    public SceneMaterialPreparationRequirement(string code, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (code.Length > MaximumCodeLength)
        {
            throw new ArgumentOutOfRangeException(nameof(code));
        }

        if (reason.Length > MaximumReasonLength)
        {
            throw new ArgumentOutOfRangeException(nameof(reason));
        }

        Code = code;
        Reason = reason;
    }

    /// <summary>The exact invariant reader-defined requirement identifier.</summary>
    public string Code { get; }

    /// <summary>The unresolved interpretation; its presence is not permission to assume a default.</summary>
    public string Reason { get; }
}
