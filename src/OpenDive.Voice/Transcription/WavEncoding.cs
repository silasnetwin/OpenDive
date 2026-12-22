using System.Text;

namespace OpenDive.Voice.Transcription;

/// <summary>Writes a 16 kHz mono 16-bit PCM WAV stream for local recognizers.</summary>
public static class WavEncoding
{
    public static MemoryStream ToWavStream(ReadOnlySpan<float> samples, int sampleRate = 16000)
    {
        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        }

        var dataLength = samples.Length * 2;
        var stream = new MemoryStream(44 + dataLength);
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + dataLength);
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(dataLength);
            foreach (var sample in samples)
            {
                writer.Write((short)Math.Clamp(sample * 32767f, short.MinValue, short.MaxValue));
            }
        }

        stream.Position = 0;
        return stream;
    }
}
