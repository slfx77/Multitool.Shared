using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks copied scene warnings, bounded lazy input and invariant source identity during localization.</summary>
public sealed class SceneDiagnosticTests
{
    /// <summary>Scene warnings own their collection and preserve exact immutable entries in adapter order.</summary>
    [Fact]
    public void SceneCopiesWarningsWithoutChangingTheirIdentifiers()
    {
        var first = new SceneDiagnostic("texture.unavailable", DocumentText.Raw("first"));
        var second = new SceneDiagnostic("texture.unavailable", DocumentText.Raw("second"));
        var warnings = new List<SceneDiagnostic> { first, second };
        var document = Document(warnings);
        warnings.Clear();
        Assert.Equal(2, document.Diagnostics.Count);
        Assert.Same(first, document.Diagnostics[0]);
        Assert.Same(second, document.Diagnostics[1]);
        Assert.Throws<NotSupportedException>(() => ((IList<SceneDiagnostic>)document.Diagnostics).Clear());
        Assert.Empty(Document().Diagnostics);
        Assert.Equal("texture.unavailable", first.Code);
    }

    /// <summary>
    ///     Missing-texture messages resolve shared resources while filenames, numeric source values and codes remain
    ///     unchanged.
    /// </summary>
    [Fact]
    public void SharedTextureWarningsLocalizeWithoutReinterpretingSourceValues()
    {
        const string source = "textures/actor_{0}.omt";
        object?[] arguments = [source, DocumentText.Resource("SceneDiagnostics.Encoding", "OMT", 5, 7)];
        var diagnostic = new SceneDiagnostic("texture.encoding.unsupported",
            DocumentText.Resource("SceneDiagnostics.TextureUnavailable", arguments));
        arguments[0] = "replaced";
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true);

        var expected =
            "Texture “textures/actor_{0}.omt” is unavailable (OMT encoding 5, subformat 7). Affected surfaces are shown without that texture.";
        Assert.Equal(expected, diagnostic.Message.Resolve(english));
        var expanded = diagnostic.Message.Resolve(pseudo);
        Assert.NotEqual(expected, expanded);
        Assert.Contains(source, expanded, StringComparison.Ordinal);
        Assert.Equal("texture.encoding.unsupported", diagnostic.Code);
        Assert.Equal("Scene notes", english.GetString("SceneDiagnostics.Title"));
        Assert.Equal("raw {0}\r\nsource",
            new SceneDiagnostic("raw", DocumentText.Raw("raw {0}\r\nsource")).Message.Resolve(pseudo));
    }

    /// <summary>Missing codes, messages and collection entries fail before a scene can publish an ambiguous warning.</summary>
    [Fact]
    public void InvalidWarningContractsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new SceneDiagnostic(" ", DocumentText.Raw("warning")));
        Assert.Throws<ArgumentNullException>(() => new SceneDiagnostic("texture.unavailable", null!));
        Assert.Throws<ArgumentException>(() => Document([null!]));
    }

    /// <summary>
    ///     Overlong lazy input stops after the first excessive row and disposes its producer instead of truncating or
    ///     exhausting it.
    /// </summary>
    [Fact]
    public void DiagnosticEnumerationIsBoundedAndDisposed()
    {
        var warning = new SceneDiagnostic("texture.unavailable", DocumentText.Raw("warning"));
        var yielded = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => Document(CountedWarnings(warning,
            () => yielded++, () => disposed = true)));
        Assert.Equal(ModelDocument.MaximumDiagnostics + 1, yielded);
        Assert.True(disposed);
        Assert.Equal(ModelDocument.MaximumDiagnostics,
            Document(Enumerable.Repeat(warning, ModelDocument.MaximumDiagnostics)).Diagnostics.Count);
    }

    /// <summary>Unclassified legacy producers remain warnings rather than silently losing omission severity.</summary>
    [Fact]
    public void LegacyConstructorRetainsWarningSeverity()
    {
        Assert.Equal(SceneDiagnosticSeverity.Warning,
            new SceneDiagnostic("source.fallback", DocumentText.Raw("Retain this actual limitation.")).Severity);
    }

    /// <summary>Explicit severity changes presentation only; immutable source code and message retain their exact identity.</summary>
    /// <param name="severity">Each supported presentation classification.</param>
    [Theory]
    [InlineData(SceneDiagnosticSeverity.Information)]
    [InlineData(SceneDiagnosticSeverity.Warning)]
    [InlineData(SceneDiagnosticSeverity.Error)]
    public void ExplicitSeverityRetainsSourceIdentity(SceneDiagnosticSeverity severity)
    {
        var message = DocumentText.Raw("raw source {0}\r\nretained");
        var diagnostic = new SceneDiagnostic("source.exact", message, severity);
        Assert.Equal(severity, diagnostic.Severity);
        Assert.Equal("source.exact", diagnostic.Code);
        Assert.Same(message, diagnostic.Message);
        Assert.Same(diagnostic, Document([diagnostic]).Diagnostics[0]);
    }

    /// <summary>Undefined enum values fail before an ambiguous observation can enter a scene.</summary>
    /// <param name="value">An undefined underlying enum value.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void UndefinedSeverityIsRejected(int value)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneDiagnostic("source.exact", DocumentText.Raw("message"), (SceneDiagnosticSeverity)value));
        Assert.Equal("severity", error.ParamName);
    }

    /// <summary>The existing automatic machine JSON retains exactly Code and Message for every presentation severity.</summary>
    [Fact]
    public void PresentationSeverityPreservesLegacyJsonShape()
    {
        var message = DocumentText.Raw("source {0}\r\nexact");
        var legacy = JsonSerializer.Serialize(new SceneDiagnostic("source.exact", message));
        using var document = JsonDocument.Parse(legacy);
        Assert.Collection(document.RootElement.EnumerateObject(),
            code => Assert.Equal("Code", code.Name),
            text => Assert.Equal("Message", text.Name));
        foreach (var severity in Enum.GetValues<SceneDiagnosticSeverity>())
        {
            Assert.Equal(legacy, JsonSerializer.Serialize(new SceneDiagnostic("source.exact", message, severity)));
        }
    }

    /// <summary>Shared factual labels and pseudo-localization preserve code, source path and digest arguments.</summary>
    [Fact]
    public void FactualLabelsLocalizeWithoutChangingProvenance()
    {
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true);
        Assert.Equal("Information: 2", english.Format("SceneDiagnostics.InformationCount", 2));
        Assert.Equal("Warnings: 3", english.Format("SceneDiagnostics.WarningCount", 3));
        Assert.Equal("Errors: 1", english.Format("SceneDiagnostics.ErrorCount", 1));
        const string code = "source.axis-frame";
        const string source = "archive!models/source_{0}.gr2";
        var digest = new string('a', 64);
        var entry = pseudo.Format("SceneDiagnostics.Entry",
            pseudo.GetString("SceneDiagnostics.Severity.Information"), code, "raw source note");
        var provenance = pseudo.Format("SceneDiagnostics.Provenance", source, digest);
        Assert.Contains(code, entry, StringComparison.Ordinal);
        Assert.Contains("raw source note", entry, StringComparison.Ordinal);
        Assert.Contains(source, provenance, StringComparison.Ordinal);
        Assert.Contains(digest, provenance, StringComparison.Ordinal);
        Assert.NotEqual(english.GetString("SceneInspection.Details"), pseudo.GetString("SceneInspection.Details"));
    }

    /// <summary>Creates an otherwise empty scene so diagnostic assertions do not depend on geometry or renderer admission.</summary>
    /// <param name="diagnostics">Optional warning sequence under test.</param>
    /// <returns>The immutable scene contract.</returns>
    private static ModelDocument Document(IEnumerable<SceneDiagnostic>? diagnostics = null)
    {
        return new ModelDocument("test", "scene", [], [], [], diagnostics: diagnostics);
    }

    /// <summary>Produces a bounded test sequence with observable advancement and deterministic enumerator cleanup.</summary>
    /// <param name="warning">The immutable row repeated by the producer.</param>
    /// <param name="onYield">Records each consumed row.</param>
    /// <param name="onDispose">Records disposal even when admission throws.</param>
    /// <returns>Slightly more than the admitted number of rows, without allocating an oversize list.</returns>
    private static IEnumerable<SceneDiagnostic> CountedWarnings(SceneDiagnostic warning, Action onYield,
        Action onDispose)
    {
        try
        {
            for (var index = 0; index < ModelDocument.MaximumDiagnostics + 2; index++)
            {
                onYield();
                yield return warning;
            }
        }
        finally
        {
            onDispose();
        }
    }
}
