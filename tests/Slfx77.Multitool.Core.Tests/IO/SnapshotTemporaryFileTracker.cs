// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Observes only new snapshot-prefixed paths without reading, deleting, or enumerating unrelated temporary files.</summary>
internal sealed class SnapshotTemporaryFileTracker
{
    private readonly HashSet<string> _existing = Paths().ToHashSet(StringComparer.Ordinal);
    private readonly HashSet<string> _observed = new(StringComparer.Ordinal);

    /// <summary>Gets the task-created paths observed while the test's own input was being read.</summary>
    internal IReadOnlyCollection<string> Observed => _observed;

    /// <summary>Records snapshot-prefixed paths that appeared after this test began.</summary>
    internal void Observe()
    {
        foreach (var path in Paths())
        {
            if (!_existing.Contains(path))
            {
                _observed.Add(path);
            }
        }
    }

    /// <summary>Lists only this implementation's distinctive temporary-file prefix.</summary>
    /// <returns>The currently visible snapshot paths.</returns>
    private static IEnumerable<string> Paths()
    {
        return Directory.EnumerateFiles(Path.GetTempPath(),
            SeekableInputSnapshot.TemporaryFilePrefix + "*.tmp", SearchOption.TopDirectoryOnly);
    }
}
