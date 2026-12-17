// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender writer's validated option bag: an explicit executable path, a job memory ceiling and a deadline.</summary>
/// <param name="ExplicitBlenderPath">
///     The normalized fully qualified <c>blender</c> selection, or null to use the shared
///     settings and discovery.
/// </param>
/// <param name="JobMemoryLimitBytes">The positive Blender job memory ceiling in bytes.</param>
/// <param name="JobTimeout">The positive whole-run deadline.</param>
/// <remarks>
///     Keys are the CLI names without dashes: <c>blender</c>, <c>blender-memory</c> (GiB, decimal, at most 1024)
///     and <c>blender-timeout</c> (minutes, decimal, at most 1440). Numbers are parsed with the invariant culture.
/// </remarks>
internal sealed record BlendWriterOptions(string? ExplicitBlenderPath, long JobMemoryLimitBytes, TimeSpan JobTimeout)
{
    /// <summary>The option key naming the Blender executable or its installation directory.</summary>
    public const string BlenderKey = "blender";

    /// <summary>The option key for the job memory ceiling in GiB.</summary>
    public const string MemoryKey = "blender-memory";

    /// <summary>The option key for the whole-run deadline in minutes.</summary>
    public const string TimeoutKey = "blender-timeout";

    /// <summary>The default job memory ceiling in GiB.</summary>
    public const double DefaultMemoryGibibytes = 4;

    /// <summary>The largest accepted job memory ceiling in GiB.</summary>
    public const double MaximumMemoryGibibytes = 1024;

    /// <summary>The default whole-run deadline in minutes.</summary>
    public const double DefaultTimeoutMinutes = 10;

    /// <summary>The largest accepted whole-run deadline in minutes.</summary>
    public const double MaximumTimeoutMinutes = 1440;

    private const long BytesPerGibibyte = 1L << 30;

    private const NumberStyles NumberStyle = NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite |
                                             NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>The caller's exact <c>blender-memory</c> text, or null when the default applies.</summary>
    public string? DeclaredMemory { get; init; }

    /// <summary>The caller's exact <c>blender-timeout</c> text, or null when the default applies.</summary>
    public string? DeclaredTimeout { get; init; }

    /// <summary>Validates every key and value of the opaque writer bag without reading files or locating Blender.</summary>
    /// <param name="bag">The borrowed immutable option bag.</param>
    /// <returns>The validated options with defaults applied for absent keys.</returns>
    /// <exception cref="ArgumentNullException">The bag is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A key is unknown, a path is not fully qualified, or a number is malformed or out of
    ///     range.
    /// </exception>
    public static BlendWriterOptions Parse(IReadOnlyDictionary<string, string> bag)
    {
        ArgumentNullException.ThrowIfNull(bag);
        string? explicitPath = null;
        string? memoryText = null;
        string? timeoutText = null;
        var memory = DefaultMemoryGibibytes;
        var timeout = DefaultTimeoutMinutes;
        foreach (var (key, value) in bag)
        {
            switch (key)
            {
                case BlenderKey:
                    explicitPath = NormalizePath(value);
                    break;
                case MemoryKey:
                    memoryText = value;
                    memory = ParseNumber(value, MemoryKey, MaximumMemoryGibibytes);
                    break;
                case TimeoutKey:
                    timeoutText = value;
                    timeout = ParseNumber(value, TimeoutKey, MaximumTimeoutMinutes);
                    break;
                default:
                    throw new ArgumentException($"The Blender writer does not accept the option '{key}'.", nameof(bag));
            }
        }

        var bytes = (long)Math.Round(memory * BytesPerGibibyte);
        if (bytes <= 0)
        {
            throw new ArgumentException($"The option '{MemoryKey}' must select at least one byte.", nameof(bag));
        }

        var deadline = TimeSpan.FromMinutes(timeout);
        if (deadline <= TimeSpan.Zero)
        {
            throw new ArgumentException($"The option '{TimeoutKey}' must select a positive deadline.", nameof(bag));
        }

        return new BlendWriterOptions(explicitPath, bytes, deadline)
        {
            DeclaredMemory = memoryText,
            DeclaredTimeout = timeoutText
        };
    }

    /// <summary>Materializes the exact validated settings, including defaults and the located executable, for the environment.</summary>
    /// <param name="executablePath">The located executable, or null when Blender was not located.</param>
    /// <returns>A read-only bag with <c>blender-memory</c>, <c>blender-timeout</c> and, when known, <c>blender</c>.</returns>
    public IReadOnlyDictionary<string, string> ToValidatedBag(string? executablePath)
    {
        var bag = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [MemoryKey] = DeclaredMemory ?? DefaultMemoryGibibytes.ToString(CultureInfo.InvariantCulture),
            [TimeoutKey] = DeclaredTimeout ?? DefaultTimeoutMinutes.ToString(CultureInfo.InvariantCulture)
        };
        var blender = ExplicitBlenderPath ?? executablePath;
        if (blender is not null)
        {
            bag[BlenderKey] = blender;
        }

        return new ReadOnlyDictionary<string, string>(bag);
    }

    /// <summary>Accepts only a fully qualified selection, so the working directory can never supply the executable.</summary>
    /// <param name="value">The caller's path text.</param>
    /// <returns>The normalized fully qualified path, without checking the filesystem.</returns>
    /// <exception cref="ArgumentException">The path is blank, relative or malformed.</exception>
    private static string NormalizePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
        {
            throw new ArgumentException($"The option '{BlenderKey}' must be a fully qualified path.", nameof(value));
        }

        try
        {
            return Path.GetFullPath(value);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ArgumentException($"The option '{BlenderKey}' is not a valid path: {error.Message}",
                nameof(value), error);
        }
    }

    /// <summary>Parses a positive finite decimal within an inclusive maximum using the invariant culture.</summary>
    /// <param name="value">The caller's number text.</param>
    /// <param name="key">The option key named by a failure.</param>
    /// <param name="maximum">The inclusive upper bound.</param>
    /// <returns>The parsed value.</returns>
    /// <exception cref="ArgumentException">The text is not a finite positive number within the bound.</exception>
    private static double ParseNumber(string value, string key, double maximum)
    {
        if (!double.TryParse(value, NumberStyle, CultureInfo.InvariantCulture, out var parsed) ||
            !double.IsFinite(parsed) || parsed <= 0 || parsed > maximum)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"The option '{key}' must be a decimal number greater than zero and at most {maximum}."),
                nameof(value));
        }

        return parsed;
    }
}
