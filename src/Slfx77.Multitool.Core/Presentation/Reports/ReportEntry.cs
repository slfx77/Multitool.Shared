// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Presentation.Reports;

/// <summary>An application-generated UTF-8 report with a stable key and suggested export name.</summary>
/// <param name="Key">The report's identity within the current application source.</param>
/// <param name="FileName">A simple file name, including the report's extension.</param>
/// <param name="Type">The report type shown in the list.</param>
/// <param name="Write">
///     Writes the report to a borrowed text writer. It may be called more than once and must be deterministic for
///     the admitted application source. It must finish writing before returning.
/// </param>
public sealed record ReportEntry(string Key, string FileName, string Type, Action<TextWriter, CancellationToken> Write)
{
    /// <summary>The exact UTF-8 size if the application already knows it.</summary>
    public long? SizeBytes { get; init; }

    /// <summary>
    ///     Opens a fresh, independently disposable reader for an existing immutable UTF-8 report on a worker thread.
    ///     The preview owns the reader. It must remain readable until disposal or cancellation of the supplied
    ///     source lifetime, even after opening completes. The application retains its cache and controls exports.
    ///     Leave unset to prepare a preview from <see cref="Write"/>.
    /// </summary>
    public Func<CancellationToken, IByteSource>? OpenPreview { get; init; }
}
