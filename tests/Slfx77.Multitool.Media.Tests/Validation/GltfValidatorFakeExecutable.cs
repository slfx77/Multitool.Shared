using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Creates synthetic validator executables that record their arguments and replay behavior files.</summary>
/// <remarks>
///     A fake must be a real executable at a chosen path and name (PATH lookup needs gltf_validator.exe on Windows), so
///     Windows uses a tiny console program compiled once by Windows PowerShell's Add-Type and copied per test, while Unix
///     uses a /bin/sh script given its exec bit at test time. Both write args.bin (each argument UTF-8 encoded and
///     NUL-terminated), append to runs.log, publish pid.txt atomically, then replay stderr.txt, stdout.bin and exit.txt,
///     sleeping first when sleep.flag exists and copying their last argument to received.bin when capture-input.flag does.
/// </remarks>
internal static class GltfValidatorFakeExecutable
{
    private const string WindowsSource = """
                                         using System;
                                         using System.Diagnostics;
                                         using System.IO;
                                         using System.Text;
                                         using System.Threading;

                                         public static class FakeGltfValidator
                                         {
                                             public static int Main(string[] args)
                                             {
                                                 string directory = AppDomain.CurrentDomain.BaseDirectory;
                                                 MemoryStream echoed = new MemoryStream();
                                                 UTF8Encoding utf8 = new UTF8Encoding(false);
                                                 foreach (string argument in args)
                                                 {
                                                     byte[] bytes = utf8.GetBytes(argument);
                                                     echoed.Write(bytes, 0, bytes.Length);
                                                     echoed.WriteByte(0);
                                                 }
                                                 Publish(Path.Combine(directory, "args.bin"), echoed.ToArray());
                                                 File.AppendAllText(Path.Combine(directory, "runs.log"), "run\n");
                                                 if (File.Exists(Path.Combine(directory, "capture-input.flag")) && args.Length > 0)
                                                     File.Copy(args[args.Length - 1], Path.Combine(directory, "received.bin"), true);
                                                 Publish(Path.Combine(directory, "pid.txt"), Encoding.ASCII.GetBytes(Process.GetCurrentProcess().Id.ToString()));
                                                 if (File.Exists(Path.Combine(directory, "sleep.flag"))) Thread.Sleep(60000);
                                                 Emit(Path.Combine(directory, "stderr.txt"), Console.OpenStandardError());
                                                 Emit(Path.Combine(directory, "stdout.bin"), Console.OpenStandardOutput());
                                                 string exitPath = Path.Combine(directory, "exit.txt");
                                                 return File.Exists(exitPath) ? int.Parse(File.ReadAllText(exitPath).Trim()) : 0;
                                             }

                                             private static void Emit(string path, Stream destination)
                                             {
                                                 if (!File.Exists(path)) return;
                                                 byte[] bytes = File.ReadAllBytes(path);
                                                 destination.Write(bytes, 0, bytes.Length);
                                                 destination.Flush();
                                             }

                                             private static void Publish(string path, byte[] bytes)
                                             {
                                                 string pending = path + ".pending";
                                                 File.WriteAllBytes(pending, bytes);
                                                 if (File.Exists(path)) File.Delete(path);
                                                 File.Move(pending, path);
                                             }
                                         }
                                         """;

    private const string UnixScript = """
                                      #!/bin/sh
                                      d=$(dirname "$0")
                                      : > "$d/args.pending"
                                      for a in "$@"; do printf '%s\000' "$a" >> "$d/args.pending"; done
                                      mv "$d/args.pending" "$d/args.bin"
                                      echo run >> "$d/runs.log"
                                      if [ -f "$d/capture-input.flag" ]; then for last; do :; done; cp -- "$last" "$d/received.bin"; fi
                                      printf '%s' $$ > "$d/pid.pending"; mv "$d/pid.pending" "$d/pid.txt"
                                      if [ -f "$d/sleep.flag" ]; then exec sleep 60; fi
                                      if [ -f "$d/stderr.txt" ]; then cat "$d/stderr.txt" >&2; fi
                                      if [ -f "$d/stdout.bin" ]; then cat "$d/stdout.bin"; fi
                                      if [ -f "$d/exit.txt" ]; then exit "$(cat "$d/exit.txt")"; fi
                                      exit 0

                                      """;

    private static readonly Lazy<Task<string>> WindowsTemplate = new(CompileWindowsTemplateAsync);

    /// <summary>Creates one fake executable at an exact path.</summary>
    /// <param name="path">The fully qualified executable path; its directory must exist.</param>
    internal static async Task CreateAsync(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            File.Copy(await WindowsTemplate.Value, path);
            return;
        }

        await File.WriteAllTextAsync(path, UnixScript.ReplaceLineEndings("\n"), TestContext.Current.CancellationToken);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                   UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                                   UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
    }

    /// <summary>Compiles the Windows fake once per source revision and reuses it across test runs.</summary>
    /// <returns>The compiled template executable.</returns>
    private static async Task<string> CompileWindowsTemplateAsync()
    {
        var revision = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(WindowsSource)))[..16];
        var root = Path.Combine(AppContext.BaseDirectory, "TestOutput");
        var final = Path.Combine(root, "gltf-validator-fake-" + revision);
        var executable = Path.Combine(final, "FakeGltfValidator.exe");
        if (File.Exists(executable))
        {
            return executable;
        }

        var shell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell",
            "v1.0",
            "powershell.exe");
        Assert.SkipWhen(!File.Exists(shell), "Windows PowerShell is unavailable to compile the fake glTF validator.");
        var staging = Path.Combine(root, "gltf-validator-fake-staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        using var watchdog = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            var source = Path.Combine(staging, "FakeGltfValidator.cs");
            var output = Path.Combine(staging, "FakeGltfValidator.exe");
            await File.WriteAllTextAsync(source, WindowsSource, watchdog.Token);
            var script = "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; " +
                         $"Add-Type -Path '{Quote(source)}' -OutputAssembly '{Quote(output)}' -OutputType ConsoleApplication";
            var info = new ProcessStartInfo(shell)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[]
                     {
                         "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                         Convert.ToBase64String(Encoding.Unicode.GetBytes(script))
                     })
            {
                info.ArgumentList.Add(argument);
            }

            using var process = Process.Start(info) ??
                                throw new InvalidOperationException("Windows PowerShell did not start.");
            var standardOutput = process.StandardOutput.ReadToEndAsync(watchdog.Token);
            var standardError = process.StandardError.ReadToEndAsync(watchdog.Token);
            try
            {
                await process.WaitForExitAsync(watchdog.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(true);
                throw;
            }

            var diagnostics = await standardError + await standardOutput;
            Assert.True(process.ExitCode == 0 && File.Exists(output),
                "Windows PowerShell could not compile the fake glTF validator: " + diagnostics);
            try
            {
                Directory.Move(staging, final);
            }
            catch (IOException) when (File.Exists(executable))
            {
                // A concurrent test process published the same revision first.
            }

            return executable;
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, true);
            }
        }
    }

    /// <summary>Escapes a path inside a PowerShell single-quoted literal.</summary>
    /// <param name="value">The path.</param>
    /// <returns>The escaped literal contents.</returns>
    private static string Quote(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }
}
