using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Counts ownership transfers through the actual mounted native scene acquisition and retirement callbacks.</summary>
internal sealed class SceneRasterInspectionSource
{
    private readonly ModelDocument _document;
    private bool _released;

    /// <summary>Retains immutable source content without acquiring its source lease.</summary>
    /// <param name="document">The exact scene transferred by the later factory call.</param>
    internal SceneRasterInspectionSource(ModelDocument document) => _document = document;

    /// <summary>Gets successful actual factory invocation count.</summary>
    internal int Acquisitions { get; private set; }
    /// <summary>Gets successful actual source retirement count.</summary>
    internal int Releases { get; private set; }

    /// <summary>Transfers a once-owned source lease only inside the real native input factory.</summary>
    /// <param name="token">Actual request cancellation supplied by the owning control.</param>
    /// <returns>The exact source document and its tracked retirement callback.</returns>
    internal Task<NativeSceneInput> AcquireAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Acquisitions != 0) throw new InvalidOperationException("A probe source cannot be acquired twice.");
        Acquisitions++;
        return Task.FromResult(new NativeSceneInput(_document, 0, new SceneRasterInspectionLease(Release)));
    }

    /// <summary>Records one successful retirement without treating repeated disposal as another lease release.</summary>
    private void Release()
    {
        if (_released) return;
        _released = true;
        Releases++;
    }
}
