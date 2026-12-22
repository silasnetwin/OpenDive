using OpenDive.Core.Settings;
using OpenDive.Core.Voice;
using OpenDive.Platform;

namespace OpenDive.Voice.Transcription;

public static class TranscriberFactory
{
    public const string WhisperBackend = "Whisper";
    public const string SherpaBackend = "SherpaOnnx";

    /// <summary>
    /// Resolves relative model paths against the app's models directory and chooses
    /// the configured backend. Availability is reported by the transcriber itself.
    /// </summary>
    public static ISpeechTranscriber Create(VoiceSettings settings, AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(paths);
        if (string.Equals(settings.TranscriptionBackend, SherpaBackend, StringComparison.OrdinalIgnoreCase))
        {
            return new SherpaOnnxTranscriber(
                Resolve(paths.ModelsDirectory, settings.SherpaModelDirectory),
                settings.Threads);
        }

        return new WhisperTranscriber(
            Resolve(paths.ModelsDirectory, settings.WhisperModel),
            settings.WhisperLanguage,
            settings.Threads);
    }

    public static string Resolve(string modelsDirectory, string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return string.Empty;
        }

        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(modelsDirectory, configured);
    }
}
