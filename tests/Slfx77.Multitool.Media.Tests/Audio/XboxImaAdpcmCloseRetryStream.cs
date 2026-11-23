// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Lets ownership tests observe a retained close prerequisite and its explicit retry.</summary>
internal sealed class XboxImaAdpcmCloseRetryStream(byte[] bytes) : MemoryStream(bytes, false)
{
    internal int CloseAttempts { get; private set; }

    /// <summary>
    ///     Counts each close attempt, returns a failed task on the first attempt and delegates later attempts to the
    ///     backing memory stream.
    /// </summary>
    public override ValueTask DisposeAsync()
    {
        CloseAttempts++;
        if (CloseAttempts == 1)
        {
            return ValueTask.FromException(new IOException("synthetic close failure"));
        }

        return base.DisposeAsync();
    }
}
