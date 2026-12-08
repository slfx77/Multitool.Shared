// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>A material's palette light program: how a classic software renderer lit and decoded each 8-bit texel.</summary>
/// <remarks>
///     <para>
///         Pipeline per pixel: t = the base texture's index texel (level 0, point, the material sampler's wrap); t equal
///         to <see cref="TransparentIndex" /> discards; s = the frame's state; the row's light value and row (see
///         <see cref="ScenePaletteLightRow" />); c = the row at or above RawFrom, or no row table, gives t, else
///         RowTable[row][t &gt;&gt; ColumnShift]; c = the optional post in the table's own domain; color = the output's
///         decode, palette entries taking state s's overrides.
///     </para>
///     <para>
///         The program never replaces the portable material: the base texture is an 8-bit palettized PNG whose palette is
///         the program's stated default state, so every writer and the stock path draw a sensible unlit fallback. The
///         program names environment entries by string id; no index or hash needs rebasing when documents compose. Its
///         identity is <see cref="Digest" />, a SHA-256 of a canonical serialization, never member references.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightProgram
{
    /// <summary>The serialization revision every program digest carries.</summary>
    public const string Revision = "shared.palette-light/1";

    /// <summary>Retains a program and computes its digest.</summary>
    /// <param name="rule">The provenance of the consumer's mapping of an engine rule onto this program.</param>
    /// <param name="environment">The nonblank environment id the route resolves.</param>
    /// <param name="baseImageDigest">The lowercase hexadecimal SHA-256 of the base PNG the native stack draws.</param>
    /// <param name="row">The light value and row declaration.</param>
    /// <param name="output">The final decode.</param>
    /// <param name="rowTable">The environment row table id, or null when every texel bypasses the row stage.</param>
    /// <param name="post">The optional post stage.</param>
    /// <param name="transparentIndex">The palette index that discards, or null.</param>
    /// <param name="lensDoor">Whether this surface opens with the scene lens fade.</param>
    /// <exception cref="ArgumentNullException">A required member is null.</exception>
    /// <exception cref="ArgumentException">An id or digest is malformed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The transparent index is outside 0 to 255.</exception>
    public ScenePaletteLightProgram(SceneMaterialRule rule, string environment, string baseImageDigest,
        ScenePaletteLightRow row, ScenePaletteLightOutput output, string? rowTable = null,
        ScenePaletteLightPost? post = null, int? transparentIndex = null, bool lensDoor = false)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);
        ArgumentNullException.ThrowIfNull(baseImageDigest);
        if (baseImageDigest.Length != 64 ||
            !baseImageDigest.All(static c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
        {
            throw new ArgumentException("The base image digest is a lowercase hexadecimal SHA-256.",
                nameof(baseImageDigest));
        }

        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(output);
        if (rowTable is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rowTable);
        }

        if (transparentIndex is < 0 or > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(transparentIndex));
        }

        Rule = rule;
        Environment = environment;
        BaseImageDigest = baseImageDigest;
        Row = row;
        Output = output;
        RowTable = rowTable;
        Post = post;
        TransparentIndex = transparentIndex;
        LensDoor = lensDoor;
        using var writer = new ScenePaletteLightCanonicalWriter();
        writer.Section(Revision);
        writer.WriteRule(Rule);
        writer.WriteString(Environment);
        writer.WriteString(BaseImageDigest);
        Row.Write(writer);
        Output.Write(writer);
        writer.WriteString(RowTable);
        if (Post is null)
        {
            writer.WriteString(null);
        }
        else
        {
            Post.Write(writer);
        }

        writer.WriteNullableInt32(TransparentIndex);
        if (LensDoor)
        {
            writer.Section(Revision + "/lens-door");
        }

        Digest = writer.Finish();
    }

    /// <summary>The provenance of the consumer's mapping.</summary>
    public SceneMaterialRule Rule { get; }

    /// <summary>The environment id.</summary>
    public string Environment { get; }

    /// <summary>The SHA-256 of the base PNG the native stack draws (after world lowering).</summary>
    public string BaseImageDigest { get; }

    /// <summary>The palette index that discards, or null.</summary>
    public int? TransparentIndex { get; }

    /// <summary>Whether to reveal the surface progressively with the lens fade.</summary>
    public bool LensDoor { get; }

    /// <summary>The light value and row declaration.</summary>
    public ScenePaletteLightRow Row { get; }

    /// <summary>The environment row table id, or null.</summary>
    public string? RowTable { get; }

    /// <summary>The optional post stage.</summary>
    public ScenePaletteLightPost? Post { get; }

    /// <summary>The final decode.</summary>
    public ScenePaletteLightOutput Output { get; }

    /// <summary>The lowercase hexadecimal SHA-256 of the canonical serialization.</summary>
    public string Digest { get; }

    /// <summary>Every input the program reads: the row's, in declaration order.</summary>
    /// <returns>The inputs.</returns>
    public IEnumerable<ScenePaletteLightInput> Inputs()
    {
        return Row.Inputs();
    }

    /// <summary>Every value the program reads: the row's, then the post level's.</summary>
    /// <returns>The values.</returns>
    public IEnumerable<ScenePaletteLightValue> Values()
    {
        foreach (var value in Row.Values())
        {
            yield return value;
        }

        if (Post is null)
        {
            yield break;
        }

        foreach (var value in Post.Level.Values())
        {
            yield return value;
        }
    }
}
