// SPDX-License-Identifier: 0BSD

using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Identifies one compile request apart from its includes: root text and name, entry point, profile, macros and flags.</summary>
/// <remarks>
///     Strings compare ordinally. Macros compare as an ordered list of name and definition pairs, so a reordered or
///     changed definition is a different request. The root text is represented by <see cref="ShaderTextDigest" />.
/// </remarks>
internal sealed class ShaderBytecodeKey : IEquatable<ShaderBytecodeKey>
{
    private readonly int _hash;
    private readonly string?[] _macros;

    /// <summary>Retains the request's identity and computes its hash once.</summary>
    /// <param name="sourceName">The root's canonical name, which the compiler reports and embeds in debug information.</param>
    /// <param name="text">The digest of the root text.</param>
    /// <param name="entryPoint">The exact entry point.</param>
    /// <param name="profile">The exact compiler profile.</param>
    /// <param name="macros">Name and definition pairs, flattened in caller order.</param>
    /// <param name="flags">The exact compile flags.</param>
    private ShaderBytecodeKey(string sourceName, ShaderTextDigest text, string entryPoint, string profile,
        string?[] macros, ShaderFlags flags)
    {
        SourceName = sourceName;
        Text = text;
        EntryPoint = entryPoint;
        Profile = profile;
        _macros = macros;
        Flags = flags;
        var hash = new HashCode();
        hash.Add(sourceName, StringComparer.Ordinal);
        hash.Add(text);
        hash.Add(entryPoint, StringComparer.Ordinal);
        hash.Add(profile, StringComparer.Ordinal);
        hash.Add(flags);
        foreach (var part in macros)
        {
            hash.Add(part, StringComparer.Ordinal);
        }

        _hash = hash.ToHashCode();
    }

    /// <summary>Gets the root's canonical name.</summary>
    internal string SourceName { get; }

    /// <summary>Gets the digest of the root text.</summary>
    internal ShaderTextDigest Text { get; }

    /// <summary>Gets the exact entry point.</summary>
    internal string EntryPoint { get; }

    /// <summary>Gets the exact compiler profile.</summary>
    internal string Profile { get; }

    /// <summary>Gets the exact compile flags.</summary>
    internal ShaderFlags Flags { get; }

    /// <summary>Builds the identity of one validated compile request.</summary>
    /// <param name="source">The root text and its canonical name.</param>
    /// <param name="entryPoint">The exact entry point.</param>
    /// <param name="profile">The exact compiler profile.</param>
    /// <param name="macros">The definitions passed to the compiler, in order.</param>
    /// <param name="flags">The exact compile flags.</param>
    /// <returns>A key that equals another only when every listed input is equal.</returns>
    internal static ShaderBytecodeKey Create(ShaderSource source, string entryPoint, string profile,
        ShaderMacro[] macros, ShaderFlags flags)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(macros);
        var flattened = new string?[macros.Length * 2];
        for (var index = 0; index < macros.Length; index++)
        {
            flattened[2 * index] = macros[index].Name;
            flattened[2 * index + 1] = macros[index].Definition;
        }

        return new ShaderBytecodeKey(source.Name, ShaderTextDigest.Compute(source.Text), entryPoint, profile,
            flattened, flags);
    }

    /// <summary>Compares every input of two requests.</summary>
    /// <param name="other">Another request identity.</param>
    /// <returns>True when names, text, entry point, profile, flags and macros are all equal.</returns>
    public bool Equals(ShaderBytecodeKey? other)
    {
        return other is not null && _hash == other._hash && Text == other.Text && Flags == other.Flags &&
               string.Equals(SourceName, other.SourceName, StringComparison.Ordinal) &&
               string.Equals(EntryPoint, other.EntryPoint, StringComparison.Ordinal) &&
               string.Equals(Profile, other.Profile, StringComparison.Ordinal) &&
               _macros.AsSpan().SequenceEqual(other._macros, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return Equals(obj as ShaderBytecodeKey);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return _hash;
    }
}
