using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Owns synthetic shell children and explicit pipe-release signals without locating unrelated processes.</summary>
/// <remarks>The pipe-inheritance and atomic readiness patterns derive from NMT; see the adjacent notice.</remarks>
internal sealed class MediaProcessFixture : IDisposable
{
    // This type is compiled only in the fixture's owned Windows PowerShell process.
    private const string NativePipeScript = "Add-Type -TypeDefinition '" + """
                                                                           using System;
                                                                           using System.Collections.Generic;
                                                                           using System.Runtime.InteropServices;
                                                                           public static class MediaTestPipe
                                                                           {
                                                                               /// <summary>Gets this fixture process standard handle.</summary>
                                                                               [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int which);
                                                                               /// <summary>Closes a verified current-process pipe alias.</summary>
                                                                               [DllImport("kernel32.dll", SetLastError=true)] private static extern bool CloseHandle(IntPtr handle);
                                                                               /// <summary>Changes inheritance flags on a verified current-process pipe alias.</summary>
                                                                               [DllImport("kernel32.dll", SetLastError=true)] private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
                                                                               /// <summary>Tests kernel-object identity rather than numeric handle equality or a pipe name.</summary>
                                                                               [DllImport("kernelbase.dll")] private static extern bool CompareObjectHandles(IntPtr first, IntPtr second);
                                                                               /// <summary>Queries only this process handle snapshot; the buffer is bounded to one MiB.</summary>
                                                                               [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int kind, IntPtr buffer, int bytes, out int required);

                                                                               /// <summary>Captures current-process aliases of one exact standard pipe without opening other processes.</summary>
                                                                               /// <param name="target">The borrowed standard handle, kept open throughout identity checks.</param>
                                                                               /// <returns>Matching handles, excluding the original handle, which the caller closes last.</returns>
                                                                               private static List<IntPtr> FindAliases(IntPtr target)
                                                                               {
                                                                                   for (int bytes = 16384; bytes <= 1048576; bytes *= 2)
                                                                                   {
                                                                                       IntPtr buffer = Marshal.AllocHGlobal(bytes);
                                                                                       try
                                                                                       {
                                                                                           int required;
                                                                                           int status = NtQueryInformationProcess(new IntPtr(-1), 51, buffer, bytes, out required);
                                                                                           if (status == unchecked((int)0xC0000004)) continue;
                                                                                           if (status < 0) throw new InvalidOperationException("Fixture handle snapshot failed: " + status);
                                                                                           int stride = IntPtr.Size * 3 + 16;
                                                                                           long count = Marshal.ReadIntPtr(buffer).ToInt64();
                                                                                           if (count < 0 || count > (bytes - IntPtr.Size * 2) / stride)
                                                                                               throw new InvalidOperationException("Fixture handle snapshot has an invalid count.");
                                                                                           var aliases = new List<IntPtr>();
                                                                                           for (int index = 0; index < count; index++)
                                                                                           {
                                                                                               IntPtr handle = Marshal.ReadIntPtr(buffer, IntPtr.Size * 2 + index * stride);
                                                                                               if (handle != target && CompareObjectHandles(target, handle)) aliases.Add(handle);
                                                                                           }
                                                                                           return aliases;
                                                                                       }
                                                                                       finally { Marshal.FreeHGlobal(buffer); }
                                                                                   }
                                                                                   throw new InvalidOperationException("Fixture handle snapshot exceeds its one MiB bound.");
                                                                               }

                                                                               /// <summary>Prevents every matching pipe alias from leaking into this fixture child.</summary>
                                                                               /// <param name="which">The Win32 standard-handle identifier.</param>
                                                                               public static void RemoveStandardInheritance(int which)
                                                                               {
                                                                                   IntPtr target = GetStdHandle(which);
                                                                                   foreach (IntPtr handle in FindAliases(target))
                                                                                       if (CompareObjectHandles(target, handle) && !SetHandleInformation(handle, 1, 0))
                                                                                           throw new InvalidOperationException("Fixture pipe alias inheritance could not be cleared.");
                                                                                   if (!SetHandleInformation(target, 1, 0))
                                                                                       throw new InvalidOperationException("Fixture standard pipe inheritance could not be cleared.");
                                                                               }

                                                                               /// <summary>Closes matching aliases first, then the standard handle, without ending either fixture process.</summary>
                                                                               /// <param name="which">The Win32 standard-handle identifier.</param>
                                                                               public static void CloseStandardPipe(int which)
                                                                               {
                                                                                   IntPtr target = GetStdHandle(which);
                                                                                   foreach (IntPtr handle in FindAliases(target))
                                                                                       if (CompareObjectHandles(target, handle) && !CloseHandle(handle))
                                                                                           throw new InvalidOperationException("Fixture pipe alias could not be closed.");
                                                                                   if (!CloseHandle(target)) throw new InvalidOperationException("Fixture standard pipe could not be closed.");
                                                                               }
                                                                           }
                                                                           """ + "'; ";

    private readonly string _directory = Path.Combine(AppContext.BaseDirectory, "TestOutput",
        "media-process-" + Guid.NewGuid().ToString("N"));

    private readonly List<Process> _owned = [];
    private readonly string _shell;

    /// <summary>Finds the platform shell and creates one isolated directory for the test's signals.</summary>
    internal MediaProcessFixture()
    {
        _shell = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0",
                "powershell.exe")
            : "/bin/sh";
        Assert.SkipWhen(!File.Exists(_shell), "The platform shell is unavailable for the owned-process fixture.");
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Whether the child atomically published its complete process identifier list.</summary>
    internal bool IsReady => File.Exists(Path.Combine(_directory, "ready"));

    /// <summary>Reaps only retained fixture-owned handles and removes this instance's signal directory.</summary>
    public void Dispose()
    {
        foreach (var process in _owned)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }

                process.WaitForExit(2000);
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception or NotSupportedException)
            {
                // A runner may already have reaped this exact fixture-owned process.
            }
            finally
            {
                process.Dispose();
            }
        }

        Directory.Delete(_directory, true);
    }

    /// <summary>Builds an argument-list invocation that publishes its parent identifier before running the supplied body.</summary>
    /// <param name="windows">A trusted test-authored PowerShell body.</param>
    /// <param name="unix">A trusted test-authored shell body.</param>
    /// <returns>A shell invocation with both output pipes redirected and no stdin pipe.</returns>
    internal ProcessStartInfo Command(string windows, string unix)
    {
        return StartInfo(
            PublishWindows("$PID.ToString()") + windows, PublishUnix("printf '%s' $$") + unix);
    }

    /// <summary>Creates a quiet parent and child, optionally closing one pipe or exiting the parent after release.</summary>
    /// <param name="closeStdout">
    ///     Closes the parent's actual stdout handle after release while the child has a separate stdout
    ///     pipe.
    /// </param>
    /// <param name="overflowAfterStderr">
    ///     Closes stderr after release, then writes 65 stdout bytes after a second explicit
    ///     signal.
    /// </param>
    /// <param name="exitParent">Exits the parent after release while its child retains stdout.</param>
    /// <param name="overflowBeforeEof">Writes 65 bytes after release while both output pipes and both processes remain live.</param>
    /// <returns>A command whose complete parent/child identifiers are published before waiting for test signals.</returns>
    internal ProcessStartInfo Tree(bool closeStdout = false, bool overflowAfterStderr = false, bool exitParent = false,
        bool overflowBeforeEof = false)
    {
        var child = "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(
            Encoding.Unicode.GetBytes("$ProgressPreference = 'SilentlyContinue'; [Threading.Thread]::Sleep(60000)"));
        var windows = NativePipeScript;
        // Windows PowerShell retains pipe aliases; each matching handle must stop inheriting.
        if (closeStdout)
        {
            windows += RemoveInheritance(-11);
        }

        if (overflowAfterStderr || exitParent)
        {
            windows += RemoveInheritance(-12);
        }

        windows += "$childInfo = New-Object Diagnostics.ProcessStartInfo; " +
                   $"$childInfo.FileName = '{QuoteWindows(_shell)}'; $childInfo.Arguments = '{child}'; " +
                   "$childInfo.UseShellExecute = $false; $childInfo.CreateNoWindow = $true; " +
                   $"$childInfo.RedirectStandardOutput = ${(closeStdout ? "true" : "false")}; " +
                   "$childInfo.RedirectStandardError = $true; " +
                   "$childProcess = [Diagnostics.Process]::Start($childInfo); " +
                   PublishWindows("($PID.ToString() + ',' + $childProcess.Id)") + WaitWindows("release");
        var unix = closeStdout ? "sleep 60 >/dev/null 2>/dev/null & child=$!; " : "sleep 60 2>/dev/null & child=$!; ";
        unix += PublishUnix("printf '%s,%s' $$ $child") + WaitUnix("release");
        if (closeStdout)
        {
            windows += "[Console]::Out.Flush(); " + CloseHandle(-11);
            unix += "exec 1>&-; ";
        }

        if (overflowAfterStderr)
        {
            windows += "[Console]::Error.Flush(); " + CloseHandle(-12) +
                       $"[IO.File]::WriteAllText('{QuoteWindows(Path.Combine(_directory, "stderr-closed"))}', 'closed'); " +
                       WaitWindows("overflow") +
                       "$bytes = New-Object byte[] 65; $out = [Console]::OpenStandardOutput(); $out.Write($bytes, 0, $bytes.Length); $out.Flush(); ";
            unix += "exec 2>&-; " + $"printf closed > '{QuoteUnix(Path.Combine(_directory, "stderr-closed"))}'; " +
                    WaitUnix("overflow") + "head -c 65 /dev/zero; ";
        }

        if (overflowBeforeEof)
        {
            windows +=
                "$bytes = New-Object byte[] 65; $out = [Console]::OpenStandardOutput(); $out.Write($bytes, 0, $bytes.Length); $out.Flush(); ";
            unix += "head -c 65 /dev/zero; ";
        }

        return StartInfo(windows + (exitParent ? "exit 0;" : "[Threading.Thread]::Sleep(60000);"),
            unix + (exitParent ? "exit 0" : "wait"));
    }

    /// <summary>Waits for readiness separately from cleanup deadlines and retains exact process handles while they are live.</summary>
    /// <param name="count">The expected number of fixture-owned processes.</param>
    internal async Task WaitReadyAsync(int count = 2)
    {
        await WaitSignalAsync("ready");
        var ids = File.ReadAllText(Path.Combine(_directory, "ready")).Split(',')
            .Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(count, ids.Length);
        foreach (var id in ids)
        {
            var process = Process.GetProcessById(id);
            _owned.Add(process);
            _ = process.SafeHandle;
            Assert.False(process.HasExited, "A fixture process exited before the test trigger.");
        }
    }

    /// <summary>Waits for a fixture signal with a cold-shell startup allowance and the test's cancellation token.</summary>
    /// <param name="name">A test-owned signal basename.</param>
    internal async Task WaitSignalAsync(string name)
    {
        var timer = Stopwatch.StartNew();
        while (!File.Exists(Path.Combine(_directory, name)) && timer.Elapsed < TimeSpan.FromSeconds(25))
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.True(File.Exists(Path.Combine(_directory, name)), "The fixture did not publish " + name + ".");
    }

    /// <summary>Releases one explicit child action after the test has observed readiness.</summary>
    /// <param name="name">The release signal, or the later stdout-overflow signal.</param>
    internal void Release(string name = "release")
    {
        File.WriteAllText(Path.Combine(_directory, name), "continue");
    }

    /// <summary>Confirms the exact retained parent and child still live before an EOF or cancellation trigger.</summary>
    internal void AssertAlive()
    {
        Assert.Equal(2, _owned.Count);
        Assert.All(_owned, process => Assert.False(process.HasExited));
    }

    /// <summary>Confirms the runner ended its live-parent process tree before returning.</summary>
    internal void AssertExited()
    {
        Assert.Equal(2, _owned.Count);
        Assert.All(_owned,
            process => Assert.True(process.WaitForExit(1000), "A fixture-owned process survived runner completion."));
    }

    /// <summary>Checks retained process handles immediately, without allowing input-release assertions to wait for exit.</summary>
    internal void AssertExitedWithoutWaiting()
    {
        Assert.Equal(2, _owned.Count);
        Assert.All(_owned, process => Assert.True(process.HasExited,
            "Input was released before a fixture-owned process exited."));
    }

    /// <summary>
    ///     Additionally requires the exact root handle to signal before input release, preserving existing descendant
    ///     checks.
    /// </summary>
    internal void AssertRootSignaledWithoutWaiting()
    {
        AssertExitedWithoutWaiting();
        Assert.True(_owned[0].WaitForExit(0),
            "Input was released before the fixture-owned root process handle signaled.");
    }

    /// <summary>Confirms a child retains stdout after its parent exits, without claiming the runner can find that orphan.</summary>
    internal void AssertOnlyChildAlive()
    {
        Assert.Equal(2, _owned.Count);
        Assert.True(_owned[0].WaitForExit(1000));
        Assert.False(_owned[1].HasExited);
    }

    /// <summary>Constructs a shell command with explicit argument boundaries and no visible window.</summary>
    /// <param name="windows">Trusted PowerShell text.</param>
    /// <param name="unix">Trusted POSIX shell text.</param>
    /// <returns>The caller-owned process start configuration.</returns>
    private ProcessStartInfo StartInfo(string windows, string unix)
    {
        var info = new ProcessStartInfo(_shell)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true
        };
        if (OperatingSystem.IsWindows())
        {
            foreach (var argument in new[]
                     {
                         "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                         Convert.ToBase64String(Encoding.Unicode.GetBytes(
                             "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; " + windows))
                     })
            {
                info.ArgumentList.Add(argument);
            }
        }
        else
        {
            info.ArgumentList.Add("-c");
            info.ArgumentList.Add(unix);
        }

        return info;
    }

    /// <summary>Builds atomic publication of a complete PowerShell-owned identifier list.</summary>
    /// <param name="expression">Trusted PowerShell expression yielding the comma-delimited identifiers.</param>
    /// <returns>Write-then-rename statements inside the fixture directory.</returns>
    private string PublishWindows(string expression)
    {
        var path = QuoteWindows(Path.Combine(_directory, "ready"));
        return
            $"[IO.File]::WriteAllText('{path}.pending', {expression}); [IO.File]::Move('{path}.pending', '{path}'); ";
    }

    /// <summary>Builds atomic publication of a complete POSIX-owned identifier list.</summary>
    /// <param name="command">A trusted printf command producing the identifier list.</param>
    /// <returns>Write-then-rename statements inside the fixture directory.</returns>
    private string PublishUnix(string command)
    {
        var path = QuoteUnix(Path.Combine(_directory, "ready"));
        return $"{command} > '{path}.pending'; mv '{path}.pending' '{path}'; ";
    }

    /// <summary>Builds a polling wait for a private PowerShell signal.</summary>
    /// <param name="name">The signal basename.</param>
    /// <returns>The trusted wait statements.</returns>
    private string WaitWindows(string name)
    {
        return
            $"while (-not [IO.File]::Exists('{QuoteWindows(Path.Combine(_directory, name))}')) {{ [Threading.Thread]::Sleep(25) }}; ";
    }

    /// <summary>Builds a polling wait for a private POSIX signal.</summary>
    /// <param name="name">The signal basename.</param>
    /// <returns>The trusted wait statements.</returns>
    private string WaitUnix(string name)
    {
        return $"while test ! -f '{QuoteUnix(Path.Combine(_directory, name))}'; do sleep 0.025; done; ";
    }

    /// <summary>Escapes a path inside a PowerShell single-quoted literal.</summary>
    /// <param name="value">The path.</param>
    /// <returns>The escaped literal contents.</returns>
    private static string QuoteWindows(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    /// <summary>Escapes a path inside a POSIX single-quoted literal.</summary>
    /// <param name="value">The path.</param>
    /// <returns>The escaped literal contents.</returns>
    private static string QuoteUnix(string value)
    {
        return value.Replace("'", "'\"'\"'", StringComparison.Ordinal);
    }

    /// <summary>Builds a checked request that prevents inheritance of every alias of one fixture-owned pipe.</summary>
    /// <param name="which">The Win32 standard-handle identifier.</param>
    /// <returns>The checked P/Invoke statement.</returns>
    private static string RemoveInheritance(int which)
    {
        return $"[MediaTestPipe]::RemoveStandardInheritance({which}); ";
    }

    /// <summary>Builds a checked close of every current-process handle for the selected standard pipe.</summary>
    /// <param name="which">The Win32 standard-handle identifier.</param>
    /// <returns>The checked P/Invoke statement.</returns>
    private static string CloseHandle(int which)
    {
        return $"[MediaTestPipe]::CloseStandardPipe({which}); ";
    }
}
