"""Check a published Bethesda CLI against the original English PC Fallout voice archives.

The extents below were read independently from the two v104 BSA file tables.
Only use the named uncompressed archives. Output includes original audio and
lip data, so keep the entire run directory private.
"""
import argparse
import json
import subprocess
from hashlib import sha256
from pathlib import Path

FO3 = "sound/voice/fallout3.esm/maleadult01defaultb/cg03_cg03dadconversation_000202b9_1"
NV = "sound/voice/falloutnv.esm/maleadult07/genericadult_barterexit_0017511d_1"
JULIE = "sound/voice/falloutnv.esm/femaleadult11/vfreeformf_juliefarkasjerr_0014c473_1"
OTHER = "sound/voice/falloutnv.esm/femaleadult11/vms47_juliefarkasjerry_0014c473_1"
EXTENTS = {
    FO3 + ".ogg": (473321556, 29358, "f1b580eca51edc47edf796840b2151c604d07e40ee572eab2f87cf2438b4e210"),
    FO3 + ".lip": (473252602, 4031, "4fb7692a2ecf97aa9467f1c752e042db3f880803b52a60c3abc3a61687bc4c32"),
    NV + ".ogg": (710875973, 15190, "3a9b67e41ae92260784e991b7186653d603adb9b4390f6094acd907efc8a7545"),
    NV + ".lip": (710362238, 2318, "0b45162d699664a847dbdb4192f72120c1b9d137285976ce9a31cbf8ab4e37df"),
    JULIE + ".ogg": (1121374191, 27168, "ae0fb09b0bbc9a00f09366e19204b5bb821fab3d84cf47e962a05f0ef41e06f5"),
    JULIE + ".lip": (1121354650, 6067, "360459d4228d8157e28632d9e5a6f8566e907dfa3a1596a328bdf173161a99ea"),
    OTHER + ".ogg": (1116172509, 27170, "ea0ea594165d6b342bcad3ec4ce805c0d6ef7e158a3f38f99834e09b0dc7d9e5"),
}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("fo3", type=Path, help="Fallout 3 PC 2008-09-26 Fallout - Voices.bsa")
    parser.add_argument("nv", type=Path, help="New Vegas Steam 2022-05-24 Fallout - Voices1.bsa")
    parser.add_argument("output", type=Path, help="New private scratch directory")
    args = parser.parse_args()
    if not __debug__:
        parser.error("Run without -O to enable all assertions.")
    cli, fo3, nv = (p.resolve(strict=True) for p in (args.binary, args.fo3, args.nv))
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    originals = {}
    for path, (position, length, digest) in EXTENTS.items():
        with (fo3 if path.startswith(FO3) else nv).open("rb") as archive:
            archive.seek(position)
            data = archive.read(length)
        assert sha256(data).hexdigest() == digest, f"Unexpected source edition for {path}"
        originals[path] = data

    def run(label, code, *command):
        result = subprocess.run([cli, *command], capture_output=True, timeout=160)
        (out / (label + ".stdout")).write_bytes(result.stdout)
        (out / (label + ".stderr")).write_bytes(result.stderr)
        assert result.returncode == code, (label, result.returncode, result.stderr[-400:])
        print(label, "exit", code, flush=True)
        return result.stdout

    def check(label, source, key, expected, *, provenance=None, plugin=None, response=1, collision=False):
        plugin = plugin or ("Fallout3.esm" if key == FO3 else "FalloutNV.esm")
        info = key.split("_")[-2].upper()
        voice = key.split("/")[-2]
        state = {0: "missing", 1: "resolved", 2: "ambiguous"}[len(expected)]
        code = 1 if collision else {"missing": 3, "resolved": 0, "ambiguous": 4}[state]
        dest = out / label
        if collision:
            existing = dest / (key + ".ogg")
            existing.parent.mkdir(parents=True)
            existing.write_bytes(b"keep")
        payload = json.loads(run(label, code, "dialogue", "audio", source, "--plugin", plugin,
                                 "--info", info, "--voice", voice, "--response", str(response),
                                 *(["--provenance", provenance] if provenance else []), "--json", "-o", dest))
        assert (payload["schemaVersion"], payload["state"], payload["originalInfoFormId"],
                payload["plugin"], payload["response"]) == (1, state, info, plugin, response), label
        candidates = payload["candidates"]
        assert sorted(c["path"] for c in candidates) == sorted(stem + ".ogg" for stem in expected), label
        for item in candidates:
            assert item["voiceType"] == voice
            if source.is_file():
                assert item["provenance"] == str(source)
            lip = item["path"][:-4] + ".lip"
            companions = item["lipCompanions"]
            assert [c["path"] for c in companions] == ([lip] if lip in originals else []), label
            if source.is_file():
                assert all(c["provenance"] == str(source) for c in companions)
        files = {f.relative_to(dest).as_posix(): f.read_bytes() for f in dest.rglob("*") if f.is_file()}
        if state == "resolved":
            path = expected[0] + ".ogg"
            assert files == {path: b"keep" if collision else originals[path]}, label
            assert [e["success"] for e in payload["exports"]] == [not collision]
        else:
            assert not files and not payload["exports"], label
        return candidates

    for name, source, key in [("fo3", fo3, FO3), ("nv", nv, NV)]:
        check(name, source, key, [key], provenance=str(source))
        paths = [path for path in originals if path.startswith(key if source == fo3 else (NV, JULIE, OTHER))]
        dest = out / (name + "-assets")
        run(dest.name, 0, "assets", "export", source, "-o", dest,
            *(arg for path in paths for arg in ("--path", path)))
        assert {p.relative_to(dest).as_posix(): p.read_bytes() for p in dest.rglob("*") if p.is_file()} == {
            path: originals[path] for path in paths}
    check("missing", nv, NV, [], response=254)
    check("wrong-plugin", nv, NV, [], plugin="Fallout3.esm")
    check("wrong-layer", nv, NV, [], provenance=str(fo3))
    check("both", nv, JULIE, [JULIE, OTHER])
    check("collision", nv, NV, [NV], collision=True)

    # Reopen the same loose folder after moving the first recording away.
    # Its remaining LIP must not attach to the second recording with the same INFO.
    loose = out / "nv-assets"
    check("loose-both", loose, JULIE, [JULIE, OTHER])
    (loose / (JULIE + ".ogg")).rename(out / "first.ogg")
    second = check("second", loose, JULIE, [OTHER])[0]
    check("stale-bsa", loose, JULIE, [], provenance=str(nv))
    check("loose-layer", loose, JULIE, [OTHER], provenance=second["provenance"])
    (loose / (OTHER + ".ogg")).rename(out / "second.ogg")
    check("lip-only", loose, JULIE, [])
    (out / "first.ogg").rename(loose / (JULIE + ".ogg"))
    check("first", loose, JULIE, [JULIE])
    (out / "second.ogg").rename(loose / (OTHER + ".ogg"))
    print("Passed original voice checks including four Ogg and three LIP files.")


if __name__ == "__main__":
    main()
