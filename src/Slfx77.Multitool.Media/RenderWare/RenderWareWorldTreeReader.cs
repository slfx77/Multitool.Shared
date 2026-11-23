// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Visits bounded legacy WORLD plane trees without recursive calls or copying geometry.</summary>
public static class RenderWareWorldTreeReader
{
    private const uint StructType = 1;
    private const uint AtomicSectionType = 9;
    private const uint PlaneSectionType = 10;

    /// <summary>Visits the first two physical children of each plane, depth-first, preserving completed sibling prefixes.</summary>
    /// <param name="data">Borrowed bytes that must remain unchanged until this method returns.</param>
    /// <param name="offset">The root plane payload's absolute start, after its chunk header.</param>
    /// <param name="endOffset">The exclusive root plane boundary within the source.</param>
    /// <param name="visitSection">Receives each complete atomic payload's absolute start and exclusive end synchronously.</param>
    /// <param name="cancellationToken">Cancels between visited chunks; callback work must arrange its own cancellation.</param>
    /// <returns>Counts of delivered atomic payloads, unknown children and incomplete branches.</returns>
    /// <exception cref="ArgumentNullException">The visitor is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <remarks>
    ///     Plane STRUCT bytes are opaque and may be empty. Unknown child IDs consume a slot; later siblings
    ///     are ignored. A malformed subtree ends only that branch. Visitor exceptions propagate. Time is linear in
    ///     visited chunks plus callback costs; auxiliary storage is proportional to nesting depth.
    /// </remarks>
    public static RenderWareWorldTreeReadResult VisitAtomicSections(ReadOnlySpan<byte> data, int offset,
        int endOffset, Action<int, int> visitSection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(visitSection);
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryStartPlane(data, offset, endOffset, out var branch))
        {
            return new RenderWareWorldTreeReadResult(0, 0, 1);
        }

        var pending = new Stack<RenderWareWorldTreeBranch>();
        pending.Push(branch);
        var atomicCount = 0;
        var ignoredCount = 0;
        var incompleteCount = 0;
        while (pending.TryPop(out branch))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cursor = branch.Offset;
            if (!RenderWareChunkReader.TryReadChunk(data, ref cursor, branch.EndOffset, out var header,
                    out var payload))
            {
                incompleteCount++;
                continue;
            }

            var payloadStart = cursor - payload.Length;
            if (branch.RemainingChildren > 1)
            {
                pending.Push(new RenderWareWorldTreeBranch(cursor, branch.EndOffset, branch.RemainingChildren - 1));
            }

            switch (header.Type)
            {
                case AtomicSectionType:
                    visitSection(payloadStart, cursor);
                    atomicCount++;
                    break;
                case PlaneSectionType:
                    if (TryStartPlane(data, payloadStart, cursor, out var child))
                    {
                        pending.Push(child);
                    }
                    else
                    {
                        incompleteCount++;
                    }

                    break;
                default:
                    ignoredCount++;
                    break;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new RenderWareWorldTreeReadResult(atomicCount, ignoredCount, incompleteCount);
    }

    /// <summary>Skips one bounded opaque STRUCT and prepares the two physical child slots of its plane.</summary>
    /// <param name="data">The unchanged source bytes.</param>
    /// <param name="offset">The plane payload start.</param>
    /// <param name="endOffset">The plane's exclusive boundary.</param>
    /// <param name="branch">The child continuation, or default when the STRUCT is missing or incomplete.</param>
    /// <returns>Whether a complete leading STRUCT fits the selected range.</returns>
    private static bool TryStartPlane(ReadOnlySpan<byte> data, int offset, int endOffset,
        out RenderWareWorldTreeBranch branch)
    {
        branch = default;
        if (!RenderWareChunkReader.TryReadChunk(data, ref offset, endOffset, out var header, out _) ||
            header.Type != StructType)
        {
            return false;
        }

        branch = new RenderWareWorldTreeBranch(offset, endOffset, 2);
        return true;
    }
}
