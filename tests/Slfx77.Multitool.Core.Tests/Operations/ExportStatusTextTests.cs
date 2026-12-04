// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Operations;

/// <summary>Checks which catalog renders shared export captions and application-owned captions.</summary>
public sealed class ExportStatusTextTests
{
    /// <summary>
    ///     Shared accounting and nested failures remain localized after a display change without rerunning the export or
    ///     caption factory.
    /// </summary>
    /// <param name="outcome">A successful batch, a retained item failure, or an unhandled operation failure.</param>
    /// <returns>Completion after the real owned job retires and its retained captions are refreshed.</returns>
    [Theory]
    [InlineData("completed")]
    [InlineData("recoverable")]
    [InlineData("faulted")]
    public async Task RecoverableCaptionsUseSharedResourcesWithAnApplicationOverride(string outcome)
    {
        var operationCalls = 0;
        var captionCalls = 0;
        var failure = new IOException("cannot read {source}");
        var handler = new SequentialTestOperation<string, bool>((input, _) =>
        {
            operationCalls++;
            return input == "second{0}.bin" && outcome != "completed"
                ? Task.FromException<bool>(failure)
                : Task.FromResult(true);
        });
        await using var job = new OwnedSequentialJob<string, OperationAttempt<bool>>(
            new RecoverableOperation<string, bool>(handler, _ => outcome == "recoverable"));
        var result = await job.RunAsync(new SequentialOperationRequest<string, OperationAttempt<bool>>(
            ["first.bin", "second{0}.bin"]), cancellationToken: TestContext.Current.CancellationToken);
        var captions = RecoverableExportStatus.Create<string, bool>(written =>
        {
            captionCalls++;
            return written;
        }, input => input);
        var preparing = captions.CreateRenderer(captions.Preparing(2));
        var progress = captions.CreateRenderer(captions.Progress(new ExportProgressSummary(2, 1, 1)));
        var terminal = captions.CreateRenderer(captions.Terminal(result, 2));
        var capturedCaptionCalls = captionCalls;
        var language = new DisplayLanguage(ApplicationCatalog, language: "en-US");
        Assert.Equal("Application completed 2/2", language.Format("Operation.Export.Completed", 2, 2));
        Assert.Equal("Preparing to export 2 item(s)…", preparing(language.Catalog, language.IsPseudoLocalized));
        Assert.Equal("Exporting: 1 of 2 item(s) processed…", progress(language.Catalog, language.IsPseudoLocalized));
        var expected = outcome switch
        {
            "completed" => "Exported 2 of 2 item(s).",
            "recoverable" => "Exported 1 of 2 item(s).\nFailed items: 1\nsecond{0}.bin: cannot read {source}",
            _ => "Export failed after exporting 1 of 2 item(s): cannot read {source}"
        };
        Assert.Equal(expected, terminal(language.Catalog, language.IsPseudoLocalized));

        language.SetLanguage(DisplayLanguage.PseudoLanguage);
        var localized = terminal(language.Catalog, language.IsPseudoLocalized);
        Assert.NotEqual(expected, localized);
        Assert.DoesNotContain("Operation.Export.", localized);
        Assert.Contains("[", preparing(language.Catalog, language.IsPseudoLocalized));
        Assert.Contains("[", progress(language.Catalog, language.IsPseudoLocalized));
        if (outcome != "completed")
        {
            Assert.Contains("cannot read {source}", localized);
        }

        if (outcome == "recoverable")
        {
            Assert.Contains("second{0}.bin", localized);
        }

        language.SetLanguage("en-US");
        Assert.Equal(expected, terminal(language.Catalog, language.IsPseudoLocalized));
        Assert.Equal(2, operationCalls);
        Assert.Equal(capturedCaptionCalls, captionCalls);
    }

    /// <summary>Existing application captions retain their own catalog, live culture and raw argument values.</summary>
    [Fact]
    public void ApplicationCaptionsKeepTheirOriginalCatalogAcrossLanguageChanges()
    {
        var captions = new ExportStatusText<string, bool>(
            _ => DocumentText.Resource("Application.Export", 1.5, "scene{0}"),
            _ => DocumentText.Raw("progress"), (_, _) => DocumentText.Raw("done"));
        var render = captions.CreateRenderer(captions.Preparing(1));
        var language = new DisplayLanguage(ApplicationCatalog, language: "en-US");
        Assert.Equal("Application export 1.5: scene{0}", render(language.Catalog, language.IsPseudoLocalized));
        language.SetLanguage("fr-FR");
        Assert.Equal("Export application 1,5 : scene{0}", render(language.Catalog, language.IsPseudoLocalized));
    }

    /// <summary>Creates application captions and overrides one shared key to distinguish the two catalogs.</summary>
    /// <param name="culture">The current window's display culture.</param>
    /// <param name="pseudo">Whether the window selected pseudo-localization.</param>
    /// <returns>The application catalog for the selected display language.</returns>
    private static StringCatalog ApplicationCatalog(CultureInfo culture, bool pseudo)
    {
        return new StringCatalog(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string>
                {
                    ["Application.Export"] = "Application export {0:0.0}: {1}",
                    ["Operation.Export.Completed"] = "Application completed {0}/{1}"
                },
                ["fr-FR"] = new Dictionary<string, string>
                    { ["Application.Export"] = "Export application {0:0.0} : {1}" }
            }, culture, pseudo);
    }
}
