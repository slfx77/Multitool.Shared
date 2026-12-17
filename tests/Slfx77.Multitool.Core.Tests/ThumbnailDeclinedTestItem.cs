using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>A movie-like adapter that chooses its own declined glyph, distinct from its no-artwork marker.</summary>
internal sealed class ThumbnailDeclinedTestItem : ThumbnailItem<int>
{
    /// <summary>The Segoe Fluent film glyph this adapter shows when its producer declines artwork.</summary>
    internal const string FilmGlyph = "";

    /// <summary>Gets the test metadata caption.</summary>
    public override string Caption => "movie";

    /// <summary>Gets the test's absence of an application provenance badge.</summary>
    public override string Badge => string.Empty;

    /// <summary>Gets the adapter-chosen declined marker.</summary>
    public override string DeclinedGlyph => FilmGlyph;
}
