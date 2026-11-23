namespace Slfx77.Multitool.Media.Video;

/// <summary>Identifies a format adapter's immutable pixel options and versioned poster behavior.</summary>
/// <remarks>
///     The adapter passes the same options to decoding. All fields are bounded machine identifiers;
///     display language, logging and source generations do not belong here.
/// </remarks>
public sealed class VideoPosterCachePolicy
{
    /// <summary>Retains the exact versioned policy fields without normalizing existing cache identities.</summary>
    /// <param name="keySchema">The adapter's versioned identity serialization domain, at most 256 ASCII characters.</param>
    /// <param name="decoderRecipe">The versioned decoder and admission policy, at most 256 ASCII characters.</param>
    /// <param name="pixelOptions">Exact immutable effective pixel options, at most 4096 ASCII characters.</param>
    /// <param name="posterRecipe">The timed selection and fitting recipe, at most 256 ASCII characters.</param>
    /// <exception cref="ArgumentException">A field is empty, too long, or contains non-printable/non-ASCII characters.</exception>
    public VideoPosterCachePolicy(string keySchema, string decoderRecipe, string pixelOptions,
        string posterRecipe = VideoPoster.DefaultRecipeId)
    {
        Validate(keySchema, 256, nameof(keySchema));
        Validate(decoderRecipe, 256, nameof(decoderRecipe));
        Validate(pixelOptions, 4096, nameof(pixelOptions));
        Validate(posterRecipe, 256, nameof(posterRecipe));
        KeySchema = keySchema;
        DecoderRecipe = decoderRecipe;
        PixelOptions = pixelOptions;
        PosterRecipe = posterRecipe;
    }

    /// <summary>Gets the serialization domain used by the adapter's prior or current cache entries.</summary>
    public string KeySchema { get; }

    /// <summary>Gets the decoder, variant and admission revision.</summary>
    public string DecoderRecipe { get; }

    /// <summary>Gets the bounded effective pixel-option identity captured by the decoder callback.</summary>
    public string PixelOptions { get; }

    /// <summary>Gets the selection and fitting recipe.</summary>
    public string PosterRecipe { get; }

    /// <summary>Validates a bounded machine field without allowing lossy encoding or changing its exact bytes.</summary>
    /// <param name="value">The retained policy field.</param>
    /// <param name="maximum">Its maximum character count.</param>
    /// <param name="parameterName">The public argument name used for failures.</param>
    /// <exception cref="ArgumentException">The field violates its machine-identity bounds.</exception>
    private static void Validate(string value, int maximum, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Length > maximum || value.Any(character => character < 0x20 || character > 0x7e))
        {
            throw new ArgumentException("Poster policy fields require bounded printable ASCII machine values.",
                parameterName);
        }
    }
}
