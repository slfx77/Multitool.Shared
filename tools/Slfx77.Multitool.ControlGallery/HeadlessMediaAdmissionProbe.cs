using System.Text.Json;
using System.Text.Json.Nodes;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Writes bounded actual Windows admission evidence without creating a window, preview or graphics surface.</summary>
/// <remarks>The launcher must enforce a process deadline; cancellation cannot replace successful native disposal.</remarks>
internal sealed class HeadlessMediaAdmissionProbe
{
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private readonly string _reportPath;
    private readonly string _fixtureDirectory;
    private readonly JsonArray _checks = [];
    private readonly List<string> _failures = [];

    /// <summary>Reserves one fresh report and borrows existing fixture paths without starting native work.</summary>
    /// <param name="reportPath">A new JSON file in an existing output directory; existing evidence is never overwritten.</param>
    /// <param name="fixtureDirectory">The existing tone.wav and Windows-unsupported NUT fixture directory.</param>
    internal HeadlessMediaAdmissionProbe(string reportPath, string fixtureDirectory)
    {
        _reportPath = Path.GetFullPath(reportPath);
        _fixtureDirectory = Path.GetFullPath(fixtureDirectory);
        using var report = File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
    }

    /// <summary>Runs the original Windows admission suite with its unchanged receipt identifiers.</summary>
    /// <returns>Zero only after successful observations and retirement.</returns>
    internal Task<int> RunAsync() => RunChecksAsync("headless-media-admission", async token =>
    {
        var admission = new NativeMediaAdmissionChecks(_fixtureDirectory, Check, token);
        await admission.CheckWindowsFirstAsync("tone.wav");
        token.ThrowIfCancellationRequested();
        await admission.CheckCleanDeclineAsync();
        token.ThrowIfCancellationRequested();
        await admission.CheckWindowsFirstCancellationAsync();
        token.ThrowIfCancellationRequested();
        await admission.CheckWindowsFirstMissingInputAsync();
    },
        "Existing native PCM WAV and Windows-unsupported NUT fixtures only",
        "Pre-canceled requests; no deterministic mid-decode cancellation injection",
        "No window, GPU rendering, poster, audio playback, native late fallback or consumer adoption claim",
        "Malformed fixtures may be classified SourceNotSupported by Windows; no no-fallback claim for them");

    /// <summary>Exercises the owning fallback request with real input handles and explicitly controlled failures.</summary>
    /// <returns>Zero only after every production request and returned prepared source retires.</returns>
    internal Task<int> RunFinalDeclineAsync() => RunChecksAsync("headless-media-final-decline",
        token => new NativeMediaFinalDeclineProbe(_fixtureDirectory, Check, token).RunAsync(),
        "Existing PCM WAV only; fixture bytes are borrowed unchanged",
        "Reflection exposes the existing internal fallback request; no replacement owner or playback clock",
        "Provider/callback/cleanup errors are explicit injections, not real operating-system failures",
        "Native track observations are absent in this request-level suite",
        "No window, GPU rendering, poster, audio playback, late player event or Neversoft conversion acceptance",
        "Complete source-track correspondence, playback restoration and consumer retirement remain separate gates");

    /// <summary>Owns one bounded diagnostic lifetime and writes fresh terminal observations after the suite returns.</summary>
    /// <param name="probeName">The invariant identifier for the explicitly selected suite.</param>
    /// <param name="run">The real diagnostic operations sharing this lifetime.</param>
    /// <param name="limitations">The selected suite's evidence boundaries.</param>
    /// <returns>Zero only when every measured check and required retirement succeeds.</returns>
    private async Task<int> RunChecksAsync(string probeName, Func<CancellationToken, Task> run,
        params string[] limitations)
    {
        using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var completed = false;
        try { await run(shutdown.Token); completed = true; }
        catch (Exception error)
        {
            _failures.Add(error.ToString());
            Console.Error.WriteLine(error);
        }

        var passed = completed && _failures.Count == 0;
        var failures = new JsonArray();
        foreach (var error in _failures) failures.Add(error);
        var bounds = new JsonArray();
        foreach (var limitation in limitations) bounds.Add(limitation);
        bounds.Add("Native managed deadlines do not replace the launcher's process deadline or successful disposal");
        var report = new JsonObject
        {
            ["probe"] = probeName,
            ["completed"] = completed,
            ["released"] = passed,
            ["windowConstruction"] = "Skipped by explicit App launch branch",
            ["passed"] = passed,
            ["checks"] = _checks,
            ["failures"] = failures,
            ["limitations"] = bounds
        };
        await File.WriteAllTextAsync(_reportPath, report.ToJsonString(ReportOptions), CancellationToken.None);
        return passed ? 0 : 1;
    }

    /// <summary>Records actual observations in the existing check-array format and fails immediately on a mismatch.</summary>
    /// <param name="name">The invariant assertion identifier.</param>
    /// <param name="passed">The actual condition.</param>
    /// <param name="details">Optional native metadata or exception information.</param>
    private void Check(string name, bool passed, JsonObject? details = null)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed, ["details"] = details });
        if (!passed) throw new InvalidOperationException("Native file media probe failed: " + name);
    }
}
