using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises the retained bool export facade with the same ordinary operation contract.</summary>
internal sealed class TypedExportProbeBoolOperation : IExecutableOperation<int, bool>
{
    /// <summary>Returns two written outputs around one known skipped input.</summary>
    /// <param name="request">The synthetic input occurrence.</param>
    /// <param name="cancellationToken">The actual shared job token.</param>
    /// <returns>False only for occurrence one.</returns>
    public async Task<bool> ExecuteAsync(int request, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        return request != 1;
    }
}
