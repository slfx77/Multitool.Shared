using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Supplies only format-owned labels while exercising production tile generation and publication behavior.</summary>
internal sealed class ThumbnailCacheTestItem : ThumbnailItem<int>
{
    /// <summary>Gets the test metadata caption.</summary>
    public override string Caption => "thumbnail";

    /// <summary>Gets the test's absence of an application provenance badge.</summary>
    public override string Badge => string.Empty;
}
