#!/usr/bin/env python3
"""Renders the launch countdown for English mode: GameData/Lonapse/Sounds/countdown/<key>_en.ogg.

The loñapsE countdown (<key>_m.ogg) comes from build_lonapse.py. English mode speaks the english column of the same
twelve countdown rows in Crew/launch.tsv, with the English Mission Control voice (en_US-libritts-high, speaker 400)
and the countdown delivery of build_lonapse.py: low Piper noise, the countdown tempo, the same shaping and encoding.
The clips are committed, like the loñapsE ones, so a build needs no Piper.

Needs: the build Piper (audio/.venv with piper-tts) and the original voice in audio/voices (fetch_runtime.sh
downloads it). Usage: python3 -I audio/build_countdown_en.py [--piper-python audio/.venv/bin/python]
"""
import argparse
import array
import csv
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_lonapse as bl  # noqa: E402

REPO = HERE.parent
TABLE = REPO / "GameData" / "Lonapse" / "Phrases" / "Crew" / "launch.tsv"
OUT = REPO / "GameData" / "Lonapse" / "Sounds" / "countdown"
VOICE = "en_US-libritts-high"
SPEAKER = 400
# the English Mission Control pitch in RuntimeDelivery.AllEnglish, plus the countdown band (no lift)
PITCH_ST = 4.0 + bl.BAND_DELIVERY["countdown"]["pitch_st"]
TEMPO = bl.BAND_DELIVERY["countdown"]["tempo"]
KEYS = ["countdown_%02d" % i for i in range(1, 11)] + ["countdown_liftoff", "countdown_abort"]
# a number has a 1 s slot (LaunchCountdown.step in C#)
SLOT_S = 1.0


def countdown_rows():
    with TABLE.open(encoding="utf-8", newline="") as f:
        rows = {r["id"]: r for r in csv.DictReader((l for l in f if not l.startswith("#")), delimiter="\t")}
    missing = [k for k in KEYS if k not in rows or not rows[k]["english"].strip()]
    if missing:
        sys.exit("ERROR: no english text for " + ", ".join(missing) + " in " + str(TABLE))
    return [(k, rows[k]["english"].strip()) for k in KEYS]


def speech(piper_py, text):
    """Piper at the countdown delivery, shifted into the Kerbal register, as 44.1 kHz float samples. The same chain
    as build_lonapse.piper_speech, with a speaker id."""
    ratio = 2.0 ** (PITCH_ST / 12.0)
    cmd = [str(piper_py), "-m", "piper", "-m", str(bl.VOICES_DIR / (VOICE + ".onnx")), "--output-raw",
           "-s", str(SPEAKER), "--length-scale", "%.4f" % (ratio / TEMPO), "--sentence-silence", "0.12",
           "--noise-scale", "%.2f" % bl.COUNTDOWN_NOISE_SCALE, "--noise-w-scale", "%.2f" % bl.COUNTDOWN_NOISE_W]
    raw = bl.run(cmd, text.encode("utf-8")).stdout
    if len(raw) < bl.PIPER_SR // 10 * 2:
        sys.exit("ERROR: Piper returned %d bytes for '%s'" % (len(raw), text))
    af = ("asetrate=%d,aresample=%d,"
          "silenceremove=start_periods=1:start_threshold=-50dB:stop_periods=-1:stop_threshold=-50dB"
          % (int(round(bl.PIPER_SR * ratio)), bl.SR))
    out = bl.run(["ffmpeg", "-hide_banner", "-nostdin", "-loglevel", "error",
                  "-f", "s16le", "-ar", str(bl.PIPER_SR), "-ac", "1", "-i", "pipe:0", "-vn",
                  "-af", af, "-ac", "1", "-ar", str(bl.SR), "-f", "f32le", "-acodec", "pcm_f32le", "pipe:1"], raw).stdout
    a = array.array("f")
    a.frombytes(out[: len(out) // 4 * 4])
    if sys.byteorder != "little":
        a.byteswap()
    return a


def main():
    ap = argparse.ArgumentParser(description="Render the English launch countdown clips.")
    ap.add_argument("--piper-python", type=Path, default=bl.DEFAULT_PIPER_PY)
    args = ap.parse_args()
    if not (bl.VOICES_DIR / (VOICE + ".onnx")).is_file():
        sys.exit("ERROR: missing %s, run ./fetch_runtime.sh --python <python> first" % (bl.VOICES_DIR / (VOICE + ".onnx")))
    for key, text in countdown_rows():
        x = bl.shape(list(speech(args.piper_python, text)))
        secs = len(x) / float(bl.SR)
        path = OUT / (key + "_en.ogg")
        bl.encode_ogg(x, path)
        # the liftoff and abort lines have no next number to cut them
        note = "" if secs <= SLOT_S or not key[-1].isdigit() else "  WARNING: longer than its 1 s slot"
        print("%s  %-18s %.2f s%s" % (path.relative_to(REPO), '"%s"' % text, secs, note))


if __name__ == "__main__":
    main()
