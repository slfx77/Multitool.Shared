// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Validates the storage of a frame-list STRUCT without copying its frame records.</summary>
public static class RenderWareFrameListReader
{
    /// <summary>Checks the unsigned count against complete available records before publishing a borrowed view.</summary>
    /// <param name="exactStruct">The complete bounded STRUCT body: a four-byte count, frame records and any opaque suffix.</param>
    /// <param name="view">The validated borrowed view, or default on refusal or cancellation.</param>
    /// <param name="cancellationToken">Cancels before validation or publication; the view does not retain it.</param>
    /// <returns>Whether every declared frame record fits the body.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before publication.</exception>
    /// <remarks>
    ///     Validation takes constant time and auxiliary space and allocates nothing. Zero frames and an
    ///     opaque suffix are allowed. The caller must keep the bytes unchanged during validation and
    ///     every use of the view. Extension chunks, finite values, parent ranges and cycles remain
    ///     application concerns; this method only admits storage inside the supplied STRUCT body.
    /// </remarks>
    public static bool TryRead(ReadOnlySpan<byte> exactStruct, out RenderWareFrameListView view,
        CancellationToken cancellationToken = default)
    {
        view = default;
        cancellationToken.ThrowIfCancellationRequested();
        if (exactStruct.Length < sizeof(uint))
        {
            return false;
        }

        var count = BinaryPrimitives.ReadUInt32LittleEndian(exactStruct);
        if (count > (exactStruct.Length - sizeof(uint)) / RenderWareFrameReader.RecordSize)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        view = new RenderWareFrameListView(exactStruct[sizeof(uint)..], (int)count);
        return true;
    }
}
