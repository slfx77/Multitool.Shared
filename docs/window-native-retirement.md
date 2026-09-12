# Window closure and retained native ownership

`WindowLifetime` now accepts an optional `canCloseAfterShutdown` callback. The
callback runs on the owning UI thread after ordered cleanup, including cleanup
failure. It must confirm that resources no longer require the mounted window.
Returning false or throwing retains the native window and its close subscription;
the diagnostic sink observes the reason and `IsCloseDeferred` records the outcome.

A later coordinated close request rechecks ownership without repeating cleanup.
It cannot force a false check or retry a component's already retained retirement
failure. Direct `Window.Close()` remains an explicitly limited fallback because
it bypasses coordinated native close admission. Existing callers without the
optional callback retain their established behavior.

The concrete AWT integration separates successful native view retirement from
conversion, browser, settings and trace errors. Graphics release follows native
retirement; the callback permits destruction only after those native prerequisites
are gone. A failed native retirement retains its source, graphics and mounted
window. Ordinary settings errors therefore do not imply native ownership remains.

The development window probe adds `retained`, `retained-fault` and
`admission-fault` modes. They observe mounted content through two refused close
requests, then allow closure after an explicit synthetic retirement confirmation.
All three require exactly one cleanup operation. These are injected ownership
checks, not a claim of real driver-failure recovery. **The new native probe modes,
WinUI compilation and actual AWT close behavior remain unvalidated.**
