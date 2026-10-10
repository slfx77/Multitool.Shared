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

    /// <summary>Runs real muted metadata/admission checks and writes terminal evidence only after all accepted calls return.</summary>
    /// <returns>Zero only when every check completes and verifies retirement; otherwise one.</returns>
    /// <remarks>No poster, decoded playback, late recovery, canvas, window or capture path is called.</remarks>
    internal async Task<int> RunAsync()
    {
        using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var completed = false;
        try
        {
            var admission = new NativeMediaAdmissionChecks(_fixtureDirectory, Check, shutdown.Token);
            await admission.CheckWindowsFirstAsync("tone.wav");
            shutdown.Token.ThrowIfCancellationRequested();
            await admission.CheckCleanDeclineAsync();
            shutdown.Token.ThrowIfCancellationRequested();
            await admission.CheckWindowsFirstCancellationAsync();
            shutdown.Token.ThrowIfCancellationRequested();
            await admission.CheckWindowsFirstMissingInputAsync();
            completed = true;
        }
        catch (Exception error)
        {
            _failures.Add(error.ToString());
            Console.Error.WriteLine(error);
        }

        // A failure is not evidence that every native owner released; successful checks include exclusive reopening.
        var released = completed && _failures.Count == 0;
        var passed = completed && released && _failures.Count == 0;
        var failures = new JsonArray();
        foreach (var error in _failures) failures.Add(error);
        var report = new JsonObject
        {
            ["probe"] = "headless-media-admission",
            ["completed"] = completed,
            ["released"] = released,
            ["windowConstruction"] = "Skipped by explicit App launch branch",
            ["passed"] = passed,
            ["checks"] = _checks,
            ["failures"] = failures,
            ["limitations"] = new JsonArray(
                "Existing native PCM WAV and Windows-unsupported NUT fixtures only",
                "Pre-canceled requests; no deterministic mid-decode cancellation injection",
                "No window, GPU rendering, poster, audio playback, native late fallback or consumer adoption claim",
                "Malformed fixtures may be classified SourceNotSupported by Windows; no no-fallback claim for them",
                "Native managed deadlines do not replace the launcher's process deadline or successful disposal")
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
