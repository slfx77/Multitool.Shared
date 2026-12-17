# Native image source and relink guide

**Restoration status, November 11, 2026: the pinned material inputs are recovered;
the bounded Windows receiver command check passed.** The old `TestOutput`
directory was not restored after the Windows reinstall. The existing location
`TestOutput/deadline-platform-20261024/magick-relink-inputs/` now holds all 15
source archives, both dependency archives, the Configure executable and the
unchanged package notice: 343,917,557 bytes before guides, the current manifest
and validation records. Commit ZIP roots/comments, archive integrity and recorded
release/package hashes were checked; the 15 source ZIPs total the recorded
104,150,418 bytes. Individual source ZIP hashes are current observations, since
the historical manifest is unavailable.

`inventory-provenance.json` records those recovered identities. The original
authored receiver instructions were unavailable, so `receiver-windows-x64.md`
was reconstructed from the pinned sources. Recovery itself ran no downloaded
tool, native build or replacement test. Subsequent isolated Windows validation
built the modified lqr, ImageMagick libraries and native wrapper, then passed a
fresh initializer/module-identity probe and one AWE PNG baseline/replacement/
restored comparison. The first wrapper invocation failed with MSB1009; using
the pinned root-level `Magick.Native.sln` fixed the reconstructed command.
The failure remains recorded. Current Linux receiver and selected local delivery
qualification are recorded below. This
current manifest does not recreate a historical receipt; restoring the October
27/28 attachment receipts, old logs or diagnostic receiver binaries is not a
readiness prerequisite. Historical replacement checks retain their recorded
scope; the new Windows check qualifies only the recorded corrected sequence.

The set has not been attached to an application release or public download.
This guide does not supply the archives by itself. The distributor must provide
the material set below, with a manifest bound to the delivered native files and
a clear source-access location beside
the binary download. A general upstream project link is not that delivery.

## Selected stock files

These are the unchanged x64 payloads from `Magick.NET-Q16-AnyCPU` 15.0.0, Q16,
without HDRI or OpenMP. Each was compared byte-for-byte with its entry in the
retained NuGet package. The diagnostic marker receivers are excluded.

| Platform / package-relative file | Bytes | SHA-256 |
| --- | ---: | --- |
| `runtimes/win-x64/native/Magick.Native-Q16-x64.dll` | 24785072 | `b38daca46aa374944116d8da9f6a16a5c09c2fcaabd9eed8f8e080b8f01e0a36` |
| `runtimes/linux-x64/native/Magick.Native-Q16-x64.dll.so` | 38638192 | `698904771e316fb34b2991c0055189088e773e143934f4385bd29eef1bb06d90` |

The package is 88,423,276 bytes, SHA-256
`a3be30d46967419777fb56161aa3d2198e3ed221153949a0972f8e58aa433e8c`.
Its managed source declaration is commit
`79bb8700d7fe3a564f62926ab299fc2520cb2269`. The declared native chain is
Magick.Native `4dcdad28530c14c8d35687fdeb1ecc8d39b01e30`, ImageMagick
`211e5b975a0019a88dcef5f84c1193f46738d815`, Dependencies
`f586cbad542b5d7f7927c7ebac376e497c869131`, and Windows Configure
`08ea96dd18267b90a56204a598ba2b30db20c6b7`.

The delivered manifest must include the immutable sizes/hashes and exact commits
of all source/input archives and tools, selected native identities above, actual
modifications, and applicable notice paths. The October inventory recorded those
inputs and distinguished upstream-declared corresponding inputs from independently
checked file/library matches. No specific missing source modification was identified
in the bounded local review. The complete source-to-object history is unproved;
that limitation and the missing stock PDB do not create a requirement to reconstruct
every upstream build.

## Required material layout

The recovered layout retains the original inputs without duplicating source trees:

```text
image-native-relink.md
inventory-provenance.json
receiver-windows-x64.md          # Windows and Linux source/relink instructions
sources/                        # 11 covered-family + 4 build-source ZIPs
windows-x64-static-noOpenMP-linked-runtime.zip
linux-x64-static.zip
tools/Configure.Release.x64.exe
notices/Magick.NET/Notice.txt
```

The 11 covered-family archives are Cairo, Croco, de265, FriBidi, GdkPixbuf, GLib,
heif, lqr, Pango, LibRaw and librsvg. The four build-source archives are
Magick.Native, ImageMagick, Dependencies and Configure. Preserve their original
license/notice files and configuration/build scripts. The two binary dependency
ZIPs provide compatible relink inputs for other components; their original
notices and conditions also apply. Delivering those complete ZIPs also delivers
their covered static libraries.

`Notice.txt` must remain the original 428,101-byte file, SHA-256
`a08ce0f18e36f83c971ab35a7504523fa25a797e99eec57e67c96ab4648b1409`.
Include the applicable full license texts retained in the source archives,
including both GPL 3 and LGPL 3 where required. Keep third-party copyrights and
permissions intact; the application's own license does not replace them.

## Connect an application delivery to these materials

Place `IMAGE-NATIVE-SOURCE.md` beside each delivered application's executable.
Identify that application version/checkpoint and platform, the selected native
filename and SHA-256, and the package version above. Link to this guide and the
exact accompanying `inventory-provenance.json`; record the manifest's final
SHA-256 with the material download. Keep the original
`notices/Magick.NET/Notice.txt` in the application delivery.

When the materials travel with the application, use relative links that remain
valid when the complete delivery is moved. When the selected delivery provisions
use a separate source/material download, give its specific versioned location
beside the binary download and in the sidecar. A link to a developer's `TestOutput`,
package cache or WSL home directory is not a recipient access path. In particular,
an inventory entry connecting a Linux guest publication to materials on its
Windows host records local provenance; it does not establish delivery to a Linux
recipient.

Before release, check the sidecar from the recipient's application directory:
its links must reach the selected guide, manifest and all material paths without
the developer checkout or cache. Match the final executable/native identities to
the selected inventory entry rather than treating an older checkpoint as current.
Keep historical entries intact. This path check neither chooses the distribution
terms nor replaces their source-availability, notice and installation-information
obligations; public release and applicable component/tool/platform terms still
require their separate decisions.

## Local readiness and later distribution

Use one accompanying material set per delivery root, shared by the selected
applications and platforms:

```text
<delivery>/
  <application>/
    win-x64/                    # selected Windows publication and notices
    linux-x64/                  # selected Linux publication and notices
  native-image-source/          # the complete material layout listed above
```

Each application's `IMAGE-NATIVE-SOURCE.md` links to
`../../native-image-source/image-native-relink.md` and
`../../native-image-source/inventory-provenance.json`. All paths within the
material set remain relative to that set. Preserve one copy of the common
materials; do not duplicate them per application. This is the intended recipient
layout, not a claim that the retained developer publications already use it.

Before calling the local candidate ready, select its exact executable and native
identities, include their original notices and full component terms, bind the
matching materials, and check the complete layout from outside the checkout.
Reuse the existing Windows/Linux replacement demonstrations unless the native
payload or replacement path changes. A local attachment with developer-relative
links does not pass this movable-layout check.

The text-only helper `tools/validation/native_image_delivery.py` binds an already
prepared layout; it does not copy materials or binaries, build, publish or launch
an application. Run it against a delivery root outside Git checkouts and package
caches. Its `native-image-source/` directory must already contain the required
layout and existing schema-1 inventory above. Select the trusted input inventory
hash independently, then repeat `--application` for each new or replaced
application/platform; executable and native paths are relative to the delivery
root:

```text
python tools/validation/native_image_delivery.py bind --root C:/delivery --inventory-sha256 <trusted-input-sha256> --application AweMultitool win-x64 <application-checkpoint> AweMultitool/win-x64/AweMultitool.exe AweMultitool/win-x64/Magick.Native-Q16-x64.dll
python tools/validation/native_image_delivery.py check --root C:/delivery --inventory-sha256 <reported-final-sha256>
```

Binding verifies the material inputs, selected stock-native identities and original
package notices. It preserves historical inventory fields, appends replaced
bindings to `deliveryBindingHistory`, and records current `deliveryBindings`.
Previously selected applications remain included and must still match unless
explicitly replaced. The final inventory is serialized before all sidecars receive
its hash; every retained application's sidecar is refreshed. Unknown authored
sidecars are refused rather than overwritten. Only the inventory and generated
sidecars change. An interrupted multi-file text replacement can leave stale
sidecars; `check` refuses that state, and an intentional rebind using the newly
selected inventory hash repairs it. `check` is read-only and should be repeated
after moving the complete layout outside the development location. These checks
establish file identities and relative links, not executable/source equivalence,
native behavior, other component terms or final published-output acceptance.

`bind` requires exclusive caller ownership of the complete delivery until it
finishes; do not run simultaneous bind operations or edit its inputs. It compares
the selected inventory bytes again before staging text and immediately before the
first replacement, refusing observed provenance changes without overwriting them.
These checks do not serialize concurrent writers or make the multi-file update
atomic.

The planned Windows distribution procedure is a controlled handoff: provide
the versioned component terms before sending the binaries and obtain the
recipient's explicit agreement to the applicable component-specific terms.
The delivery notice identifies which components those terms cover and preserves
their third-party/open-source exceptions. This procedure adds no restrictions
to independently licensed application code. A public download would need an
equivalent agreement step in the separately approved distribution workflow;
this guide neither creates that service nor establishes anyone's agreement.

Local readiness requires the documented procedure and qualified output layout.
Packaging/hosting and an actual third-party handoff, including obtaining
recipient agreement, occur only in a separately authorized release. Once
distribution occurs, maintain source availability for the period required by the
applicable terms. Do not keep local readiness open merely because no outside
recipient has received the application yet.

## Modify and relink

1. Verify the material manifest. Stage source archives into a new work directory
   outside the bundle, installed application and package cache. Strip only each
   recorded archive root. Keep original inputs unchanged.
2. Follow `receiver-windows-x64.md` in a disposable work directory. It gives a bounded lqr
   Windows source-project generation/relink recipe and Linux configure/CMake
   recipe, explicit archive search paths and required private headers. The
   Windows sequence and reconstructed Linux lqr sequence have the bounded checks
   described in this guide. Its
   broader-family notes identify the pinned build order, generated GLib tools,
   Cairo configuration substitution and refusal of implicit fallback downloads;
   those additional family builds are also unverified. Modify the chosen library and
   retain the changes and dates required by its terms. Rebuild that library and
   source-dependent consumers, then ImageMagick and Magick.Native. Compatible
   unchanged relink inputs may be retained.
3. Use the listed tool prerequisites. Windows instructions use MSVC v145,
   Windows SDK 10.0.26100.0 and the retained Configure executable; Linux needs
   its stated C/C++/Autotools/CMake and, for relevant families, Meson/Ninja/Python
   tools. These are not automatically installed. The generator's successful
   self-rebuild, rebuilding every codec and byte-identical upstream output are
   optional demonstrations, not extra delivery conditions.
4. Test a replacement in a disposable application copy. Stop its processes,
   record the original native file's hash, and preserve that exact file. Replace
   only the native asset identified by that copy's deployment layout. On Linux,
   rename the built `libMagick.Native-Q16-x64.dll.so` to the expected
   `Magick.Native-Q16-x64.dll.so`. Start a fresh process so the old module is not
   still loaded. After all children exit, restore the original in `finally` and
   verify its hash. Never replace a NuGet cache asset or a shared installed copy.

Library source plus the retained Native/ImageMagick source, scripts and permitted
binary relink inputs provide the intended native relink boundary. The application
can load a replacement native library; its separate managed source need not be
rebuilt merely to exercise that path. Do not impose terms that prohibit the
covered modifications or reverse engineering needed to debug them. Provide any
installation information required for the actual form of delivery.

Cairo's retained configuration selects MPL-1.1, and its root COPYING confirms the
implementation's MPL-1.1/LGPL-2.1 choice. Preserve both original texts; identify
where the covered source and modifications are available. For other covered
libraries, preserve their exact LGPL versions and associated terms. Provide
source/relink access with the binary delivery and maintain availability as the
chosen delivery provisions require.

## Evidence and remaining delivery work

Modified-lqr rebuild/relink and fresh application replacement passed on Windows
and Linux. These bounded demonstrations need no repeat merely to prepare the
materials. They do not prove every codec's behavior. The historical Linux test
receiver required GLIBC 2.38, versus symbols through 2.29 in the stock library,
and was not selected for distribution. Choose a toolchain compatible with the target platform
when producing a recipient replacement.

On 2026-11-12, the reconstructed Linux lqr, ImageMagick and
Magick.Native commands passed in the unchanged 2 GiB Ubuntu guest with one build
job. Fresh published AWE `fa93cdb6` canvas and OTV `24589e72` cold-thumbnail
operations passed the modified initializer and stock/replacement/restored output
comparisons; both consumed Shared `aa09b468`. The exact stock sidecars were
restored. The diagnostic receiver required GLIBC 2.38 and is
not selected for distribution. Exact native, application and receipt identities
are recorded in the inventory's `linuxCommandValidation`; the historical Linux
check retains its original scope. This is not lqr algorithm or other-codec proof.

The selected local layout passed binding and move/restore checks for its four
Windows and two Linux publications. Existing Windows bindings were preserved.
Other application/platform selections, applicable component/tool/platform terms
and final release outputs remain separately qualified. No currently observed
missing modification is being held open as an additional source-reconstruction gate. Local retention and this guide do not
establish completed delivery, whole-application licensing or release readiness.
The delivery's `inventory-provenance.json` must record the exact material identities
and qualification limits. The repository also retains its wider declaration
history in `docs/dependency-licenses.md`; that history is not needed to locate
the source archives, notices or relink inputs in this material set.
