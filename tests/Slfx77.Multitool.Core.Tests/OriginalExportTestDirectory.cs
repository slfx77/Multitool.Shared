namespace Slfx77.Multitool.Core.Tests;

/// <summary>Owns only a unique directory used for synthetic original-export inputs and outputs.</summary>
internal sealed class OriginalExportTestDirectory : IDisposable
{
    /// <summary>Creates an isolated synthetic directory without touching sources or existing exports.</summary>
    internal OriginalExportTestDirectory()
    {
        Root = Path.Combine(Path.GetTempPath(), "multitool-original-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    /// <summary>The exact owned root used by this fixture.</summary>
    internal string Root { get; }

    /// <summary>The initially absent output directory beneath the owned root.</summary>
    internal string Output => Path.Combine(Root, "output");

    /// <summary>Removes only the synthetic tree created by this fixture.</summary>
    public void Dispose()
    {
        Directory.Delete(Root, true);
    }
}
