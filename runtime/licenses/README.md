# Runtime voice: licences and sources

These files ship in `GameData/Lonapse/PluginData/Runtime/LICENSES`. They cover the programs and voices in
`PluginData/Runtime`, which Lonapse starts as a separate program. Lonapse itself is MIT (code) and CC BY 4.0
(sounds and phrase text), see `LICENSING.md` in the Lonapse folder.

| Part | Files in Runtime | License | Text here |
|---|---|---|---|
| Piper 1.2.0 | `piper.exe`, `piper` | MIT | `piper-LICENSE.md` |
| piper-phonemize | `piper_phonemize.dll`, `libpiper_phonemize.so.1` | MIT | `piper-phonemize-LICENSE.md` |
| ONNX Runtime 1.14.1 | `onnxruntime*.dll`, `libonnxruntime.so.1.14.1` | MIT | `onnxruntime-LICENSE.txt`, `onnxruntime-ThirdPartyNotices.txt` |
| espeak-ng 1.52 | `espeak-ng.dll`, `libespeak-ng.so.1`, `espeak-ng-data/` | GPL-3.0-or-later, some parts Apache-2.0, BSD-2-Clause and the Unicode licence | `espeak-ng-COPYING*.txt` |
| Voices Noiro, Seratna and Lortnoc | `voices/lonapse-*-medium.onnx(.json)` | CC BY 4.0, credit "Lonapse by D3rpyy" | `LICENSE-CC-BY-4.0.txt` in the Lonapse folder |
| What those voices were made from | not in the files themselves | CC0, Apache-2.0, Unlicense | `CC0-1.0.txt`, `Apache-2.0.txt`, `Unlicense.txt`, the three `MODEL_CARD.md` files |

The two voices of English mode are not here. They are a separate mod, Lonapse - English Voices
(https://github.com/D3rpyy/KSP-Lonapse-EnglishVoices), with their own licence files.

## Where the files come from

- The program files are unchanged from the Piper release
  [2023.11.14-2](https://github.com/rhasspy/piper/releases/tag/2023.11.14-2) (`piper_windows_amd64.zip`,
  `piper_linux_x86_64.tar.gz`). Files Lonapse does not need are left out (`libtashkeel_model.ort`, `pkgconfig`,
  the `espeak-ng` and `piper_phonemize` command line tools). On Linux the libraries are stored under the name the
  program loads, without the symlinks of the release.
- `espeak-ng-data` ships once, in `Runtime/espeak-ng-data`, for both programs. It holds only the files Spanish and
  English need (`phontab`, `phonindex`, `phondata`, `intonations`, `es_dict`, `en_dict` and the language files
  `es`, `es-419`, `en` and `en-US`). These files are unchanged and the same in the Windows and the Linux release.
  The dictionaries of the other languages are left out.
- The voices are trained for Lonapse on loñapsE, starting from the Piper checkpoint of `es_ES-davefx-medium` (dataset CC0).
  The training lines were spoken by Qwen3-TTS (Apache-2.0), and by Piper voices I trained earlier on its lines. Seed-VC
  then gave them the sound of the voices
  Lonapse used before: `es_ES-davefx-medium` (CC0) for Noiro, `es_MX-claude-high` (Apache-2.0) for Seratna and
  `es_MX-ald-medium` (Unlicense) for Lortnoc.
- The weights are quantized to int8 with ONNX Runtime `quantize_dynamic` (QUInt8), and the decoder is kept at float32. The
  script is `audio/quantize_runtime_voices.py` in the Lonapse repo.

## Source code

- Piper: https://github.com/rhasspy/piper/tree/2023.11.14-2
- piper-phonemize: https://github.com/rhasspy/piper-phonemize/tree/fccd4f335aa68ac0b72600822f34d84363daa2bf
- espeak-ng (the rhasspy fork that piper-phonemize builds):
  https://github.com/rhasspy/espeak-ng/tree/0f65aa301e0d6bae5e172cc74197d32a6182200f
- ONNX Runtime: https://github.com/microsoft/onnxruntime/tree/v1.14.1

The Piper release does not record the exact espeak-ng and piper-phonemize commits. Its build fetched the `master`
branch of both. The commits above are the last ones on `master` before the Piper release was built
(14 November 2023).
