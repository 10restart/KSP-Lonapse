#!/usr/bin/env python3
"""Builds the screams, gasps and whimpers of the crew: Sounds/screams/<kind>_<m|f>/screams_<kind>_<m|f>_000.ogg and up.

Piper reads a scream as a word, so these come from CC0 recordings in audio/sfx_sources/screams/ (see CREDITS.md).
The screams are all of men. A recorded woman sounded like a screech, so the women get the same recordings at a higher pitch.
Every scream gives nine versions for each. They get the Kerbal pitch here, like the Piper lines get it in the game. The pitch of
the kerbal and the radio sound come on top while it plays, so the clips themselves are dry.

Usage: python3 -I audio/build_screams.py [--out DIR]
Writes to audio/build/Sounds/screams by default. Needs an ffmpeg with the rubberband filter.
"""
import argparse
import math
import shutil
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))   # python3 -I does not put the script folder on the path
import build_clips as bc   # noqa: E402
import build_lonapse as bl   # noqa: E402

SR = bl.SR
SOURCES = HERE / "sfx_sources" / "screams"
# file, semitones up for the men and the women. Chosen by ear, the second recording is a lot lower than the first.
RECORDINGS = [("416536__tonsil5__male_scream_2.wav", {"m": 6.0, "f": 8.0}),
              ("345455__artmasterrich__male_fall_death_01.wav", {"m": 8.0, "f": 10.0})]
# All of them keep the length they have at 7 semitones, so a higher one does not get shorter.
LENGTH_ST = 7.0
# kind, file, parts in s (None is all of it), then semitones up and the length for the men and the women.
# The men have no recorded gasps, so they get the ones of the woman, lower. The gasp at 3.7 s is left out, it has a word in it.
SMALL = [("gasp", "346213__floydp__women-gasping.wav", [(0.38, 1.25), (2.41, 3.03), (6.16, 7.12), (8.03, 8.71)],
          {"m": (1.0, 1.0), "f": (3.0, 3.0)}),
         ("whimper", "318077__drkvixn91__whimper_gasp_1_male.wav", None, {"m": (3.0, 7.0)}),
         ("whimper", "318078__drkvixn91__whimper_gasp_1_female.wav", None, {"f": (3.0, 3.0)})]
# When each version plays is decided by ScreamRules in src/ScreamRules.cs.
KINDS = {"yelp": ["yelp"], "spin": ["shaky", "crack"], "fall": ["long", "falling_away", "rising"],
         "impact": ["original", "higher", "yelp_then_scream"]}


def rubberband(x, options):
    return bl.ffmpeg_f32(x, "rubberband=" + options)


def trim(x):
    """Cuts the quiet ends, 30 dB under the loudest 10 ms."""
    n = SR // 100
    lv = [math.sqrt(sum(v * v for v in x[i:i + n]) / n) for i in range(0, len(x) - n, n)]
    keep = [i for i, v in enumerate(lv) if v > max(lv) * 0.03]
    return x[keep[0] * n:(keep[-1] + 1) * n]


def bend(x, st):
    """Plays x with a moving pitch. st gives the semitones for 0..1 of the clip."""
    n, p, y = len(x), 0.0, []
    for i in range(2 * n):
        if p >= n - 1:
            break
        k = int(p)
        y.append(x[k] + (x[k + 1] - x[k]) * (p - k))
        p += 2 ** (st(min(1.0, i / n)) / 12)
    return y


def fade(x, seconds):
    n, y = min(len(x), int(seconds * SR)), list(x)
    for i in range(n):
        y[len(y) - n + i] *= math.cos(math.pi / 2 * i / n) ** 2
    return y


def shaky(x):
    s = len(x) / SR
    y = bend(x, lambda u: 0.8 * u * math.sin(2 * math.pi * 6.5 * u * s))
    return [v * (1 - 0.45 * i / len(y) * (0.5 + 0.5 * math.sin(2 * math.pi * 7 * i / SR))) for i, v in enumerate(y)]


def version(x, name):
    yelp = fade(x[:int(len(x) * 0.38)], 0.09)
    return {
        "original": lambda: x,
        "yelp": lambda: yelp,
        "long": lambda: rubberband(x, "tempo=0.65"),
        "falling_away": lambda: fade(bend(x, lambda u: -6 * u ** 1.5), 0.35),
        "rising": lambda: bend(x, lambda u: -2 + 5 * u),
        "shaky": lambda: shaky(x),
        "crack": lambda: bend(x, lambda u: 4.5 if 0.42 < u < 0.56 else -1.0 if u >= 0.56 else 0.0),
        "higher": lambda: rubberband(x, "pitch=%.5f:formant=preserved" % 2 ** (3 / 12)),
        "yelp_then_scream": lambda: yelp + [0.0] * int(0.12 * SR) + list(x),
    }[name]()


def render(job):
    x, pitch, length, name, path = job
    y = list(version(x, name))
    longer = length - pitch
    if longer:
        y = rubberband(y, "tempo=%.5f" % 2 ** (longer / 12))
    y = bl.ffmpeg_f32(y, "asetrate=%d,aresample=%d" % (round(SR * 2 ** (pitch / 12)), SR))
    y = bl.shape(y)
    bl.encode_ogg(y, path)
    return "%-52s %-17s %.2f s  %.1f dB" % (path.relative_to(path.parents[1]), name, len(y) / SR, bl.gated_rms_db(y))


def main():
    ap = argparse.ArgumentParser(description="Build the screams of the crew.")
    ap.add_argument("--out", type=Path, default=bc.SOUNDS / "screams", help="default audio/build/Sounds/screams")
    out = ap.parse_args().out
    jobs, count = [], {}
    for file, pitches in RECORDINGS:
        if not (SOURCES / file).is_file():
            bc.die("missing source %s" % (SOURCES / file))
        x = trim(list(bc.ffmpeg_raw(["-i", str(SOURCES / file)])))
        for gender, pitch in pitches.items():
            for kind, names in KINDS.items():
                for name in names:
                    folder = "%s_%s" % (kind, gender)
                    i = count[folder] = count.get(folder, -1) + 1
                    jobs.append((x, pitch, LENGTH_ST, name, (folder, "screams_%s_%03d.ogg" % (folder, i))))
    for kind, file, parts, pitches in SMALL:
        if not (SOURCES / file).is_file():
            bc.die("missing source %s" % (SOURCES / file))
        x = list(bc.ffmpeg_raw(["-i", str(SOURCES / file)]))
        for a, b in parts or [(0, len(x) / SR)]:
            for gender, (pitch, length) in pitches.items():
                folder = "%s_%s" % (kind, gender)
                i = count[folder] = count.get(folder, -1) + 1
                jobs.append((x[int(a * SR):int(b * SR)], pitch, length, "original", (folder, "screams_%s_%03d.ogg" % (folder, i))))
    # into a new folder first, so a failed build leaves the old clips alone
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = Path(tempfile.mkdtemp(prefix="screams.", dir=out.parent))
    try:
        with ThreadPoolExecutor(4) as pool:
            for line in pool.map(render, [(x, st, ln, n, tmp / p[0] / p[1]) for x, st, ln, n, p in jobs]):
                bc.log(line)
        if out.exists():
            shutil.rmtree(out)
        tmp.rename(out)
        out.chmod(0o755)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    bc.log("Built %d clips in %s" % (len(jobs), out))


if __name__ == "__main__":
    main()
