namespace Slfx77.Multitool.Core.Documents;

/// <summary>Bounded display text and its exact original-byte advancement, independent of encoded character width.</summary>
/// <param name="Text">Safe display text; valid tabs and line breaks are retained.</param>
/// <param name="ConsumedByteCount">Bytes consumed from the supplied page, including an initial matching BOM.</param>
/// <param name="HadInvalidBytes">Whether malformed or incomplete encoded characters required replacement.</param>
public sealed record AssetContentTextPage(string Text, int ConsumedByteCount, bool HadInvalidBytes);
