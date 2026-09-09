namespace Slfx77.Multitool.Media.Models;

/// <summary>Identifies the rendering policy already applied by an application's glTF adapter.</summary>
public enum GltfExportIntent
{
    /// <summary>The document retains application-specific live-rendering metadata.</summary>
    Viewer,

    /// <summary>The application prepared its portable interchange fallback.</summary>
    Interchange
}
