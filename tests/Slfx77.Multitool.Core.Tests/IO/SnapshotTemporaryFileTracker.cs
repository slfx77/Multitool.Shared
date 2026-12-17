// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>
///     Owns a private temporary directory for one test's snapshots and observes the snapshot-prefixed paths that
///     appear in it, so snapshots of concurrent tests or other test runs in the shared temporary folder are never seen.
/// </summary>
internal sealed class SnapshotTemporaryFileTracker : IDisposable
{
    private readonly HashSet<string> _observed = new(StringComparer.Ordinal);

    /// <summary>Gets the private directory to pass to the snapshot factories.</summary>
    internal string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("multitool-seekable-test-").FullName;

    /// <summary>Gets the task-created paths observed while the test's own input was being read.</summary>
    internal IReadOnlyCollection<string> Observed => _observed;

    /// <summary>Records the snapshot-prefixed paths present in the private directory.</summary>
    internal void Observe()
    {
        foreach (var path in System.IO.Directory.EnumerateFiles(Directory,
                     SeekableInputSnapshot.TemporaryFilePrefix + "*.tmp", SearchOption.TopDirectoryOnly))
        {
            _observed.Add(path);
        }
    }

    /// <summary>Removes the private directory and anything a failed test left in it.</summary>
    public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);
}
