// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Provides an operation-local fault seam over the exact staged output and deletion path.</summary>
/// <remarks>
///     Production uses actual FileStream/File.Delete. Implementations return one newly created exclusive
///     writable stream for the requested path or fail before transferring ownership; deletion touches only that exact
///     path. This interface does not select destinations, alter publication or own source inputs.
/// </remarks>
internal interface IStagedExportOutputStorage
{
    /// <summary>Creates the exact new staging file and transfers its output cursor to the caller.</summary>
    /// <param name="temporary">The resolved unique sibling path selected by the exporter.</param>
    /// <returns>The exclusively owned writable output stream.</returns>
    Stream OpenNew(string temporary);

    /// <summary>Deletes only the exact owned temporary after its output cursor has closed.</summary>
    /// <param name="temporary">The unchanged path passed to OpenNew.</param>
    void Delete(string temporary);
}
