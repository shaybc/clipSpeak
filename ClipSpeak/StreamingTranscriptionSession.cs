// Serializes incremental recognition while microphone capture continues independently.
namespace ClipSpeak;

/// <summary>Publishes revisable previews and commits each non-overlapping audio chunk once.</summary>
internal sealed class StreamingTranscriptionSession
{
    private readonly TaskCompletionSource<byte[]> _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Supplies the final capture, including its last partial device buffer.</summary>
    public void Complete(byte[] audio) => _completed.TrySetResult(audio);

    /// <summary>Processes snapshots with one inference at a time; slower CPUs coalesce draft updates.</summary>
    public async Task<string> RunAsync(Func<int, byte[]> snapshot, Func<MemoryStream, CancellationToken, Task<string>> recognize,
        Action<DictationTranscriptUpdate> preview, Func<string, Task> commit, CancellationToken token)
    {
        var finalized = new List<string>();
        var consumed = 0;
        var lastPreviewLength = 0;
        var nextPreview = Environment.TickCount64 + 3000;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var complete = _completed.Task.IsCompletedSuccessfully;
            var audio = complete ? _completed.Task.Result.AsSpan(consumed).ToArray() : snapshot(consumed);
            var available = audio.Length;
            if ((available & 1) != 0) throw new InvalidOperationException("Streaming capture returned incomplete PCM samples.");
            if (complete && available == 0) return string.Join(" ", finalized);
            var boundary = AudioChunkPlanner.FindBoundary(audio, complete);
            if (boundary != 0)
            {
                using var chunk = new MemoryStream(audio, 0, boundary, writable: false);
                var text = (await recognize(chunk, token)).Trim();
                consumed += boundary;
                lastPreviewLength = 0;
                if (text.Length > 0)
                {
                    finalized.Add(text);
                    preview(new DictationTranscriptUpdate(string.Join(" ", finalized), ""));
                    await commit(text);
                }
                nextPreview = Environment.TickCount64 + 3000;
                continue;
            }
            if (available >= 3 * 32000 && available - lastPreviewLength >= 32000 && Environment.TickCount64 >= nextPreview)
            {
                using var draft = new MemoryStream(audio, writable: false);
                var text = await recognize(draft, token);
                preview(new DictationTranscriptUpdate(string.Join(" ", finalized), text));
                lastPreviewLength = available;
                nextPreview = Environment.TickCount64 + 3000;
            }
            await Task.Delay(100, token);
        }
    }
}
