# External process services

This assembly depends on Core only. It does not reference Media, SharpGLTF,
WinUI, Blender, or FFmpeg. Existing process types retain their
`Slfx77.Multitool.Media.Processes` namespace and are forwarded by Media.

`MediaProcessRunner` keeps its existing defaults: bounded diagnostics, optional
bounded binary stdout, cancellation, and completion grace after a pipe reaches
EOF or the parent exits. Quiet execution has no deadline unless the caller sets
`MediaProcessOptions.ExecutionLimits`.

For bounded conversion, set `ExecutionLimits = new MediaProcessExecutionLimits(...)`.
The defaults are ten minutes, a 4 GiB memory ceiling, a 2 GiB available-memory
reserve, and five-second observations. Admission requires at least
`max(4 GiB, ceiling + reserve)` available physical memory, so the default requires
6 GiB. Lowering or disabling the ceiling cannot lower the 4 GiB admission floor.
Admission fails before launch; it does not wait or bypass the requirement.

Windows processes are assigned immediately after launch to a job with aggregate
and per-process committed-memory limits and kill-on-close ownership. Assignment
is not suspended launch: descendants created before assignment are not captured.
Setup failure terminates the exact launched process instead of continuing without
the job. Cleanup closes the job even when the parent has exited. Non-Windows
platforms use sampled parent memory and the existing live-process-tree cleanup;
this does not provide a job-equivalent descendant ceiling or orphan ownership.

The watchdog observes physical availability and parent private/resident memory.
Unknown measurements fail explicitly, except that unavailable macOS private bytes
remain null and resident memory supplies the process threshold. A successful
`MediaProcessResult.MemoryUsage` retains observations and the Windows job peak.
Sampled values are not exact peaks. Caller cancellation retains its original token;
deadline expiry is a `TimeoutException`; memory threshold failure is a
`ProcessMemoryLimitException`. A native memory limit may instead produce a nonzero
exit, which remains the caller's responsibility to interpret.

`Slfx77.Multitool.Media.Processing.Tools.ExternalToolLocator` checks an explicit
path, the shared `ExternalToolSettings`, absolute PATH entries, then caller-supplied
installation directories. A stale explicit or saved selection is an error. It
never searches bundled tools or the working directory implicitly, launches a
version command, or saves a discovered path. Descriptors provide executable names,
directory acceptance, a minimum version, and a metadata profile. The bounded
version cache records file identity and applicable installation-directory evidence.
Version metadata is preliminary admission; an external writer must still verify
the tool's actual runtime version and its output. No executable is bundled here.
