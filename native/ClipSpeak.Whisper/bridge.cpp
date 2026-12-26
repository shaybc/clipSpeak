// Keeps whisper.cpp's version-specific parameter structs behind a small stable ABI.
#include "whisper.h"
#include <cstdio>
#include <exception>
#include <cstring>

using abort_callback = int (__cdecl *)();
static void quiet_log(ggml_log_level, const char *, void *) {}
static size_t read_model(void * context, void * data, size_t size) { return fread(data, 1, size, static_cast<FILE *>(context)); }
static bool model_eof(void * context) { return feof(static_cast<FILE *>(context)) != 0; }
static void close_model(void * context) { fclose(static_cast<FILE *>(context)); }
static bool should_abort(void * context) { return reinterpret_cast<abort_callback>(context)() != 0; }

extern "C" __declspec(dllexport) whisper_context * __cdecl clipspeak_whisper_create(const wchar_t * path) {
    try {
        whisper_log_set(quiet_log, nullptr);
        FILE * file = _wfopen(path, L"rb");
        if (!file) return nullptr;
        whisper_model_loader loader { file, read_model, model_eof, close_model };
        auto parameters = whisper_context_default_params();
        parameters.use_gpu = false;
        return whisper_init_with_params(&loader, parameters);
    } catch (...) { return nullptr; }
}

// Rejects unsupported language/model pairs before microphone capture begins.
extern "C" __declspec(dllexport) whisper_context * __cdecl clipspeak_whisper_create_for_language(const wchar_t * path, const char * language) {
    if (!language || (strcmp(language, "en") != 0 && strcmp(language, "he") != 0 && strcmp(language, "auto") != 0)) return nullptr;
    auto context = clipspeak_whisper_create(path);
    if (context && strcmp(language, "en") != 0 && !whisper_is_multilingual(context)) {
        whisper_free(context);
        return nullptr;
    }
    return context;
}

extern "C" __declspec(dllexport) int __cdecl clipspeak_whisper_transcribe_language(whisper_context * context, const float * samples, int count, int threads, abort_callback abort, const char * language) {
    try {
        if (!context || !language || (strcmp(language, "en") != 0 && strcmp(language, "he") != 0 && strcmp(language, "auto") != 0)) return -1;
        if (strcmp(language, "en") != 0 && !whisper_is_multilingual(context)) return -1;
        auto parameters = whisper_full_default_params(WHISPER_SAMPLING_GREEDY);
        parameters.n_threads = threads;
        parameters.language = language;
        parameters.translate = false;
        parameters.no_context = true;
        parameters.suppress_nst = true;
        parameters.print_realtime = false;
        parameters.print_progress = false;
        parameters.print_timestamps = false;
        parameters.print_special = false;
        parameters.abort_callback = should_abort;
        parameters.abort_callback_user_data = reinterpret_cast<void *>(abort);
        return whisper_full(context, parameters, samples, count);
    } catch (...) { return -1; }
}

// Keeps the original English ABI available to existing callers.
extern "C" __declspec(dllexport) int __cdecl clipspeak_whisper_transcribe(whisper_context * context, const float * samples, int count, int threads, abort_callback abort) {
    return clipspeak_whisper_transcribe_language(context, samples, count, threads, abort, "en");
}

extern "C" __declspec(dllexport) int __cdecl clipspeak_whisper_segments(whisper_context * context) { return whisper_full_n_segments(context); }
extern "C" __declspec(dllexport) const char * __cdecl clipspeak_whisper_text(whisper_context * context, int segment) { return whisper_full_get_segment_text(context, segment); }
extern "C" __declspec(dllexport) void __cdecl clipspeak_whisper_free(whisper_context * context) { whisper_free(context); }
