using System.Globalization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Provides one line-safe representation of untrusted source identities and model-operation diagnostics.</summary>
public static class ModelTextOutput
{
    /// <summary>Returns a complete escaped field, preserving printable text and using a question mark for an unknown value.</summary>
    /// <param name="value">The original field, or null when its value is unknown.</param>
    /// <returns>Text containing no literal controls, Unicode line separators or Unicode formatting characters.</returns>
    /// <remarks>
    ///     Backslashes are doubled so source text remains distinguishable from generated escapes.
    ///     This convenience form allocates the complete escaped field; long diagnostics should use the bounded writer
    ///     overload.
    /// </remarks>
    internal static string Escape(string? value)
    {
        if (value is null)
        {
            return "?";
        }

        using var destination = new StringWriter(CultureInfo.InvariantCulture);
        Write(destination, value, int.MaxValue);
        return destination.ToString();
    }

    /// <summary>Streams an escaped prefix with an explicit truncation marker and leaves the destination open.</summary>
    /// <param name="destination">The borrowed output writer, which is neither flushed nor disposed.</param>
    /// <param name="value">The original text; null writes a question mark.</param>
    /// <param name="maximumCharacters">The nonnegative source-character limit, independent of escape expansion.</param>
    /// <param name="cancellationToken">Cancels output before writing and at most 256 source characters apart.</param>
    /// <exception cref="ArgumentNullException">The destination is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source-character limit is negative.</exception>
    /// <exception cref="OperationCanceledException">Writing is canceled; an already written prefix remains available.</exception>
    /// <exception cref="IOException">The destination cannot accept further text.</exception>
    /// <exception cref="ObjectDisposedException">The destination has been closed by its owner.</exception>
    public static void Write(TextWriter destination, string? value, int maximumCharacters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumCharacters);
        cancellationToken.ThrowIfCancellationRequested();
        value ??= "?";
        var length = Math.Min(value.Length, maximumCharacters);
        for (var index = 0; index < length; index++)
        {
            if ((index & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var character = value[index];
            switch (character)
            {
                case '\\': destination.Write("\\\\"); break;
                case '\r': destination.Write("\\r"); break;
                case '\n': destination.Write("\\n"); break;
                case '\t': destination.Write("\\t"); break;
                default:
                    if (char.IsControl(character) || char.GetUnicodeCategory(character) is
                            UnicodeCategory.Format or UnicodeCategory.LineSeparator
                            or UnicodeCategory.ParagraphSeparator)
                    {
                        destination.Write("\\u");
                        destination.Write(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        destination.Write(character);
                    }

                    break;
            }
        }

        if (length != value.Length)
        {
            destination.Write(" [truncated]");
        }
    }
}
