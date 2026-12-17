// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Distinguishes final null-only provider decline from a decoder's own rejection or processing failure.</summary>
/// <remarks>
///     Only the chain constructs this terminal marker after every provider returns null. External providers decline
///     by returning null; their thrown exceptions remain processing failures. This does not identify why each provider
///     declined or prove that an executable is missing. A marker escaping an invoked provider loses fallback eligibility,
///     including composite or reentrant chains, while retaining its identity. Formatter serialization is outside this .NET
///     10 API.
/// </remarks>
[SuppressMessage("Design", "CA1032",
    Justification =
        "Only the chain constructs final universal-decline markers; public constructors would blur provider rejection.")]
#pragma warning disable RCS1194 // Internal chain creation and no obsolete formatter serialization are intentional API constraints.
public sealed class MediaDecoderProvidersDeclinedException : NotSupportedException
{
    /// <summary>Preserves the chain's existing diagnostic for one validated original source name.</summary>
    /// <param name="originalFileName">The immutable input context's already validated basename.</param>
    internal MediaDecoderProvidersDeclinedException(string originalFileName)
        : base($"No registered media decoder is available for '{originalFileName}'.")
    {
    }

    /// <summary>Whether this failure remains a chain's own terminal decline rather than a provider-thrown rejection.</summary>
    /// <remarks>Once a provider throws this marker, eligibility cannot be restored; callers must check this before fallback.</remarks>
    public bool IsFinalChainDecline { get; private set; } = true;

    /// <summary>Conservatively revokes fallback eligibility when a provider propagates a nested chain's exact failure.</summary>
    internal void MarkProviderFailure()
    {
        IsFinalChainDecline = false;
    }
}
#pragma warning restore RCS1194
