// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Vortice.D3DCompiler;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The compile options of a shader permutation, written once for both compilers.</summary>
/// <remarks>
///     <para>
///         A permutation keeps its options when its shader model changes, so a port changes one field. FXC has one
///         language and no language switch; it ignores <see cref="LanguageVersion" />, which DXC receives as
///         <c>-HV</c>. Version 2018 keeps FXC's meaning of the scalar <c>&amp;&amp;</c>, <c>||</c> and <c>?:</c>
///         operators, which evaluate both sides; 2021 makes them short-circuit.
///     </para>
///     <para>
///         <see cref="ToString" /> is the canonical text that pack fingerprints cover, so a changed option makes a pack
///         stale. Instances are immutable and safe from any thread.
///     </para>
/// </remarks>
public sealed class ShaderCompileOptions
{
    /// <summary>Creates options after checking the language version and optimization level.</summary>
    /// <param name="languageVersion">The HLSL language version: 2016, 2017, 2018 or 2021.</param>
    /// <param name="strictness">Strict language rules: FXC's ENABLE_STRICTNESS, DXC's <c>-Ges</c>.</param>
    /// <param name="ieeeStrictness">IEEE-strict floating point: FXC's IEEE_STRICTNESS, DXC's <c>-Gis</c>.</param>
    /// <param name="optimizationLevel">The optimization level, 0 to 3.</param>
    /// <param name="warningsAreErrors">Whether a warning fails the compilation.</param>
    /// <param name="unboundedDescriptorTables">Whether descriptor tables may be unbounded, as BMT's shaders require.</param>
    /// <exception cref="ArgumentOutOfRangeException">The language version or optimization level is not one listed.</exception>
    public ShaderCompileOptions(int languageVersion, bool strictness, bool ieeeStrictness, int optimizationLevel,
        bool warningsAreErrors, bool unboundedDescriptorTables)
    {
        if (languageVersion is not (2016 or 2017 or 2018 or 2021))
        {
            throw new ArgumentOutOfRangeException(nameof(languageVersion), languageVersion,
                "The HLSL language version must be 2016, 2017, 2018 or 2021.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(optimizationLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(optimizationLevel, 3);
        LanguageVersion = languageVersion;
        Strictness = strictness;
        IeeeStrictness = ieeeStrictness;
        OptimizationLevel = optimizationLevel;
        WarningsAreErrors = warningsAreErrors;
        UnboundedDescriptorTables = unboundedDescriptorTables;
    }

    /// <summary>
    ///     Gets the strict policy of Shared's scene, palette-light and screen-background programs: language 2018, strict
    ///     and IEEE-strict, optimization level 3, warnings as errors, bounded descriptor tables.
    /// </summary>
    /// <remarks>For FXC these are exactly the flags the scene compiler has always passed.</remarks>
    public static ShaderCompileOptions Strict { get; } = new(2018, true, true, 3, true, false);

    /// <summary>
    ///     Gets the options of a compile that passes no flags of its own: language 2018, no strictness, optimization level
    ///     1, warnings allowed, unbounded descriptor tables.
    /// </summary>
    /// <remarks>
    ///     For FXC these are exactly the default flags of <see cref="ShaderCompiler.CompileSource" />, under which the
    ///     gallery's and the sample's programs have always compiled; level 1 is FXC's own default level.
    /// </remarks>
    public static ShaderCompileOptions CompilerDefault { get; } = new(2018, false, false, 1, false, true);

    /// <summary>Gets the HLSL language version; FXC ignores it.</summary>
    public int LanguageVersion { get; }

    /// <summary>Gets whether strict language rules apply.</summary>
    public bool Strictness { get; }

    /// <summary>Gets whether floating point is IEEE-strict.</summary>
    public bool IeeeStrictness { get; }

    /// <summary>Gets the optimization level, 0 to 3.</summary>
    public int OptimizationLevel { get; }

    /// <summary>Gets whether a warning fails the compilation.</summary>
    public bool WarningsAreErrors { get; }

    /// <summary>Gets whether descriptor tables may be unbounded.</summary>
    public bool UnboundedDescriptorTables { get; }

    /// <summary>Maps the options to FXC's flags.</summary>
    /// <returns>The flags <see cref="ShaderCompiler" /> passes to <c>D3DCompile</c>.</returns>
    public ShaderFlags ToFxcFlags()
    {
        var flags = OptimizationLevel switch
        {
            0 => ShaderFlags.OptimizationLevel0,
            1 => ShaderFlags.OptimizationLevel1,
            2 => ShaderFlags.OptimizationLevel2,
            _ => ShaderFlags.OptimizationLevel3
        };
        if (Strictness)
        {
            flags |= ShaderFlags.EnableStrictness;
        }

        if (IeeeStrictness)
        {
            flags |= ShaderFlags.IeeeStrictness;
        }

        if (WarningsAreErrors)
        {
            flags |= ShaderFlags.WarningsAreErrors;
        }

        if (UnboundedDescriptorTables)
        {
            flags |= ShaderCompiler.AllowUnboundedDescriptorTables;
        }

        return flags;
    }

    /// <summary>Maps the options to DXC's arguments, in a fixed order.</summary>
    /// <returns>The language version, optimization level and the strictness and warning switches that apply.</returns>
    /// <remarks>
    ///     DXC accepts unbounded descriptor tables without a switch, so <see cref="UnboundedDescriptorTables" /> adds none.
    /// </remarks>
    public IReadOnlyList<string> ToDxcArguments()
    {
        var arguments = new List<string>
        {
            "-HV",
            LanguageVersion.ToString(CultureInfo.InvariantCulture),
            "-O" + OptimizationLevel.ToString(CultureInfo.InvariantCulture)
        };
        if (Strictness)
        {
            arguments.Add("-Ges");
        }

        if (IeeeStrictness)
        {
            arguments.Add("-Gis");
        }

        if (WarningsAreErrors)
        {
            arguments.Add("-WX");
        }

        return arguments;
    }

    /// <summary>Writes the canonical text of every option, in a fixed order.</summary>
    /// <returns>For example <c>language=2018;strict=1;ieee=1;optimization=3;warnings-as-errors=1;unbounded=0</c>.</returns>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"language={LanguageVersion};strict={Bit(Strictness)};ieee={Bit(IeeeStrictness)};optimization={OptimizationLevel};warnings-as-errors={Bit(WarningsAreErrors)};unbounded={Bit(UnboundedDescriptorTables)}");
    }

    /// <summary>Writes a boolean as 1 or 0.</summary>
    /// <param name="value">The value.</param>
    /// <returns>1 when true, otherwise 0.</returns>
    private static int Bit(bool value)
    {
        return value ? 1 : 0;
    }
}
