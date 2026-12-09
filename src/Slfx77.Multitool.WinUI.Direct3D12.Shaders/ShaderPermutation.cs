// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>One compiled form of a shader: a root source, an entry point, a stage, a shader model, definitions and options.</summary>
/// <remarks>
///     <para>
///         The shader model decides the compiler (<see cref="Compiler" />): 5.1 is compiled by FXC, 6.0 and later by DXC.
///         A port changes that one field. There is no switch and no second form of the same entry.
///     </para>
///     <para>
///         <see cref="Definitions" /> reach the compiler as macros, in the order given.
///         <see cref="PrependedDefinitions" /> are written as <c>#define NAME VALUE</c> lines, each ending in a line feed,
///         in front of the root text, exactly as a call site that prepends them builds its text; they exist so that such a
///         call site's bytes cannot move when its bytecode starts coming from a pack. They become ordinary definitions
///         when the entry is ported, in the commit that changes its bytes anyway.
///     </para>
///     <para>
///         <see cref="Key" /> keeps the key format of BMT's packs: source, entry point, profile, then the definitions as
///         <c>NAME=VALUE</c> pairs sorted ordinally, so a BMT permutation keeps its key. Prepended definitions follow in
///         their own order after <c>|prepended </c>. Instances are immutable and safe from any thread.
///     </para>
/// </remarks>
public sealed class ShaderPermutation
{
    private readonly ShaderMacro[] _definitions;
    private readonly ShaderMacro[] _prependedDefinitions;

    /// <summary>Checks and keeps one permutation.</summary>
    /// <param name="sourceName">The root source name, as the inventory's provider resolves it.</param>
    /// <param name="entryPoint">The exact entry point.</param>
    /// <param name="stage">The pipeline stage.</param>
    /// <param name="shaderModel">Shader model 5.1, or 6.0 to 6.9.</param>
    /// <param name="options">The compile options.</param>
    /// <param name="purpose">Why the permutation exists; shown in test failures and diagnostics.</param>
    /// <param name="definitions">Macros passed to the compiler in this order, or null for none.</param>
    /// <param name="prependedDefinitions">Definitions written in front of the root text in this order, or null for none.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">A name is blank, or a definition is malformed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The stage or shader model is not supported.</exception>
    public ShaderPermutation(string sourceName, string entryPoint, ShaderStage stage, ShaderModel shaderModel,
        ShaderCompileOptions options, string purpose, IEnumerable<ShaderMacro>? definitions = null,
        IEnumerable<ShaderMacro>? prependedDefinitions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryPoint);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "The stage is not a supported shader stage.");
        }

        if (shaderModel != ShaderModel.Model5_1 &&
            (shaderModel < ShaderModel.Model6_0 || shaderModel > ShaderModel.Model6_9))
        {
            throw new ArgumentOutOfRangeException(nameof(shaderModel), shaderModel,
                "A permutation targets shader model 5.1 (FXC) or 6.0 to 6.9 (DXC).");
        }

        SourceName = sourceName;
        EntryPoint = entryPoint;
        Stage = stage;
        ShaderModel = shaderModel;
        Options = options;
        Purpose = purpose;
        _definitions = CheckDefinitions(definitions, nameof(definitions), false);
        _prependedDefinitions = CheckDefinitions(prependedDefinitions, nameof(prependedDefinitions), true);
        var model = (int)shaderModel;
        Profile = string.Create(CultureInfo.InvariantCulture,
            $"{StagePrefix(stage)}_{model >> 4}_{model & 0xF}");
        Key = BuildKey();
    }

    /// <summary>Gets the root source name, as the inventory's provider resolves it.</summary>
    public string SourceName { get; }

    /// <summary>Gets the exact entry point.</summary>
    public string EntryPoint { get; }

    /// <summary>Gets the pipeline stage.</summary>
    public ShaderStage Stage { get; }

    /// <summary>Gets the shader model, which decides the compiler.</summary>
    public ShaderModel ShaderModel { get; }

    /// <summary>Gets the compile options.</summary>
    public ShaderCompileOptions Options { get; }

    /// <summary>Gets why the permutation exists.</summary>
    public string Purpose { get; }

    /// <summary>Gets the macros passed to the compiler, in order.</summary>
    public IReadOnlyList<ShaderMacro> Definitions => _definitions;

    /// <summary>Gets the definitions written in front of the root text, in order.</summary>
    public IReadOnlyList<ShaderMacro> PrependedDefinitions => _prependedDefinitions;

    /// <summary>Gets the compiler profile, such as <c>ps_5_1</c> or <c>vs_6_0</c>.</summary>
    public string Profile { get; }

    /// <summary>Gets the compiler the shader model decides: FXC for 5.1, DXC for 6.0 and later.</summary>
    public ShaderCompilerFamily Compiler =>
        ShaderModel == ShaderModel.Model5_1 ? ShaderCompilerFamily.Fxc : ShaderCompilerFamily.Dxc;

    /// <summary>Gets the permutation's key in its inventory and pack.</summary>
    public string Key { get; }

    /// <summary>Builds the exact root text the compiler receives: the prepended definitions, then the source.</summary>
    /// <param name="rootText">The root source text as the provider returned it.</param>
    /// <returns>The text to compile; the same string when nothing is prepended.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public string ComposeRootText(string rootText)
    {
        ArgumentNullException.ThrowIfNull(rootText);
        if (_prependedDefinitions.Length == 0)
        {
            return rootText;
        }

        var text = new StringBuilder();
        foreach (var definition in _prependedDefinitions)
        {
            text.Append("#define ").Append(definition.Name).Append(' ').Append(definition.Definition).Append('\n');
        }

        return text.Append(rootText).ToString();
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Key} ({Purpose})";
    }

    /// <summary>Copies and checks a list of definitions.</summary>
    /// <param name="definitions">The caller's definitions, or null.</param>
    /// <param name="parameterName">The parameter named by a failure.</param>
    /// <param name="prepended">Whether the definitions become source lines, which need a value and no line break.</param>
    /// <returns>A private copy.</returns>
    /// <exception cref="ArgumentException">A name is blank or holds whitespace, or a prepended value is missing or multi-line.</exception>
    private static ShaderMacro[] CheckDefinitions(IEnumerable<ShaderMacro>? definitions, string parameterName,
        bool prepended)
    {
        if (definitions is null)
        {
            return [];
        }

        var copy = definitions.ToArray();
        foreach (var definition in copy)
        {
            if (string.IsNullOrWhiteSpace(definition.Name) || definition.Name.Any(char.IsWhiteSpace))
            {
                throw new ArgumentException("A definition needs a name without whitespace.", parameterName);
            }

            if (prepended && (string.IsNullOrEmpty(definition.Definition) ||
                              definition.Definition.Contains('\n', StringComparison.Ordinal) ||
                              definition.Definition.Contains('\r', StringComparison.Ordinal)))
            {
                throw new ArgumentException(
                    $"The prepended definition {definition.Name} needs a value on one line.", parameterName);
            }
        }

        return copy;
    }

    /// <summary>Gives a stage's profile prefix.</summary>
    /// <param name="stage">A checked stage.</param>
    /// <returns><c>vs</c>, <c>ps</c> or <c>cs</c>.</returns>
    private static string StagePrefix(ShaderStage stage)
    {
        return stage switch
        {
            ShaderStage.Vertex => "vs",
            ShaderStage.Pixel => "ps",
            _ => "cs"
        };
    }

    /// <summary>Builds BMT's key, then the prepended definitions in their own order.</summary>
    /// <returns>The key.</returns>
    private string BuildKey()
    {
        var key = new StringBuilder();
        key.Append(SourceName).Append('|').Append(EntryPoint).Append('|').Append(Profile).Append('|');
        if (_definitions.Length > 0)
        {
            key.Append(' ').AppendJoin(',',
                _definitions.Select(static definition => $"{definition.Name}={definition.Definition}")
                    .Order(StringComparer.Ordinal));
        }

        if (_prependedDefinitions.Length > 0)
        {
            key.Append("|prepended ").AppendJoin(',',
                _prependedDefinitions.Select(static definition => $"{definition.Name}={definition.Definition}"));
        }

        return key.ToString();
    }
}
