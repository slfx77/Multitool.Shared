"""Inspect explicit matching LIP/audio inputs without inferring a playback clock.

Requires ffprobe and ffmpeg on PATH. Outputs hashes, bounded decoded PCM facts,
and per-channel LIP activity, never media bytes. Source archive identity can be
supplied separately; matching stems are a check, not proof of actor ownership.
"""

import argparse
import array
import hashlib
import json
import math
from pathlib import Path
import struct
import subprocess
import sys
import tempfile


def digest(path):
    """Hash an explicit file with bounded working memory."""
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def decode_lip(path):
    """Decode revision 1 byte zero-runs with exact size and finite row checks."""
    if not 12 <= path.stat().st_size <= 5 * 1024 * 1024:
        raise ValueError("LIP encoded size outside limits")
    data = path.read_bytes()
    revision, declared, flags = struct.unpack_from("<III", data)
    if (revision, flags) != (1, 1) or not 24 <= declared <= 64 * 1024 * 1024 + 16:
        raise ValueError("unsupported LIP header")
    expected, expanded, position = declared - 16, bytearray(), 12
    while position < len(data):
        if data[position]:
            end = data.find(b"\0", position)
            end = len(data) if end < 0 else end
            if len(expanded) + end - position > expected:
                raise ValueError("excess LIP literal bytes")
            expanded.extend(data[position:end])
            position = end
        else:
            if position + 3 > len(data):
                raise ValueError("truncated LIP zero run")
            count = struct.unpack_from("<H", data, position + 1)[0]
            if count == 0 or len(expanded) + count > expected:
                raise ValueError("invalid LIP zero run")
            expanded.extend(bytes(count))
            position += 3
    if len(expanded) != expected or len(expanded) < 8:
        raise ValueError("LIP expanded size mismatch")
    count, start = struct.unpack_from("<Ii", expanded)
    if len(expanded) != 8 + 132 * count:
        raise ValueError("LIP row shape mismatch")
    rows = list(struct.iter_unpack("<33f", expanded[8:]))
    if not all(math.isfinite(value) for row in rows for value in row):
        raise ValueError("nonfinite LIP sample")
    return rows, start, declared


def inspect_audio(path):
    """Decode at most 120 seconds/64 MiB and reject truncation instead of reporting it as complete."""
    if not 1 <= path.stat().st_size <= 32 * 1024 * 1024:
        raise ValueError("audio encoded size outside limits")
    probe = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a", "-show_streams",
                            "-show_format", "-of", "json", str(path)], capture_output=True, timeout=30, check=True)
    metadata = json.loads(probe.stdout)
    streams = metadata["streams"]
    if len(streams) != 1:
        raise ValueError("exactly one audio stream required")
    stream = streams[0]
    rate, channels = int(stream["sample_rate"]), int(stream["channels"])
    if not 1 <= channels <= 8 or not 1 <= rate <= 192000:
        raise ValueError("audio format exceeds limits")
    if float(metadata["format"]["duration"]) >= 120:
        raise ValueError("audio duration exceeds limit")
    with tempfile.TemporaryDirectory(prefix="multitool-lip-pair-") as directory:
        pcm = Path(directory) / "decoded.f32"
        subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", str(path), "-map", "0:a:0",
                        "-t", "120", "-fs", "67108864", "-f", "f32le", "-acodec", "pcm_f32le", str(pcm)],
                       capture_output=True, timeout=60, check=True)
        if pcm.stat().st_size >= 67108864 or pcm.stat().st_size % (4 * channels):
            raise ValueError("PCM output cap or alignment failure")
        values = array.array("f")
        values.frombytes(pcm.read_bytes())
        if sys.byteorder != "little":
            values.byteswap()
        if not all(map(math.isfinite, values)):
            raise ValueError("nonfinite decoded audio")
        frames = len(values) // channels
        if frames >= 120 * rate:
            raise ValueError("PCM duration cap reached")
        windows = []
        window_frames = max(1, rate // 100)
        for begin in range(0, frames, window_frames):
            chunk = values[begin * channels:min(frames, begin + window_frames) * channels]
            rms = math.sqrt(sum(value * value for value in chunk) / len(chunk))
            windows.append({"start": begin / rate, "rms": rms})
        return {"probe": metadata, "decodedFrames": frames, "sampleRate": rate, "channels": channels,
                "decodedSeconds": frames / rate, "pcmSha256": digest(pcm), "rms10ms": windows}


def main():
    """Validate explicit pairing and write diagnostic facts to a new report path."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--lip", type=Path, required=True)
    parser.add_argument("--audio", type=Path, required=True)
    parser.add_argument("--source-archive", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.lip.stem.casefold() != args.audio.stem.casefold() or args.lip.parent.resolve() != args.audio.parent.resolve():
        parser.error("pair must have the same stem and directory")
    if args.output.exists():
        parser.error("output already exists")
    rows, start, declared = decode_lip(args.lip)
    names = ("Aah BigAah BMP ChJSh DST Eee Eh FV I K N Oh OohQ R Th W "
             "BlinkLeft BlinkRight BrowDownLeft BrowDownRight BrowInLeft BrowInRight BrowUpLeft BrowUpRight "
             "LookDown LookLeft LookRight LookUp SquintLeft SquintRight HeadPitch HeadRoll HeadYaw").split()
    tracks = []
    for index, name in enumerate(names):
        values = [row[index] for row in rows]
        active = [frame for frame, value in enumerate(values) if abs(value) > .001]
        tracks.append({"index": index, "name": name, "min": min(values, default=0), "max": max(values, default=0),
                       "activeFirst": min(active, default=None), "activeLast": max(active, default=None),
                       "activeFrames": len(active)})
    report = {"lip": str(args.lip.resolve()), "lipSha256": digest(args.lip), "encodedBytes": args.lip.stat().st_size,
              "audio": str(args.audio.resolve()), "audioSha256": digest(args.audio),
              "frames": len(rows), "startingFrame": start, "declaredBytes": declared,
              "invalidPhonemeRows": [i for i, row in enumerate(rows) if any(not 0 <= x <= 1 for x in row[:16])],
              "tracks": tracks, "audioFacts": inspect_audio(args.audio),
              "clockInference": "none: audio duration and frame count do not establish origin"}
    if args.source_archive:
        report["archive"] = {"path": str(args.source_archive.resolve()), "sha256": digest(args.source_archive)}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("x", encoding="utf-8") as output:
        json.dump(report, output, indent=2)
        output.write("\n")
    print(json.dumps({"frames": len(rows), "start": start, "decodedSeconds": report["audioFacts"]["decodedSeconds"],
                      "invalidPhonemeRows": report["invalidPhonemeRows"], "output": str(args.output)}))


if __name__ == "__main__":
    main()
