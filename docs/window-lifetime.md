# Window shutdown

`WindowLifetime` coordinates system and programmatic closure while application
resource cleanup runs on the owning UI thread. The window remains mounted and its
root control becomes disabled until cleanup completes. Applications provide one
ordered cleanup callback and a diagnostic sink; game readers, jobs and source
owners remain application responsibilities.

```csharp
_lifetime = new WindowLifetime(this, ApplicationFrame,
    DisposeWindowOwnersAsync, ReportShutdownFailure);

public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
```

The cleanup callback must attempt every owner, releasing dependent previews before
their browsing source, and propagate collected failures. It must not await the
same coordinator's `DisposeAsync` or `CloseAsync`, which would await itself.

For programmatic closure, call `CloseAsync`. System caption, taskbar and Alt+F4
closure use the cancelable `AppWindow.Closing` event. The shared owner publishes
its shutdown and close tasks before invoking native or application callbacks, so
duplicate and synchronous reentrant requests use the same operation. Final
destruction occurs after the canceled native notification has returned.

Explicit disposal propagates cleanup failures to its caller. Event-driven cleanup
reports a failure once and still attempts final closure; a failing diagnostic sink
falls back to tracing. Subscriptions detach when the window closes. Disposal by
itself retires application resources without destroying the window.

Calling `Window.Close` directly destroys the native window and can only invoke
fallback cleanup through `Closed`. It does not provide the mounted-tree guarantee.
This follows the documented distinction between
[system close requests](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.closing)
and [programmatic destruction](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.window.close).
The coordinator cannot compensate for application cleanup that returns while
workers still own resources; those application owners must await their work.

## Native validation

The development gallery accepts the explicit fixture invocation
`--window-lifetime-probe MODE RECEIPT`, with a new local JSON-lines evidence path.
Supported modes are `sync`, `slow`, `reentrant`, `fault`, `reporter-fault`,
`programmatic` and `direct`. Ordinary gallery launch is unchanged.

The initial component gate built with normal analyzers, zero warnings and zero
errors, and verified compiled source through matching assembly/PDB documents.
Seven native cases passed with exit code zero. They checked mounted and disabled
content through cleanup, exactly one owner invocation, duplicate system close,
reentrant close/disposal task identity, observed cleanup and reporter failures,
programmatic closure, and the direct-close fallback. These are component checks;
each application's own media, jobs and source lifetimes require consumer checks.

Local evidence is under ignored `TestOutput/pending-stock-controls/`:
`window-lifetime-native-v2-1/receipt.json`,
`window-lifetime-shared-pdb-v2.json`, `window-lifetime-native-pdb-v2.json`, and
`window-lifetime-native-v2-build.log`. The first harness attempt had a missing
PowerShell process exit code after synchronous closure; its recorded native event
order was correct. Retaining the process handle fixed that artifact issue before
the complete seven-case run. No production code changed between those runs.
The final probe documentation correction was rebuilt and all seven native cases
passed again against its exact final source; the shared production DLL was unchanged.

Bethesda's accepted pre-close handling supplied this implementation's starting
point. Its MIT notice and exact donor identity remain in `Shell/NOTICE.md` and
`Shell/LICENSE.BMT.txt`.
