// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Code;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that coloring never changes a script's text and that words get the color of their place.</summary>
public sealed class CodeTokenizerTests
{
    private const string Script = "scn MyScript\r\n\r\nshort bDone ; once\r\nref rActor\r\n\r\nBegin OnActivate Player\r\n" +
        "\tif bDone == 0 && MyDoor.GetLocked\r\n\t\tset MyQuest.stage to 1.5\r\n\t\tShowMessage MyMessage\r\n\t\tset rActor to GetSelf\r\n\tendif\r\nEnd\r\n";

    private const string Papyrus = "Scriptname Gate extends ObjectReference\n{Opens\nonce.}\nQuest Property MainQuest Auto\n" +
        "Function Open(int count) ; now\n  MainQuest.SetStage(0x10)\n  Debug.Trace(\"a \\\"b\\\"\")\nEndFunction\n";

    [Theory]
    [InlineData(CodeLanguage.Text, Script)]
    [InlineData(CodeLanguage.Geck, Script)]
    [InlineData(CodeLanguage.Geck, "\"open text\r\n.5 % \u00e9 ;")]
    [InlineData(CodeLanguage.Papyrus, Papyrus)]
    [InlineData(CodeLanguage.Papyrus, "{never closed\n;/ nor this")]
    [InlineData(CodeLanguage.PapyrusListing, ".function Open\n  CALLMETHOD SetStage ::MainQuest_var ::temp0 16 ;@line 4\n")]
    [InlineData(CodeLanguage.Geck, "")]
    public void PiecesCoverTheText(CodeLanguage language, string text)
    {
        int at = 0;
        foreach (var token in CodeTokenizer.Tokenize(text, language))
        {
            Assert.Equal(at, token.Start);
            Assert.True(token.Length > 0);
            at += token.Length;
        }
        Assert.Equal(text.Length, at);
    }

    [Theory]
    [InlineData("scn", CodeTokenKind.Keyword)]
    [InlineData("MyScript", CodeTokenKind.Type)]
    [InlineData("bDone", CodeTokenKind.Variable)]
    [InlineData("; once", CodeTokenKind.Comment)]
    [InlineData("OnActivate", CodeTokenKind.Type)]
    [InlineData("GetLocked", CodeTokenKind.Command)]
    [InlineData("MyDoor", CodeTokenKind.Reference)]
    [InlineData("1.5", CodeTokenKind.Number)]
    [InlineData("ShowMessage", CodeTokenKind.Command)]
    [InlineData("MyMessage", CodeTokenKind.Argument)]
    [InlineData("GetSelf", CodeTokenKind.Reference)]
    public void GeckWordsHaveTheirKind(string word, CodeTokenKind kind) => Assert.Equal(kind,
        KindOf(Script, CodeTokenizer.Tokenize(Script, CodeLanguage.Geck, name => name is "MyDoor" or "MyQuest"), word));

    [Theory]
    [InlineData("Gate", CodeTokenKind.Type)]
    [InlineData("{Opens\nonce.}", CodeTokenKind.Comment)]
    [InlineData("Quest", CodeTokenKind.Type)]
    [InlineData("MainQuest", CodeTokenKind.Variable)]
    [InlineData("SetStage", CodeTokenKind.Command)]
    [InlineData("0x10", CodeTokenKind.Number)]
    [InlineData("\"a \\\"b\\\"\"", CodeTokenKind.String)]
    public void PapyrusWordsHaveTheirKind(string word, CodeTokenKind kind) =>
        Assert.Equal(kind, KindOf(Papyrus, CodeTokenizer.Tokenize(Papyrus, CodeLanguage.Papyrus), word));

    private static CodeTokenKind KindOf(string text, IReadOnlyList<CodeToken> tokens, string word) =>
        tokens.First(token => text.Substring(token.Start, token.Length) == word).Kind;
}
