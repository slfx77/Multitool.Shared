# Khronos glTF Validator (pinned, restored per user, never committed)

This directory pins the command-line [Khronos glTF Validator](https://github.com/KhronosGroup/glTF-Validator)
that Multitool uses to check exported `.glb`/`.gltf` files. It holds only the pin and the tooling that restores,
locates and verifies the validator. **The validator itself is never stored here**: it lives in each user's cache
directory, outside every work tree.

| File | Purpose |
| --- | --- |
| `gltf-validator.json` | The pin: the single source of truth for the release, archives and payload members. `Slfx77.Multitool.Media` embeds it as `Slfx77.Multitool.Media.Validation.gltf-validator.json`. |
| `gltf_validator_tool.py` | `restore`, `locate` and `verify` (Python 3.10 or later, standard library only). `locate()` is importable. |
| `test_gltf_validator_tool.py` | Offline unit tests using synthetic archives and a synthetic pin. |

These files are Multitool's own work under the repository's 0BSD license. The validator payload is not.

## Provenance

| Field | Value |
| --- | --- |
| Upstream | KhronosGroup/glTF-Validator |
| Version | `2.0.0-dev.3.10` (banner `glTF 2.0 Validator, version 2.0.0-dev.3.10`) |
| Tag | `2.0.0-dev.3.10`, a lightweight tag |
| Commit | `bcd52cc4ba5f333b2999a58f67cc05ddf28b4fb1` |
| GitHub release id | `181161523`, published 2024-10-22T12:06:31Z, flagged prerelease (every upstream release is) |
| Toolchain | Dart 2.19.6 (stable), as embedded in the executables |
| Copyright and license | The Khronos Group Inc., Apache-2.0 |

Upstream publishes no digests (the GitHub API reports none for these assets). Every size and SHA-256 in the pin was
measured by Multitool on 2026-09-23 by stream-hashing the three release archives and each of their members.

## Platforms

| RID | Archive (asset id) | Archive bytes | Archive SHA-256 | Executable | Executable SHA-256 |
| --- | --- | --- | --- | --- | --- |
| `win-x64` | `gltf_validator-2.0.0-dev.3.10-win64.zip` (200903724) | 2,320,898 | `c5068f51205deedc28acc3529ee7e11ee60e853454f673093398eba80142202c` | `gltf_validator.exe`, PE32+ x86-64 | `4388a152ff90b68c6430ae03862e05e257a9d50a500ed7d0eb1cd420dc75ff96` |
| `linux-x64` | `gltf_validator-2.0.0-dev.3.10-linux64.tar.xz` (200903719) | 2,082,740 | `168eba887964125abe17ae97899b38d0b3cfd73c266c78424c194929ddcbc522` | `gltf_validator`, ELF64 x86-64 (glibc) | `5cba1e097935c9efd929d24a49610824259b030f0ae45672273bfbcbb5b87a62` |
| `osx-x64` | `gltf_validator-2.0.0-dev.3.10-macos64.tar.xz` (200903722) | 1,824,740 | `bce89ceea00b4d3191a8779018f41744b84a4539b127465d63ba83ad0f243fef` | `gltf_validator`, Mach-O x86_64 | `4751098c84469231c4e06e2ba0f2fe472f3143a35725c7a168b595d2110d7eef` |

Each payload is exactly five files: the executable, `LICENSE`, `NOTICES`, `docs/config-example.yaml` and
`docs/validation.schema.json` (the pin lists every size and SHA-256). Archives download from
`https://github.com/KhronosGroup/glTF-Validator/releases/download/2.0.0-dev.3.10/<archive>`. No arm64 build exists:
Windows arm64 uses `win-x64` and macOS arm64 uses `osx-x64` through emulation; Linux arm64 and every other system are
unsupported. The `web.zip` asset is not pinned.

## License and redistribution

**Never redistribute the payload**: no commit, CI artifact, publish output, package or zip may contain it until a
separate notice review is recorded. The reason is an incomplete notice set, not the Apache-2.0 license itself:

- The executables embed the Dart runtime and packages, whose BSD-3-Clause, MIT and zlib-style notices the upstream
  `NOTICES` file carries.
- They also embed **BoringSSL** and **zlib**, whose notices upstream `NOTICES` omits.

So `LICENSE` plus `NOTICES` is necessary but not sufficient. The pin records this as `embeddedNoticesIncomplete: true`
and `redistribution: "forbidden pending notice review"`. Restoring the validator for local development and testing
is fine; shipping it is not.

## Where the payload goes

`restore` writes to the directory `Slfx77.Multitool.Core.Caching.ApplicationCacheLocation.GetDirectory("Multitool",
"tool-cache")` returns, and the Python tool mirrors those rules exactly:

| System | Tool-cache directory |
| --- | --- |
| Windows | `<LocalAppData known folder>\Slfx77\Multitool\tool-cache` (normally `%LOCALAPPDATA%`) |
| macOS | `~/Library/Caches/Slfx77/Multitool/tool-cache` |
| Linux | `$XDG_CACHE_HOME/Slfx77/Multitool/tool-cache` when `XDG_CACHE_HOME` is a nonblank absolute path, otherwise `~/.cache/Slfx77/Multitool/tool-cache` |

Below it:

```text
gltf-validator/
  archives/<archive name>                           verified archive cache
  2.0.0-dev.3.10/
    <rid>/                                          the payload: exactly the pinned members
    <rid>.restore-receipt.json                      how it was restored (beside, never inside, the payload)
```

`restore` refuses a destination inside a Git work tree that contains this script.

## Commands

Run from the Multitool.Shared root (in an application checkout, prefix the script path with
`shared/Multitool.Shared/`).

```sh
# Restore for this machine: the cached archive if it verifies, otherwise an HTTPS download.
python tools/vendor/gltf-validator/gltf_validator_tool.py restore

# Offline, from an archive you downloaded yourself (its SHA-256 is checked before anything is extracted).
python tools/vendor/gltf-validator/gltf_validator_tool.py restore --offline --archive <path to gltf_validator-2.0.0-dev.3.10-win64.zip>

# Offline, adopting an existing unpacked copy (exactly the pinned members are copied and verified;
# anything else, such as a README, is reported and ignored).
python tools/vendor/gltf-validator/gltf_validator_tool.py restore --offline --adopt <directory holding gltf_validator.exe, LICENSE, NOTICES and docs/>

# Re-hash the restored payload (exit 1 on any missing, changed or extra file).
python tools/vendor/gltf-validator/gltf_validator_tool.py verify

# Find a validator the way the Media library does (exit 0 only when found).
python tools/vendor/gltf-validator/gltf_validator_tool.py locate --json
```

`restore` also accepts `--platform win-x64|linux-x64|osx-x64`, and `restore`, `locate` and `verify` accept
`--cache-root DIR`, which replaces the tool-cache directory and exists for tests. An existing payload that verifies
is left unchanged; one that fails is replaced from a verified source. On Windows a running validator can prevent the
replacement; `restore` then says so and leaves the old payload in place.

## Lookup order

`locate` here and `KhronosGltfValidator.LocateAsync` in `Slfx77.Multitool.Media` stop at the first hit:

1. An explicit path, else the first nonblank environment variable in the configured list. It must be a fully
   qualified path to an existing file, otherwise the result is `OverrideInvalid` with no fall-through.
2. The per-user payload for this machine's RID. If its directory exists, the executable must match the pinned
   SHA-256, otherwise `PayloadInvalid` with no fall-through.
3. Legacy candidates supplied by the caller (fully qualified, existing), in order.
4. `gltf_validator.exe` (Windows) or `gltf_validator` on `PATH`.
5. Otherwise `NotFound`, with every probed location and the restore command.

Candidates from steps 1, 3 and 4 are identified by running `--version` and reading the banner (stderr first, then
stdout; the exit code is ignored because `--version` exits 1). A different version is `VersionMismatch` unless the
caller relaxes the version requirement; an unreadable banner is `ProbeFailed`. On an unsupported RID the result is
`UnsupportedPlatform` unless step 1 or 3 finds a validator.

## Environment variables

| Name | Meaning |
| --- | --- |
| `MULTITOOL_GLTF_VALIDATOR` | Fully qualified path to a validator executable; overrides the per-user payload. |
| `MULTITOOL_GLTF_VALIDATOR_TESTS` | `1` enables the installed-validator tests in `Slfx77.Multitool.Media.Tests`; they then fail, rather than skip, when no validator is found. |
| `XDG_CACHE_HOME`, `HOME` | Choose the tool-cache directory on Linux and macOS, as described above. |

## Runtime notes

- `--version` and `--help` print the banner and usage to stderr only and exit 1.
- `-o`/`--stdout` prints the JSON report to stdout (not allowed with directory input). `-h` means `--threads`, not help.
- The exit code is nonzero only when the report contains at least one error.

## Bumping the pin

1. Choose the release and read its identity from the GitHub API: release id, publication date, prerelease flag, and
   the tag's ref (lightweight or annotated) and commit.
2. Download every platform archive, then record its size and SHA-256 and the size, SHA-256 and executable flag of
   every member. Confirm the toolchain from the executable and the banner from `--version`.
3. Update `gltf-validator.json` (`version`, `tag`, `tagKind`, `commit`, `releaseId`, `releasePublished`,
   `prerelease`, `toolchain`, `measuredOn` and every platform entry) and this README.
4. Repeat the notice review for the new executables before changing `embeddedNoticesIncomplete` or
   `redistribution`.
5. Update the independently hard-coded constants in `test_gltf_validator_tool.py` and in
   `tests/Slfx77.Multitool.Media.Tests/Validation/`.
6. Run `python -m unittest discover -s tools/vendor/gltf-validator`, then `restore`, `verify` and `locate`, and the
   Media tests with `MULTITOOL_GLTF_VALIDATOR_TESTS=1`.

Old versions stay in their own version directories in the cache until removed by hand.
