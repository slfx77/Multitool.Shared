namespace Slfx77.Multitool.Core.Assets;

/// <summary>Identifies an asset by source and virtual path, never by basename alone.</summary>
public sealed record AssetReference
{
    /// <summary>Creates an asset identity with a normalized source-relative path.</summary>
    /// <param name="sourceId">The owning source's stable identity.</param>
    /// <param name="path">The virtual path, including any container/resource identity.</param>
    public AssetReference(string sourceId, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        SourceId = sourceId;
        Path = AssetPath.Normalize(path);
    }

    /// <summary>The source identity.</summary>
    public string SourceId { get; }

    /// <summary>The slash-separated relative virtual path.</summary>
    public string Path { get; }
}
