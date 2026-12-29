#!/usr/bin/env bash
# Runtime voice: puts together everything that ships in GameData/Lonapse/PluginData/Runtime, in
# audio/build/runtime/Runtime/. package.sh zips that folder and build.sh installs it.
#   windows/  Piper 1.2.0 for Windows (release 2023.11.14-2), unchanged, without the files Lonapse does not need
#   linux/    the same for Linux x86-64. The libraries are stored under the name piper loads, without symlinks.
#   espeak-ng-data/  one copy for both, only what Spanish and English need (ESPEAK_KEEP). These files are the same
#             in the Windows and the Linux release, the script checks that.
#   voices/   the three loñapsE voices with int8 weights and a float32 decoder (audio/quantize_runtime_voices.py)
#   LICENSES/ runtime/licenses from the repo
# The two voices of English mode are made the same way but go to audio/build/runtime/LonapseEnglishVoices, laid out
# as GameData/LonapseEnglishVoices of the separate mod Lonapse - English Voices (PluginData/voices, LICENSES from
# runtime/licenses-english). pack_english.sh zips it, build.sh installs it.
# macOS: the Piper release for macOS has no .dylib files and cannot start, so there is no macos/ folder. Lonapse
# then plays the recorded lines only.
# Every download and every shipped voice is checked against a pinned sha256.
# Usage: ./fetch_runtime.sh [--python <python with runtime/requirements.txt>]
#   The python is only needed when a voice in audio/build/runtime_voices is missing or differs and has to be made again
#   from the original in audio/voices. The English originals are downloaded from Hugging Face (pinned sha256) when missing.
#   The loñapsE voices are trained for Lonapse (audio/CREDITS.md). They are not in git and come from OWN_URL when missing.
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$REPO"
PY=""
while [[ $# -gt 0 ]]; do
  case "$1" in
    --python) PY="${2:?--python needs a path}"; shift 2 ;;
    -h|--help) sed -n '2,15p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

DL="$REPO/audio/build/runtime_download"
OUT="$REPO/audio/build/runtime/Runtime"
EN_OUT="$REPO/audio/build/runtime/LonapseEnglishVoices"
VOICES="$REPO/audio/build/runtime_voices"
PIPER="https://github.com/rhasspy/piper/releases/download/2023.11.14-2"

# name|url|sha256
DOWNLOADS=(
  "piper_windows_amd64.zip|$PIPER/piper_windows_amd64.zip|f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea"
  "piper_linux_x86_64.tar.gz|$PIPER/piper_linux_x86_64.tar.gz|a50cb45f355b7af1f6d758c1b360717877ba0a398cc8cbe6d2a7a3a26e225992"
)
# the voices as they ship (README, Runtime voice files)
declare -A VOICE_SHA=(
  [lonapse-noiro-medium]=7c09b1706c05b734f654c1e3d6a1d405b047d7f696e73c950b2e9fedcd276ec6
  [lonapse-seratna-medium]=d7580ab656a538b84ebdaaadf0d76feab4e4392a762e8cb49b128959285facd3
  [lonapse-lortnoc-medium]=b32d625d73e19453a6ae28279716d6389d6e71d3f9dc5d129e36ac02bb977b13
  [en_US-libritts-high]=353d587a9caf9e81d71c278e651113928fb362ba82ad3bb3ff4883111732c3bb
  [en_US-ljspeech-high]=8e282de7b60f26bc5224ff0b4d6e25332e49af33f4da3563547a38ee24c17319
)

# the .onnx.json of each voice as it ships
declare -A JSON_SHA=(
  [lonapse-noiro-medium]=11352616c3837c610d257f2676889d654da41ed204fbfa8a1419b9e7a404b450
  [lonapse-seratna-medium]=030bd96ecf13b90167a49137855f9503f625477f6c6769a4b3a89bcfe797aa3d
  [lonapse-lortnoc-medium]=06927f483e2edfe04302cb60fbb2c03817091aa5e7704818e0973ab87352c283
  [en_US-libritts-high]=2efdc6d7f954588b8180132cbd9b8001933fdd00932c92bc92fd0d2028a9eb3d
  [en_US-ljspeech-high]=7e1f4634af596d83cca997fb7a931ba80b70f8a316a2655ee69c55365e0ace14
)
# The finished loñapsE voices, for a computer that does not have them, like the release workflow. The address holds the exact
# commit of the page. New voices need the new commit here and their new sha256 above.
OWN_URL="https://huggingface.co/D3rpyy/lonapse-voices/resolve/bba68c3a5adc79c74d673e20f25b8540a3d46a18"
OWN=(lonapse-noiro-medium lonapse-seratna-medium lonapse-lortnoc-medium)
# the original English voices (audio/CREDITS.md), only downloaded when the runtime voices have to be made
HF_EN="https://huggingface.co/rhasspy/piper-voices/resolve/v1.0.0/en"
ORIGINALS=(
  "en_US-libritts-high|$HF_EN/en_US/libritts/high|9127a559e11603f10b366d1a20ac7426826081dbc521de4c2420c57728d73f0f"
  "en_US-ljspeech-high|$HF_EN/en_US/ljspeech/high|5d4f08ba6a2a48c44592eed3ce56bf85e9de3dd4e20df90541ae68a8310c029a"
)

sha() { sha256sum "$1" | cut -d' ' -f1; }

fetch() { # name url sha dir
  local name="$1" url="$2" want="$3" dir="$4"
  mkdir -p "$dir"
  if [[ ! -f "$dir/$name" ]] || [[ -n "$want" && "$(sha "$dir/$name")" != "$want" ]]; then
    echo "Downloading $name"
    curl -sSfL "$url" -o "$dir/$name.part"
    mv -f "$dir/$name.part" "$dir/$name"
  fi
  local got; got="$(sha "$dir/$name")"
  if [[ -n "$want" && "$got" != "$want" ]]; then
    echo "ERROR: $name has sha256 $got, expected $want" >&2; exit 1
  fi
  [[ -n "$want" ]] && echo "Checked: $name" || echo "Downloaded: $name (sha256 $got, not pinned)"
}

for d in "${DOWNLOADS[@]}"; do IFS='|' read -r n u s <<<"$d"; fetch "$n" "$u" "$s" "$DL"; done

# ---- programs ----
case "$OUT" in */audio/build/runtime/Runtime) ;; *) echo "ERROR: output path sanity check failed" >&2; exit 1 ;; esac
case "$EN_OUT" in */audio/build/runtime/LonapseEnglishVoices) ;; *) echo "ERROR: English output path sanity check failed" >&2; exit 1 ;; esac
rm -rf "$OUT" "$EN_OUT"
mkdir -p "$OUT/windows" "$OUT/linux" "$OUT/voices" "$OUT/LICENSES" "$EN_OUT/PluginData/voices" "$EN_OUT/LICENSES"
TMP="$(mktemp -d "$REPO/audio/build/runtime_unpack.XXXXXX")"
trap 'rm -rf "$TMP"' EXIT

mkdir -p "$TMP/win" && unzip -q "$DL/piper_windows_amd64.zip" -d "$TMP/win"
for f in piper.exe piper_phonemize.dll espeak-ng.dll onnxruntime.dll onnxruntime_providers_shared.dll; do
  cp "$TMP/win/piper/$f" "$OUT/windows/"
done

mkdir -p "$TMP/linux" && tar -xzf "$DL/piper_linux_x86_64.tar.gz" -C "$TMP/linux"
L="$TMP/linux/piper"
cp "$L/piper" "$OUT/linux/piper"
# the names piper asks for (readelf NEEDED), copied from the real files behind the symlinks
cp -L "$L/libespeak-ng.so.1" "$OUT/linux/libespeak-ng.so.1"
cp -L "$L/libpiper_phonemize.so.1" "$OUT/linux/libpiper_phonemize.so.1"
cp -L "$L/libonnxruntime.so.1.14.1" "$OUT/linux/libonnxruntime.so.1.14.1"
chmod 755 "$OUT/linux/piper"

# ---- espeak-ng-data: one shared copy with only the languages of the voices ----
# The full folder is 19 MB per platform, about 9 MB in the zip each. The files below give the same audio as the full
# folder (checked with noise 0 on all five voices, Windows and Linux).
ESPEAK_KEEP=(phontab phonindex phondata intonations es_dict en_dict lang/roa/es lang/roa/es-419 lang/gmw/en lang/gmw/en-US)
mkdir -p "$OUT/espeak-ng-data"
for f in "${ESPEAK_KEEP[@]}"; do
  if ! cmp -s "$TMP/win/piper/espeak-ng-data/$f" "$L/espeak-ng-data/$f"; then
    echo "ERROR: espeak-ng-data/$f differs between the Windows and the Linux release" >&2; exit 1
  fi
  mkdir -p "$OUT/espeak-ng-data/$(dirname "$f")"
  cp "$TMP/win/piper/espeak-ng-data/$f" "$OUT/espeak-ng-data/$f"
done

# ---- voices ----
voice_ok() { # name
  [[ -f "$VOICES/$1.onnx" && -f "$VOICES/$1.onnx.json" ]] || return 1
  [[ "$(sha "$VOICES/$1.onnx")" == "${VOICE_SHA[$1]}" && "$(sha "$VOICES/$1.onnx.json")" == "${JSON_SHA[$1]}" ]]
}
todo=()
for v in "${!VOICE_SHA[@]}"; do
  voice_ok "$v" && continue
  if [[ " ${OWN[*]} " == *" $v "* && ! ( -n "$PY" && -f "$REPO/audio/voices/$v.onnx" ) ]]; then
    [[ -n "$OWN_URL" ]] || { echo "ERROR: $VOICES/$v.onnx(.json) is missing or differs, and OWN_URL is empty. Copy the voice there, or put its original in audio/voices and use --python" >&2; exit 1; }
    fetch "$v.onnx" "$OWN_URL/$v.onnx" "${VOICE_SHA[$v]}" "$VOICES"
    fetch "$v.onnx.json" "$OWN_URL/$v.onnx.json" "${JSON_SHA[$v]}" "$VOICES"
  else
    todo+=("$v")
  fi
done
if [[ ${#todo[@]} -gt 0 ]]; then
  [[ -n "$PY" ]] || { echo "ERROR: missing or different in $VOICES: ${todo[*]}. Make them with --python <python with onnx>" >&2; exit 1; }
  for o in "${ORIGINALS[@]}"; do
    IFS='|' read -r n u s <<<"$o"
    [[ " ${todo[*]} " == *" $n "* ]] || continue
    fetch "$n.onnx" "$u/$n.onnx" "$s" "$REPO/audio/voices"
    j="$REPO/audio/voices/$n.onnx.json"
    [[ -f "$j" ]] || fetch "$n.onnx.json" "$u/$n.onnx.json" "" "$REPO/audio/voices"
    if grep -q '"phoneme_type": "PhonemeType.ESPEAK"' "$j"; then
      sed -i 's/"phoneme_type": "PhonemeType.ESPEAK"/"phoneme_type": "espeak"/' "$j"
      [[ -z "$(tail -c1 "$j")" ]] || echo >> "$j"
    fi
    [[ "$(sha "$j")" == "${JSON_SHA[$n]}" ]] || { echo "ERROR: $j has sha256 $(sha "$j"), expected ${JSON_SHA[$n]}" >&2; exit 1; }
  done
  "$PY" -I "$REPO/audio/quantize_runtime_voices.py" --out "$VOICES" --only "${todo[@]}"
  for v in "${todo[@]}"; do voice_ok "$v" || { echo "ERROR: $v differs from the pinned sha256 (other onnx or onnxruntime version?)" >&2; exit 1; }; done
fi
# every voice must speak an espeak language that is kept
for v in "${!VOICE_SHA[@]}"; do
  lang="$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["espeak"]["voice"])' "$VOICES/$v.onnx.json")"
  if ! grep -qixE "language[[:space:]]+$lang([[:space:]].*)?" "$OUT"/espeak-ng-data/lang/*/*; then
    echo "ERROR: voice $v needs espeak language $lang, add it to ESPEAK_KEEP" >&2; exit 1
  fi
done
for v in "${!VOICE_SHA[@]}"; do
  case "$v" in
    en_*) cp "$VOICES/$v.onnx" "$VOICES/$v.onnx.json" "$EN_OUT/PluginData/voices/" ;;
    *) cp "$VOICES/$v.onnx" "$VOICES/$v.onnx.json" "$OUT/voices/" ;;
  esac
done
echo "Checked: the ${#VOICE_SHA[@]} voices"

# ---- licences ----
cp "$REPO"/runtime/licenses/* "$OUT/LICENSES/"
cp "$REPO"/runtime/licenses-english/* "$EN_OUT/LICENSES/"

echo
echo "sha256 of the shipped program files and voices (README, Runtime voice files):"
(cd "$OUT" && find windows linux voices -maxdepth 1 -type f ! -name '*.json' | sort | while read -r f; do
  echo "  $(sha "$f")  $f"; done)
(cd "$EN_OUT" && find PluginData/voices -maxdepth 1 -type f ! -name '*.json' | sort | while read -r f; do
  echo "  $(sha "$f")  $f"; done)
echo "Runtime voice ready: $OUT ($(du -sh "$OUT" | cut -f1))"
echo "English voices ready: $EN_OUT ($(du -sh "$EN_OUT" | cut -f1))"
