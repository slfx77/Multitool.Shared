"""Exercise one original English Skyrim response on the two published CLI targets.

Pass the original Voices BSA (LE), Voices_en0 BSA (SE), and a new private output
directory. The optional FFmpeg check decodes in memory. Never publish the output.
"""
import argparse
import json
import struct
import subprocess
from hashlib import sha256
from pathlib import Path

MEMBER = "sound/voice/skyrim.esm/malecommoneraccented/dgintimidatequest__0003ff66_1.fuz"
FUZ = {
    "LE": "704cdd1ce8c86e621d41772ba2cfda3019c620ec55177df52046c42360e471ba",
    "SE": "78575743f077761edaf9cb933b49f97443d7d68afeb0389366c7f0cd424a677e",
}
LIP = "49420e013ca9c56a43b0880892cc1e05ccd3b5e8a9f4ccabec73f36740a368fa"
TIMES = [0, 0.5, 1, 1.5, 2, 3, 4, 5]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("binary", "le", "se", "output"):
        parser.add_argument(arg, type=Path)
    parser.add_argument("--ffmpeg", help="Optional FFmpeg executable for the independent audio check")
    args = parser.parse_args()
    if not __debug__:
        parser.error("Run without -O to enable all assertions.")
    cli = args.binary.resolve(strict=True)
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)

    def run(label, *command):
        result = subprocess.run([cli, "dialogue", *command], capture_output=True, timeout=210)
        (out / (label + ".stderr")).write_bytes(result.stderr)
        (out / (label + ".json")).write_bytes(result.stdout)
        assert result.returncode == 0, (label, result.returncode, result.stderr[-400:])
        return json.loads(result.stdout)

    probes, recordings = [], []
    for edition, source in (("LE", args.le), ("SE", args.se)):
        source = source.resolve(strict=True)
        dest = out / edition
        data = run(edition, "audio", source, "--plugin", "Skyrim.esm", "--info", "0003FF66",
                   "--voice", "MaleCommonerAccented", "--response", "1", "--json", "-o", dest)
        assert data["state"] == "resolved" and data["originalInfoFormId"] == "0003FF66"
        assert data["plugin"] == "Skyrim.esm" and data["response"] == 1
        candidate, = data["candidates"]
        exported, = data["exports"]
        assert candidate["path"].lower() == MEMBER and candidate["provenance"] == str(source)
        assert exported["success"] and Path(exported["path"]) == dest / MEMBER
        buf = (dest / MEMBER).read_bytes()
        assert sha256(buf).hexdigest() == FUZ[edition], f"Unexpected {edition} response"
        header, version, n = struct.unpack_from("<4sII", buf)
        assert (header, version, n) == (b"FUZE", 1, 5140)
        lip, audio = buf[12:12+n], buf[12+n:]
        assert sha256(lip).hexdigest() == LIP and len(audio) == 20928 and audio.startswith(b"RIFF")
        lip_path = out / (edition + ".lip")
        lip_path.write_bytes(lip)

        # Use an explicit delay for the portable probe. The native actor run uses the game master.
        sample = run(edition + "-speak", "speak", lip_path, "--time", ",".join(map(str, TIMES)),
                     "--speech-delay", "0", "--policy", "exact-source")
        for key in ("path", "locator"):
            assert Path(sample["lip"].pop(key)) == lip_path
        assert sample["lip"]["sha256"] == LIP and sample["lip"]["rows"] == 136
        assert sample["lip"]["startingFrame"] == -4 and sample["schedule"]["keyframes"] == 138
        assert sample["policy"] == "ExactSource" and sample["speechDelay"]["seconds"] == 0
        assert [s["audioSeconds"] for s in sample["samples"]] == TIMES
        active = [sum(w != 0 for w in s["weights"]) for s in sample["samples"]]
        assert active == [0, 8, 10, 4, 1, 9, 5, 0], active
        probes.append(sample)
        print(edition, "normalized probe", sha256(json.dumps(sample, sort_keys=True).encode()).hexdigest())

        if args.ffmpeg:
            xwm = out / (edition + ".xwm")
            xwm.write_bytes(audio)
            decoded = subprocess.run([args.ffmpeg, "-v", "error", "-i", xwm, "-f", "s16le", "-"],
                                     check=True, capture_output=True, timeout=30)
            assert not decoded.stderr and len(decoded.stdout) == 364544
            recordings.append(decoded.stdout)

    assert probes[0] == probes[1], "The editions produced different schedules or poses"
    if args.ffmpeg:
        assert recordings[0] != recordings[1], "Expected distinct edition-specific audio"
    print("Both response identities, the common lip payload and eight exact-source samples passed.")


if __name__ == "__main__":
    main()
