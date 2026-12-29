# Runtime voice files

To speak lines with live values (names, numbers, bodies), Lonapse ships a copy of the Piper text to speech program
in `GameData/Lonapse/PluginData/Runtime`. Lonapse starts it as a separate program and sends it text. It runs on your
own computer. Lonapse does not download anything.

| Part | Files | Version and source | License |
|---|---|---|---|
| Piper | `piper.exe`, `piper_phonemize.dll` | 1.2.0, release [2023.11.14-2](https://github.com/rhasspy/piper/releases/tag/2023.11.14-2) of [rhasspy/piper](https://github.com/rhasspy/piper) and [piper-phonemize](https://github.com/rhasspy/piper-phonemize) | MIT |
| espeak-ng | `espeak-ng.dll`, `espeak-ng-data/` (one copy for both platforms, only Spanish and English) | 1.52, the build in that Piper release, source at [espeak-ng](https://github.com/espeak-ng/espeak-ng) | GPL-3.0-or-later |
| ONNX Runtime | `onnxruntime.dll`, `onnxruntime_providers_shared.dll` | the build in that Piper release, [microsoft/onnxruntime](https://github.com/microsoft/onnxruntime) | MIT |
| Voices | `voices/*.onnx`, `voices/*.onnx.json` | Noiro, Seratna and Lortnoc, trained for Lonapse on loñapsE (how is in [audio/CREDITS.md](../audio/CREDITS.md)), also on [Hugging Face](https://huggingface.co/D3rpyy/lonapse-voices), with smaller weights (see below) | CC BY 4.0 |

The program files for Windows and Linux are unchanged from the official Piper release. On Linux the libraries are
stored under the name Piper loads, so there are no symlinks in the zip. You can check the files yourself, or look the
hashes up on [VirusTotal](https://www.virustotal.com):

| File | sha256 |
|---|---|
| `windows/piper.exe` | `96f3da3811151580073e40bb4dd20eb0fb8115f5f5f76e2fb54282b3edfa5c1f` |
| `windows/piper_phonemize.dll` | `4b5f344b2f31204a8a94a0bf485f93e4971671e81188a0d67f326e113bfb0b2e` |
| `windows/espeak-ng.dll` | `9588480f8197df62fd8461a8431f8eaec6e8e7749c5ffcbe7fee656fe40a2189` |
| `windows/onnxruntime.dll` | `a630f67f4a82b6689e4178bf81d362d945522dd907b2a92cb43cebf72c83a06f` |
| `windows/onnxruntime_providers_shared.dll` | `71705b9bd76baced583eb37fe5ec2101946b4de50f1e9bdb156109f7e8082980` |
| `linux/piper` | `12672a94ca6716e5a8f335cfa68bf43bd9a33284960e3f9d16b85090bf7aab6b` |
| `linux/libespeak-ng.so.1` | `a18ed1133dd1594f9d076ecdf8eec51c87d9138d879de0f1516417a2679d5ecf` |
| `linux/libpiper_phonemize.so.1` | `602f2c559fc279f8d90b873f78ffbf56c1a5304a64351279d4a8c0cb5eb21fbd` |
| `linux/libonnxruntime.so.1.14.1` | `9a6828636dd7bed5887e6ce898cac1010cbbd593e6931b63423d189d42165434` |
| `voices/lonapse-noiro-medium.onnx` | `7c09b1706c05b734f654c1e3d6a1d405b047d7f696e73c950b2e9fedcd276ec6` |
| `voices/lonapse-seratna-medium.onnx` | `d7580ab656a538b84ebdaaadf0d76feab4e4392a762e8cb49b128959285facd3` |
| `voices/lonapse-lortnoc-medium.onnx` | `b32d625d73e19453a6ae28279716d6389d6e71d3f9dc5d129e36ac02bb977b13` |

The two English voices are in [Lonapse - English Voices](https://github.com/D3rpyy/KSP-Lonapse-EnglishVoices), made the same way. Their hashes are in that repo's README.

There is no runtime voice on macOS. The macOS build of this Piper release is missing its libraries and cannot start.
There is no recorded-voice fallback on a Mac. I play KSP for Windows under Proton, so the Linux build is not tested
in the game.

The licence texts and the source links are in `PluginData/Runtime/LICENSES`. The source code of Piper,
piper-phonemize and espeak-ng is on GitHub at the commits listed in
[runtime/licenses](../runtime/licenses/README.md#source-code).
`./fetch_runtime.sh` in the repo downloads the Piper release, checks every file against these hashes and puts the
runtime folder together.

The voices are smaller than the originals (about 25 MB instead of 77 MB each). I quantized them with ONNX Runtime
`quantize_dynamic` (8 bit weights). The decoder, the last part of the model that makes the waveform, is left at
float32, because quantizing it too gave audible static in the pauses. `audio/quantize_runtime_voices.py` makes them, and gives the same hashes with
onnx 1.23.2 and onnxruntime 1.31.1.

`piper.exe` is not code signed, and a game that starts another program can look suspicious to a virus scanner. I
have not tested this with any antivirus program. If yours blocks it, compare the hashes above first. Spoken dialogue requires Piper; beeps and sound effects remain separate.

## Names from other languages

English, Russian Cyrillic and Chinese names are respelled for the Spanish voices, so they keep the same speaker and Kerbal
accent. For example, `Союз` is spoken from `Soyus`, `Химки` from `Jimki`, and `Гелиос` from `Guelios`. Subtitles keep
the original names. Russian sounds and stress are approximate, just as English names are.
Ship names have no word or character limit for speech.

Chinese names use bundled Mandarin readings for 44,349 characters, including simplified and traditional forms.
For example, `神舟` becomes `Chen Chou` and `天宫` becomes `Tien Gong`. No download or extra voice is needed while
playing. Mandarin tones are omitted, and characters with multiple pronunciations use the dictionary's preferred
reading, so some words and personal names will sound approximate. Other Chinese languages are read as Mandarin.
The data and its Unicode license are described in [docs/LICENSING.md](LICENSING.md).
