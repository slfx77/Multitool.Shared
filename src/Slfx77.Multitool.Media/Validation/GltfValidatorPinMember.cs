namespace Slfx77.Multitool.Media.Validation;

/// <summary>One pinned file of a restored Khronos glTF Validator payload.</summary>
public sealed class GltfValidatorPinMember
{
    /// <summary>Retains one member already validated by the pin parser.</summary>
    /// <param name="path">The safe relative forward-slash path inside the payload directory.</param>
    /// <param name="bytes">The exact file length.</param>
    /// <param name="sha256">The lowercase hexadecimal SHA-256.</param>
    /// <param name="executable">Whether this member is the validator executable.</param>
    internal GltfValidatorPinMember(string path, long bytes, string sha256, bool executable)
    {
        Path = path;
        Bytes = bytes;
        Sha256 = sha256;
        Executable = executable;
    }

    /// <summary>The relative forward-slash path inside the payload directory, such as docs/validation.schema.json.</summary>
    public string Path { get; }

    /// <summary>The exact file length in bytes.</summary>
    public long Bytes { get; }

    /// <summary>The lowercase hexadecimal SHA-256 measured by Multitool; upstream publishes no digests.</summary>
    public string Sha256 { get; }

    /// <summary>Whether this member is the validator executable; exactly one member per platform is.</summary>
    public bool Executable { get; }
}
