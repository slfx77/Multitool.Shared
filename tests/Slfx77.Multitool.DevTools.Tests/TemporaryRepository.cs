namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Owns an isolated temporary repository and deletes only its verified absolute directory.</summary>
internal sealed class TemporaryRepository : IDisposable
{
    /// <summary>Creates a uniquely named temporary directory outside repository build-policy inheritance.</summary>
    public TemporaryRepository()
    {
        Root = Path.Combine(Path.GetTempPath(), "multitool-devtools-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    /// <summary>Deletes the verified task-owned temporary directory after a test.</summary>
    public void Dispose()
    {
        var expectedParent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "multitool-devtools-tests"));
        if (!Path.GetFullPath(Root)
                .StartsWith(expectedParent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Temporary test path escaped its owned root.");
        }

        Directory.Delete(Root, true);
    }

    /// <summary>Writes fixture text under the owned temporary directory.</summary>
    public void Write(string relative, string text)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
