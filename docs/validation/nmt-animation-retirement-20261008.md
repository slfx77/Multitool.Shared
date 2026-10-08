# Neversoft animation archive retirement — October 8, 2026

NMT runtime `59ee2504bb5a79f106801dd982fb1fe51875aa63` retains recorded and working
Shared pin `7229247640ab3084da9874f08333255969938b30`. Shared runtime is unchanged.

External animation catalogs now use Shared `MediaInputOwner` and asynchronous
leases. The caller retains a catalog before discovery starts, including failed or
canceled scans. Retirement drains discovery, releases children before parents,
and retries only unfinished cleanup. Preview/export callers retain their complete
lease-release lifetime; pane shutdown waits for it and retries retained failures.
Reset retires catalogs without blocking the UI. Failed preview cleanup is reported
without escaping an asynchronous event handler.

## Evidence

- **28 focused tests pass**, including eleven new cleanup/ownership cases.
  Existing PRE deferred reads and compression-table assertions remain. One
  existing explicit THAW private-corpus sweep was not run.
- Full Windows build: **348 warnings, 0 errors**. Portable application/test build:
  initially **940/0**; after correcting seven test diagnostics, the affected test
  rebuild is **622/0**, reusing unchanged production dependencies. No final
  diagnostics occur in this component's files. Existing diagnostic debt remains.
- The first Windows build was **355/0**; seven introduced brace warnings were
  fixed before the final build. Both focused test runs passed.
- [Manifest](../../TestOutput/nmt-animation-retirement-20261008/manifest.json)
  records nine committed source hashes and three built payloads. Adjacent logs
  retain initial and final results. No payload copies or new corpus fixtures were
  retained; tests create and dispose small synthetic archives.

This is implementation plus portable fault coverage and Windows compilation.
No new GUI interaction or forced GUI cleanup-failure acceptance is claimed.
Earlier native archive screenshots remain evidence for their recorded source.
Full migration, rendering fidelity, platform/release checks and quality remain open.

## Next browser component

Use one Models/Levels presentation adapter over Shared `ThumbnailGallery`,
`BrowserFilterToolbar`, view settings and bounded thumbnail loading. Preserve
different list columns, original `MeshFileEntry` identities, visible-row select
all/none, and checked hidden exports. Begin cached artwork with already admitted
static DDM scenes. Synthetic ROM/DS rows need explicit subasset identities; cache
keys need source, companion, occurrence and recipe fingerprints. These are pending
implementation requirements, not completed browser adoption.
