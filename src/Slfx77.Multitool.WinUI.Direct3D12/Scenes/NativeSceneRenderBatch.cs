// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Runs ordered PNG and GIF exports on one reusable windowless capture device.</summary>
/// <remarks>
///     Finish each run before starting another. Source ownership follows the per-frame input factory and native
///     capture contract. Cancellation or a failed job stops the sequence; completed destinations stay published.
/// </remarks>
public sealed class NativeSceneRenderBatch : IExecutableOperation<NativeSceneRenderJob, StagedStreamExportResult>,
    IAsyncDisposable
{
    private readonly NativeSceneCapture _capture = new();
    private readonly SequentialOperation<NativeSceneRenderJob, StagedStreamExportResult> _sequence;

    /// <summary>Creates the capture owner and sequence handler. The hardware device is acquired on the first capture.</summary>
    public NativeSceneRenderBatch()
    {
        _sequence = new SequentialOperation<NativeSceneRenderJob, StagedStreamExportResult>(this);
    }

    /// <summary>Exports a fixed snapshot of the app's selected sources in the specified order.</summary>
    /// <param name="request">The jobs and optional progress observers.</param>
    /// <param name="cancellationToken">The caller's job cancellation token.</param>
    public Task<IReadOnlyList<SequentialOperationItemResult<NativeSceneRenderJob, StagedStreamExportResult>>> RunAsync(
        SequentialOperationRequest<NativeSceneRenderJob, StagedStreamExportResult> request,
        CancellationToken cancellationToken = default) =>
        _sequence.ExecuteAsync(request, cancellationToken);

    /// <summary>Renders and atomically publishes one export.</summary>
    /// <param name="job">The planned source, destination and output format.</param>
    /// <param name="cancellationToken">Cancels capture, frame encoding and publication.</param>
    public Task<StagedStreamExportResult> ExecuteAsync(NativeSceneRenderJob job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentException.ThrowIfNullOrWhiteSpace(job.OutputPath);
        ArgumentNullException.ThrowIfNull(job.Acquire);
        ArgumentNullException.ThrowIfNull(job.RequestAt);
        cancellationToken.ThrowIfCancellationRequested();
        if (job.Animation is { } timing)
        {
            return StreamingGifWriter.WriteAsync(job.OutputPath, timing,
                (seconds, token) => _capture.CaptureAsync(job.Acquire, job.RequestAt(seconds), token),
                job.Overwrite, cancellationToken);
        }

        return StagedStreamExport.WriteGeneratedAsync(job.OutputPath, async (output, token) =>
        {
            var image = await _capture.CaptureAsync(job.Acquire, job.RequestAt(0), token).ConfigureAwait(false);
            await PngExporter.WriteAsync(image, output, cancellationToken: token).ConfigureAwait(false);
        }, job.Overwrite, cancellationToken: cancellationToken);
    }

    /// <summary>Drains the capture owner and retries pending native retirement according to its normal contract.</summary>
    public ValueTask DisposeAsync() => _capture.DisposeAsync();
}
