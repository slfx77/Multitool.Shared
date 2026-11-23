namespace Slfx77.Multitool.Media.Processes;

/// <summary>Retires only an exclusively created process-input file and its empty private directory.</summary>
/// <remarks>
///     The existing MediaInputOwner serializes handle release before this storage prerequisite.
///     Successful deletion stages are retained across retries; unexpected children are never removed.
/// </remarks>
internal sealed class MediaProcessInputFileStorage : IAsyncDisposable
{
    private readonly string _directory;
    private readonly Lock _gate = new();
    private bool _directoryDeleted;
    private bool _fileDeleted;
    private string? _path;

    /// <summary>Adopts an exclusively created private directory without owning its caller-provided parent.</summary>
    /// <param name="directory">The exact directory created by this factory attempt.</param>
    internal MediaProcessInputFileStorage(string directory)
    {
        _directory = directory;
    }

    /// <summary>Deletes the owned file before its empty directory, retaining failed and later stages for retry.</summary>
    /// <returns>Completion after both deletion stages succeed; completed repeats do nothing.</returns>
    /// <exception cref="IOException">The file is still held or the directory contains an unexpected child.</exception>
    /// <exception cref="UnauthorizedAccessException">An owned deletion is denied.</exception>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (!_fileDeleted)
            {
                if (_path is not null)
                {
                    File.Delete(_path);
                }

                _fileDeleted = true;
            }

            if (!_directoryDeleted)
            {
                Directory.Delete(_directory, false);
                _directoryDeleted = true;
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Adopts the exact file only after its exclusive creation succeeds.</summary>
    /// <param name="path">The successfully created process-input path.</param>
    /// <exception cref="InvalidOperationException">A file was already adopted or storage retirement has started.</exception>
    internal void AdoptFile(string path)
    {
        lock (_gate)
        {
            if (_path is not null || _fileDeleted || _directoryDeleted)
            {
                throw new InvalidOperationException("Process-input storage cannot adopt another file.");
            }

            _path = path;
        }
    }
}
