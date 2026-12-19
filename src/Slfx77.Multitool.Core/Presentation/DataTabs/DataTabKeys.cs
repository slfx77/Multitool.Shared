// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Presentation/NOTICE.md in Core for source provenance.

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>The standard Explore &gt; Data tabs in display order, and the rule every tab key follows.</summary>
/// <remarks>
///     Keys are invariant strings rather than an enumeration, so Shared stays general purpose: an application maps
///     its own tab identities onto these keys and adds keys of its own, such as BMT's DialogueViews, RawView and
///     Coverage. A key is one or more ASCII letters or digits. It names the tab's automation identity,
///     <c>Data.Tab.&lt;Key&gt;</c>, and for a standard key also the Shared caption resource of the same name.
/// </remarks>
public static class DataTabKeys
{
    /// <summary>The source's facts and counts (BMT's Summary tab, captioned Overview).</summary>
    public const string Overview = "Overview";

    /// <summary>The record browser.</summary>
    public const string Records = "Records";

    /// <summary>The conversations.</summary>
    public const string Dialogue = "Dialogue";

    /// <summary>The characters and creatures.</summary>
    public const string Actors = "Actors";

    /// <summary>Content drawn as its game draws it, such as a book's pages; shown only when the source offers some.</summary>
    public const string Layouts = "Layouts";

    /// <summary>Valid content the source still holds but no longer uses; captioned Unused Content.</summary>
    public const string Unused = "Unused";

    /// <summary>The generated reports.</summary>
    public const string Reports = "Reports";

    private const string Prefix = "Data.Tab.";

    /// <summary>The seven standard keys in display order: Overview, Records, Dialogue, Actors, Layouts, Unused, Reports.</summary>
    public static IReadOnlyList<string> StandardOrder { get; } =
        Array.AsReadOnly(new[] { Overview, Records, Dialogue, Actors, Layouts, Unused, Reports });

    /// <summary>Whether a key is one of the seven standard keys, compared exactly.</summary>
    /// <param name="key">The key, or null.</param>
    /// <returns>True for a standard key.</returns>
    public static bool IsStandard(string? key)
    {
        return key is not null && StandardOrder.Contains(key, StringComparer.Ordinal);
    }

    /// <summary>Whether a key can name a tab: one or more ASCII letters or digits.</summary>
    /// <param name="key">The key, or null.</param>
    /// <returns>True when the key is valid.</returns>
    public static bool IsValidKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        foreach (var character in key)
        {
            if (!char.IsAsciiLetterOrDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The automation identity of a key's tab, <c>Data.Tab.&lt;Key&gt;</c>.</summary>
    /// <param name="key">A valid key.</param>
    /// <returns>The automation identity.</returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    public static string AutomationId(string key)
    {
        Validate(key, nameof(key));
        return Prefix + key;
    }

    /// <summary>The Shared caption resource of a standard key, <c>Data.Tab.&lt;Key&gt;</c>.</summary>
    /// <param name="key">One of the seven standard keys.</param>
    /// <returns>The resource key of its caption.</returns>
    /// <exception cref="ArgumentException">
    ///     The key is not standard; an application supplies the caption resource of its own keys.
    /// </exception>
    public static string CaptionKey(string key)
    {
        if (!IsStandard(key))
        {
            throw new ArgumentException(
                "Only a standard Data tab has a Shared caption; the application supplies its own tab's caption key.",
                nameof(key));
        }

        return Prefix + key;
    }

    /// <summary>Refuses a key that cannot name a tab.</summary>
    /// <param name="key">The key.</param>
    /// <param name="parameterName">The caller's parameter, for the exception.</param>
    /// <exception cref="ArgumentException">The key is null, empty or holds anything but ASCII letters and digits.</exception>
    internal static void Validate(string? key, string parameterName)
    {
        if (!IsValidKey(key))
        {
            throw new ArgumentException("A Data tab key is one or more ASCII letters or digits.", parameterName);
        }
    }
}
