namespace Slfx77.Multitool.Media.Models;

/// <summary>Identifies the rendering policy already applied by an application's glTF adapter.</summary>
public enum GltfExportIntent
{
    /// <summary>The document retains application-specific live-rendering metadata.</summary>
    Viewer = 0,

    /// <summary>The application prepared its portable interchange fallback; full matrix animation is rejected.</summary>
    Interchange = 1,

    /// <summary>Preserves a standard bind pose and ordinary channels alongside complete versioned matrix animation metadata.</summary>
    /// <remarks>The matrix sidecar and its binary accessors are embedded in the same GLB. Consumers must
    /// implement the matrix protocol to animate those channels; ordinary glTF consumers retain the standard
    /// bind pose and supported channels. Rest transforms that cannot be stored as standard glTF are rejected.</remarks>
    InterchangeWithMatrixSidecar = 2
}
