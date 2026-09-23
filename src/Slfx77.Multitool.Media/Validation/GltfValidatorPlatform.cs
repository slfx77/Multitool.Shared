namespace Slfx77.Multitool.Media.Validation;

/// <summary>The pinned release archive and exact payload members for one runtime identifier.</summary>
public sealed class GltfValidatorPlatform
{
    /// <summary>Retains one platform entry already validated by the pin parser.</summary>
    /// <param name="runtimeIdentifier">win-x64, linux-x64 or osx-x64.</param>
    /// <param name="archive">The release asset file name.</param>
    /// <param name="url">The https://github.com/ download URL ending in the archive name.</param>
    /// <param name="assetId">The GitHub release asset identifier, when recorded.</param>
    /// <param name="bytes">The archive length.</param>
    /// <param name="sha256">The archive's lowercase hexadecimal SHA-256.</param>
    /// <param name="members">Every payload member in pin order.</param>
    /// <param name="executable">The single member marked executable.</param>
    internal GltfValidatorPlatform(string runtimeIdentifier, string archive, Uri url, long? assetId, long bytes,
        string sha256, IReadOnlyList<GltfValidatorPinMember> members, GltfValidatorPinMember executable)
    {
        RuntimeIdentifier = runtimeIdentifier;
        Archive = archive;
        Url = url;
        AssetId = assetId;
        Bytes = bytes;
        Sha256 = sha256;
        Members = members;
        Executable = executable;
    }

    /// <summary>The runtime identifier this payload runs on: win-x64, linux-x64 or osx-x64.</summary>
    public string RuntimeIdentifier { get; }

    /// <summary>The release asset file name.</summary>
    public string Archive { get; }

    /// <summary>The HTTPS download URL of the release asset.</summary>
    public Uri Url { get; }

    /// <summary>The GitHub release asset identifier, or null when the pin does not record one.</summary>
    public long? AssetId { get; }

    /// <summary>The exact archive length in bytes.</summary>
    public long Bytes { get; }

    /// <summary>The archive's lowercase hexadecimal SHA-256 measured by Multitool.</summary>
    public string Sha256 { get; }

    /// <summary>Every file of the restored payload, in pin order; nothing else belongs in the payload directory.</summary>
    public IReadOnlyList<GltfValidatorPinMember> Members { get; }

    /// <summary>The validator executable member.</summary>
    public GltfValidatorPinMember Executable { get; }
}
