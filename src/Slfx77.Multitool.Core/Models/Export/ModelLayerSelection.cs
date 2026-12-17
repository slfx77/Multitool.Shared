namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns the export's layer policy independently of mutable GUI visibility controls.</summary>
public sealed class ModelLayerSelection
{
    /// <summary>Copies explicit IDs and validates the mode without resolving against a document.</summary>
    /// <param name="mode">Default-on, every alternative, or explicit IDs.</param>
    /// <param name="ids">The exact IDs for Explicit; otherwise null or empty.</param>
    /// <exception cref="ArgumentException">The mode is undefined, IDs are blank or repeated, or mode and IDs disagree.</exception>
    public ModelLayerSelection(ModelLayerSelectionMode mode = ModelLayerSelectionMode.Default,
        IEnumerable<string>? ids = null)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        var copy = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (ids is not null)
        {
            foreach (var id in ids)
            {
                if (copy.Count == ModelDocument.MaximumLayerSets || string.IsNullOrWhiteSpace(id) ||
                    id.Length > 1024 || !seen.Add(id))
                {
                    throw new ArgumentException("Layer IDs must be bounded, nonblank and unique.", nameof(ids));
                }

                copy.Add(id);
            }
        }

        if (mode == ModelLayerSelectionMode.Explicit != copy.Count > 0)
        {
            throw new ArgumentException(
                "Only an explicit layer selection may contain IDs, and it requires at least one.", nameof(ids));
        }

        Mode = mode;
        Ids = copy.AsReadOnly();
    }

    /// <summary>The chosen layer-selection behavior.</summary>
    public ModelLayerSelectionMode Mode { get; }

    /// <summary>The owned ordinal IDs, empty unless the mode is Explicit.</summary>
    public IReadOnlyList<string> Ids { get; }
}
