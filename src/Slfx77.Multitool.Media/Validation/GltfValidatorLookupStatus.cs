namespace Slfx77.Multitool.Media.Validation;

/// <summary>Describes how one Khronos glTF Validator search ended.</summary>
public enum GltfValidatorLookupStatus
{
    /// <summary>A usable validator was found; the lookup carries its location.</summary>
    Found,

    /// <summary>No source held a validator; the problem names the restore command.</summary>
    NotFound,

    /// <summary>The explicit path or the first nonblank environment override was relative or named no file.</summary>
    /// <remarks>An invalid override stops the search instead of silently selecting a different validator.</remarks>
    OverrideInvalid,

    /// <summary>The per-user payload directory exists but its executable does not match the pinned SHA-256.</summary>
    /// <remarks>An invalid payload stops the search instead of silently selecting a different validator.</remarks>
    PayloadInvalid,

    /// <summary>A candidate reported a version other than the pinned one while the pinned version was required.</summary>
    VersionMismatch,

    /// <summary>
    ///     No pinned payload runs on this operating system and process architecture, and no override or
    ///     legacy candidate supplied a validator.
    /// </summary>
    UnsupportedPlatform,

    /// <summary>
    ///     A candidate could not be started, did not finish its version probe in time, printed no
    ///     recognizable version banner, or could not be hashed.
    /// </summary>
    ProbeFailed
}
