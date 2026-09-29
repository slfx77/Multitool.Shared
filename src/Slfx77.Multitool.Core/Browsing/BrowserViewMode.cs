namespace Slfx77.Multitool.Core.Browsing;

/// <summary>The presentation of an existing browser catalog, independent of preview and export selection.</summary>
public enum BrowserViewMode
{
    /// <summary>One metadata row per item.</summary>
    List,

    /// <summary>Virtualized cached artwork with a label and concise metadata.</summary>
    Thumbnails
}
