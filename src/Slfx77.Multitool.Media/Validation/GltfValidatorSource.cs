namespace Slfx77.Multitool.Media.Validation;

/// <summary>Identifies which search step supplied a Khronos glTF Validator executable.</summary>
public enum GltfValidatorSource
{
    /// <summary>The caller's explicit executable path.</summary>
    Explicit,

    /// <summary>The first nonblank configured environment variable.</summary>
    Environment,

    /// <summary>The restored per-user payload for this runtime identifier, identified by its pinned SHA-256.</summary>
    UserPayload,

    /// <summary>A caller-supplied legacy candidate path.</summary>
    Legacy,

    /// <summary>The platform executable name found in a PATH directory.</summary>
    SearchPath
}
