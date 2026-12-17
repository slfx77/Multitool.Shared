namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Identifies where an external-tool selection originated.</summary>
public enum ExternalToolSource
{
    /// <summary>An explicit command-line selection.</summary>
    Explicit,

    /// <summary>The machine-shared external-tool settings store.</summary>
    SavedSetting,

    /// <summary>A fully qualified directory in PATH.</summary>
    Path,

    /// <summary>A caller-supplied known installation directory.</summary>
    KnownInstall
}
