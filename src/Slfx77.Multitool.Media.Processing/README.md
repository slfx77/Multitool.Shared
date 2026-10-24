# External process services

This assembly depends on Core only. It does not reference Media, SharpGLTF,
WinUI, Blender, or FFmpeg. Existing process types retain their
`Slfx77.Multitool.Media.Processes` namespace and are forwarded by Media.

`MediaProcessRunner` keeps its existing defaults: bounded diagnostics, optional
bounded binary stdout, cancellation, and completion grace after a pipe reaches
EOF or the parent exits. Quiet execution has no deadline unless the caller sets
`MediaProcessOptions.ExecutionLimits`.

For bounded conversion, set `ExecutionLimits = new MediaProcessExecutionLimits(...)`.
The defaults are ten minutes, a 4 GiB memory ceiling, a 2 GiB available-capacity
reserve, and five-second observations. Admission requires at least
`max(4 GiB, ceiling + reserve)` available capacity, so the default requires 6 GiB.
On Windows this means validated current commit headroom, with physical availability
retained as telemetry rather than a separate floor for these pageable workloads.
Other platforms retain physical-memory admission. Current commit headroom excludes
possible future pagefile growth; an observation does not reserve that capacity.
Lowering or disabling the ceiling cannot lower the 4 GiB capacity admission floor.
Admission fails before launch; it does not wait or bypass the requirement.
SDK build admission is documented separately in
[build coordination](../../docs/build-coordination.md), including its optional
explicit physical-memory floor.

Windows processes are assigned immediately after launch to a job with aggregate
and per-process committed-memory limits and kill-on-close ownership. Assignment
is not suspended launch: descendants created before assignment are not captured.
Setup failure terminates the exact launched process instead of continuing without
the job. Cleanup closes the job even when the parent has exited. Non-Windows
platforms use sampled parent memory and the existing live-process-tree cleanup;
this does not provide a job-equivalent descendant ceiling or orphan ownership.

The watchdog observes current commit headroom on Windows, physical availability,
and parent private/resident memory. It enforces the capacity reserve using the
same platform policy as admission, independently of the process/job ceiling.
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

The model batch executor in Core uses `Models.ModelProcessMemoryObserver.CreateGate()`
from this assembly for real observations. It reuses `ProcessMemorySnapshot.Capture`
for the current application process; it does not create another OS-memory reader.
The gate admits each item at `max(4 GiB, 8 * sourceBytes + companionBytes + 2 GiB)`
available capacity, polls every five seconds for up to one minute, and cancels
running work below the 2 GiB capacity reserve. It uses current commit headroom on
Windows and physical availability elsewhere, like the external-process policy.
Applications declare source lengths and companion allowances
with provenance; an unknown length is not implicitly zero. External writers
still apply their own process/job limits in addition to this application gate.

`Core.Models.Export.ModelConvertOperation` takes the planner, its exact writer
registry and this gate. Its `ModelConvertRequest` borrows existing source leases
and a companion resolver, and accepts factories for fresh per-item cache scopes
and explained memory estimates. Callers retain every source owner through the
returned task and any explicitly returned unretired handles. A failed disposal
stops later items and returns the failed stream/cache handle without retrying it.

The executor retains compact per-item totals and streams full source coverage,
writer fidelity and memory evidence into an optional JSON report. It never
retains the completed model in the batch result. Model outputs survive individual
failures and cancellation. Report publication never overwrites an existing file;
a canceled run can still publish its partial accounting after decoder retirement.
A report failure is explicit and does not discard successful model conversions.
