// SPDX-License-Identifier: 0BSD

using System.Text.RegularExpressions;
using Slfx77.Multitool.Core.Dialogue.Browse;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>
///     The embedded en-US catalog holds every Dialogue key the conversation types read, and no Dialogue value names a
///     word from the BlockedWords.txt test data. A catalog that lacks a key returns the key itself, so a missing key
///     would otherwise show as raw text.
/// </summary>
public sealed class ConversationStringsTests
{
    private const string Prefix = "Dialogue.";

    private const string BlockedWordsResource = "Slfx77.Multitool.Core.Tests.Dialogue.BlockedWords.txt";

    /// <summary>Every key the Lines and Browse types use is in the en-US catalog with non-blank text.</summary>
    [Fact]
    public void EveryDialogueKeyExists()
    {
        var strings = EnglishStrings();
        string[] keys =
        [
            .. ConversationLinesText.Keys,
            "Dialogue.Audio",
            "Dialogue.LineDetails",
            "Dialogue.Browse.Search",
            "Dialogue.Browse.Topics",
            ConversationBrowseTree.UnassignedKey,
            ConversationSpeakerTree.AlsoSaidKey,
            ConversationBrowseSource.DetailKey,
            ConversationBrowseSource.CountKey,
            ConversationBrowseSource.CountOfKey,
            ConversationBrowseSource.OneTopicKey,
            ConversationBrowseSource.TopicCountKey,
            ConversationBrowseSource.FilteredTopicsKey
        ];

        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            keys.Order(StringComparer.Ordinal),
            strings.Keys.Where(key => key.StartsWith(Prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.All(keys, key =>
        {
            Assert.StartsWith(Prefix, key, StringComparison.Ordinal);
            var text = Assert.Contains(key, strings);
            Assert.False(string.IsNullOrWhiteSpace(text));
        });
    }

    /// <summary>No Dialogue value in the en-US catalog contains a blocked word as a whole word, in any case.</summary>
    [Fact]
    public void NoBlockedWordsInDialogueStrings()
    {
        var words = BlockedWords();
        var values = EnglishStrings().Where(entry => entry.Key.StartsWith(Prefix, StringComparison.Ordinal)).ToArray();

        Assert.NotEmpty(words);
        Assert.NotEmpty(values);
        Assert.All(values, entry =>
        {
            var found = words.Where(word => Regex.IsMatch(entry.Value, @"\b" + Regex.Escape(word) + @"\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToArray();
            Assert.True(found.Length == 0, $"{entry.Key} contains {string.Join(", ", found)}.");
        });
    }

    /// <summary>The non-blank lines of the embedded BlockedWords.txt test data, trimmed.</summary>
    /// <returns>The blocked words.</returns>
    private static string[] BlockedWords()
    {
        using var stream = typeof(ConversationStringsTests).Assembly.GetManifestResourceStream(BlockedWordsResource)
                           ?? throw new InvalidOperationException("The blocked word list resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>The embedded en-US strings as the shared catalog loaded them, with no fallback to the key.</summary>
    /// <returns>The en-US key and text pairs.</returns>
    private static IReadOnlyDictionary<string, string> EnglishStrings() => SharedStrings.Resources["en-US"];
}
