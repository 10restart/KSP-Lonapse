# Lonapse - English Voices: licences and sources

These files ship in `GameData/LonapseEnglishVoices/LICENSES`. They cover the two voice models in
`GameData/LonapseEnglishVoices/PluginData/voices`, which Lonapse uses for its English mode.

| Voice | Files | Used for | Licence | Text here |
|---|---|---|---|---|
| `en_US-libritts-high` | `en_US-libritts-high.onnx(.json)` | male crew (speaker 410), Mission Control (speaker 400) | CC BY 4.0 | `CC-BY-4.0.txt`, `en_US-libritts-high-MODEL_CARD.md` |
| `en_US-ljspeech-high` | `en_US-ljspeech-high.onnx(.json)` | female crew | public domain | `en_US-ljspeech-high-MODEL_CARD.md` |

## Where the files come from

The voices come from [rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices) v1.0.0. They are changed:
the weights are quantized to int8 with ONNX Runtime `quantize_dynamic` (QUInt8), and the decoder is kept at float32.
The script is `audio/quantize_runtime_voices.py` in the Lonapse repo (https://github.com/D3rpyy/KSP-Lonapse), and
`fetch_runtime.sh` there pins the sha256 of every original and every shipped file. The `.onnx.json` files are
unchanged. The model cards state the licence of the training dataset and no separate licence for the weights.

## Credit

`en_US-libritts-high` is trained on LibriTTS: Heiga Zen, Viet Dang, Rob Clark, Yu Zhang, Ron J. Weiss, Ye Jia,
Zhifeng Chen and Yonghui Wu, "LibriTTS: A Corpus Derived from LibriSpeech for Text-to-Speech", Interspeech 2019,
https://www.openslr.org/60/, CC BY 4.0. The model is by Michael Hansen (rhasspy/piper-voices).

`en_US-ljspeech-high` is trained on the LJ Speech Dataset by Keith Ito and Linda Johnson,
https://keithito.com/LJ-Speech-Dataset/, public domain.
