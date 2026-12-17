// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>An integer a palette light program reads: a literal, an environment scalar in the frame's state, or an input.</summary>
/// <remarks>
///     Exactly one member is set. Scalars are resolved in the state the frame selects, so a value can follow a state
///     switch without new geometry. An input value reads exactly one component; a Float32 component is floored. The
///     renderer evaluates in 32-bit two's-complement integers, so validation bounds every literal and scalar.
/// </remarks>
public sealed class ScenePaletteLightValue
{
    /// <summary>Retains exactly one value source.</summary>
    /// <param name="literal">The literal, or null.</param>
    /// <param name="scalar">The scalar id, or null.</param>
    /// <param name="input">The input, or null.</param>
    private ScenePaletteLightValue(long? literal, string? scalar, ScenePaletteLightInput? input)
    {
        Literal = literal;
        Scalar = scalar;
        Input = input;
    }

    /// <summary>The literal zero.</summary>
    public static ScenePaletteLightValue Zero { get; } = new(0, null, null);

    /// <summary>The literal, or null.</summary>
    public long? Literal { get; }

    /// <summary>The environment scalar id, or null.</summary>
    public string? Scalar { get; }

    /// <summary>The one-component input, or null.</summary>
    public ScenePaletteLightInput? Input { get; }

    /// <summary>Creates a literal value.</summary>
    /// <param name="value">The integer.</param>
    /// <returns>The value.</returns>
    public static ScenePaletteLightValue FromLiteral(long value)
    {
        return new ScenePaletteLightValue(value, null, null);
    }

    /// <summary>Creates a value read from an environment scalar in the frame's state.</summary>
    /// <param name="id">The nonblank scalar id.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">The id is blank.</exception>
    public static ScenePaletteLightValue FromScalar(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return new ScenePaletteLightValue(null, id, null);
    }

    /// <summary>Creates a value read from one input component.</summary>
    /// <param name="input">A one-component input.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentException">The input selects more than one component.</exception>
    public static ScenePaletteLightValue FromInput(ScenePaletteLightInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ComponentCount != 1)
        {
            throw new ArgumentException("A value reads exactly one input component.", nameof(input));
        }

        return new ScenePaletteLightValue(null, null, input);
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("value");
        writer.WriteNullableInt64(Literal);
        writer.WriteString(Scalar);
        if (Input is null)
        {
            writer.WriteString(null);
        }
        else
        {
            Input.Write(writer);
        }
    }
}
