namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Describes the outcome of locating and admitting an external executable.</summary>
public enum ExternalToolLookupStatus
{
    /// <summary>An executable satisfies the configured metadata requirements.</summary>
    Found,

    /// <summary>No executable was discovered.</summary>
    NotFound,

    /// <summary>An explicit or saved path is invalid, unavailable, or points to the wrong entry kind.</summary>
    SelectionInvalid,

    /// <summary>The shared settings store could not be read; discovery was not used as fallback.</summary>
    SettingsInvalid,

    /// <summary>A candidate lacks the Unix executable permission bits.</summary>
    NotExecutable,

    /// <summary>The requested version metadata is absent, unreadable, or ambiguous.</summary>
    VersionUnknown,

    /// <summary>A candidate's metadata version is below the configured minimum.</summary>
    VersionTooOld
}
