// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>Reports a Data tab fill that threw for the current source; the tab stays fillable.</summary>
public sealed class DataTabFillFailedEventArgs : EventArgs
{
    /// <summary>Creates the report.</summary>
    /// <param name="key">The tab's key.</param>
    /// <param name="failure">What the fill threw.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public DataTabFillFailedEventArgs(string key, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(failure);
        Key = key;
        Failure = failure;
    }

    /// <summary>The tab's key.</summary>
    public string Key { get; }

    /// <summary>What the fill threw, for the application's status line and log.</summary>
    public Exception Failure { get; }
}
