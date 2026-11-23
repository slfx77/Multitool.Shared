namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Immutable common conversion options; decoder and writer-specific semantics stay in their adapters.</summary>
public sealed class ModelConvertOptions
{
    /// <summary>Snapshots one conversion's common policy without reading files or probing tools.</summary>
    /// <param name="format">The exact registered writer format, glb by default.</param>
    /// <param name="scale">A finite positive multiplier applied after conversion to meters.</param>
    /// <param name="overwrite">Whether complete model outputs may replace existing files; never applies to reports.</param>
    /// <param name="layers">Optional layer policy; null selects source defaults.</param>
    /// <param name="writerOptions">Opaque exact options validated by the selected writer during preflight.</param>
    /// <exception cref="ArgumentException">The format, scale or bounded option bag is invalid.</exception>
    public ModelConvertOptions(string format = "glb", double scale = 1, bool overwrite = false,
        ModelLayerSelection? layers = null, IReadOnlyDictionary<string, string>? writerOptions = null)
    {
        ModelWriterRegistry.ValidateFormat(format);
        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        Format = format;
        Scale = scale;
        Overwrite = overwrite;
        Layers = layers ?? new ModelLayerSelection();
        WriterOptions = ModelOptionBag.Copy(writerOptions);
    }

    /// <summary>The exact writer ID, also used as its lowercase filename extension.</summary>
    public string Format { get; }

    /// <summary>The finite positive multiplier of output meters, not a replacement source unit declaration.</summary>
    public double Scale { get; }

    /// <summary>Whether complete model outputs may replace existing destination files.</summary>
    public bool Overwrite { get; }

    /// <summary>The owned session-independent layer policy.</summary>
    public ModelLayerSelection Layers { get; }

    /// <summary>The bounded immutable option bag that only the selected writer interprets.</summary>
    public IReadOnlyDictionary<string, string> WriterOptions { get; }
}
