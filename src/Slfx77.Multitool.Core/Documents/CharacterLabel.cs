using System.Globalization;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>Selects an actor's display label without constructing or changing its source identity.</summary>
/// <remarks>
///     Captions are not unique identities and must not be used as cache keys, record references or source hashes.
///     Adapters determine whether a supplied native identifier is valid for their format.
/// </remarks>
public static class CharacterLabel
{
    /// <summary>Selects the first nonblank source label, then an invariant dump offset, then a localized unnamed label.</summary>
    /// <param name="displayName">The authored display name, retained exactly when nonblank.</param>
    /// <param name="editorId">The authored editor identifier used when no display name is available.</param>
    /// <param name="nativeId">An adapter-validated native or FormID display string, retained without reformatting.</param>
    /// <param name="dumpOffset">A source offset displayed as an uppercase hexadecimal value with a 0x prefix.</param>
    /// <returns>Immutable raw source text or the shared unnamed-actor resource expression.</returns>
    public static DocumentText Select(string? displayName = null, string? editorId = null,
        string? nativeId = null, ulong? dumpOffset = null)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return DocumentText.Raw(displayName);
        }

        if (!string.IsNullOrWhiteSpace(editorId))
        {
            return DocumentText.Raw(editorId);
        }

        if (!string.IsNullOrWhiteSpace(nativeId))
        {
            return DocumentText.Raw(nativeId);
        }

        if (dumpOffset is { } offset)
        {
            return DocumentText.Raw("0x" + offset.ToString("X", CultureInfo.InvariantCulture));
        }

        return DocumentText.Resource("Characters.Unnamed");
    }
}
