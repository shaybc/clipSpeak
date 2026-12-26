# Bundled ivrit.ai Hebrew speech model

Copied unchanged from the local Signalbot repository (`signal_bot/speech/model`),
including its `parts.json` checksums. This is ivrit.ai's Hebrew fine-tune of
Whisper large-v3-turbo, quantized by Signalbot with whisper.cpp to q8_0.

- Original model: https://huggingface.co/ivrit-ai/whisper-large-v3-turbo-ggml
- Original revision: `2130c78e`, file `ggml-model.bin` (before quantization)
- Original SHA-256: `c8090411113357097bfafc2b8e228ec1639fa7f5fe4ecb5d054ac0ccef8641b1`
- Bundled q8_0 SHA-256: `123a936e686b06d45b52dc1790251a1418841352ca94079ae643d57893ffc9a6`
- Bundled size: 874,188,075 bytes, in ten parts below GitHub's 100 MB file limit.

`tools/prepare-ivrit-ai.ps1` checks and joins the parts into
`Whisper/ivrit-large-v3-turbo-q8_0.bin` before building/publishing. The joined file
is a generated build asset; the parts are stored in Git. The installer includes
the joined model, this notice, and `licenses/`, without duplicating the parts.
Installed ClipSpeak runs it through its existing CPU-only whisper.cpp bridge,
in memory, with language `he` and translation disabled. No download is needed.

The ivrit.ai model is Apache 2.0; the underlying OpenAI Whisper model is MIT.
Their license texts were copied from Signalbot into `licenses/`. The bundled
whisper.cpp runtime and its licenses remain in `Whisper/`.
