using System;
using System.IO;
using System.Text;

namespace HorizonVR.Speech
{
    /// <summary>Minimal RIFF/WAV codec: 16-bit PCM out (for Whisper), 16-bit PCM or 32-bit float in (from Kokoro).</summary>
    public static class WavCodec
    {
        public static byte[] Encode(float[] samples, int sampleRate, int channels = 1)
        {
            using var ms = new MemoryStream(44 + samples.Length * 2);
            using var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + samples.Length * 2);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1); // PCM
            w.Write((short)channels);
            w.Write(sampleRate);
            w.Write(sampleRate * channels * 2);
            w.Write((short)(channels * 2));
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(samples.Length * 2);
            foreach (var s in samples) w.Write((short)(Math.Clamp(s, -1f, 1f) * short.MaxValue));
            return ms.ToArray();
        }

        public static float[] Decode(byte[] wav, out int sampleRate, out int channels)
        {
            if (wav == null || wav.Length < 44 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF")
                throw new FormatException("Not a WAV file");
            sampleRate = 0;
            channels = 0;
            int format = 0, bits = 0, pos = 12;
            while (pos + 8 <= wav.Length)
            {
                var id = Encoding.ASCII.GetString(wav, pos, 4);
                var size = BitConverter.ToInt32(wav, pos + 4);
                var body = pos + 8;
                if (id == "fmt ")
                {
                    format = BitConverter.ToInt16(wav, body);
                    channels = BitConverter.ToInt16(wav, body + 2);
                    sampleRate = BitConverter.ToInt32(wav, body + 4);
                    bits = BitConverter.ToInt16(wav, body + 14);
                }
                else if (id == "data")
                {
                    size = Math.Min(size, wav.Length - body);
                    return ReadSamples(wav, body, size, format, bits);
                }

                pos = body + size + (size & 1);
            }

            throw new FormatException("WAV has no data chunk");
        }

        static float[] ReadSamples(byte[] wav, int offset, int size, int format, int bits)
        {
            if (format == 1 && bits == 16)
            {
                var pcm = new float[size / 2];
                for (var i = 0; i < pcm.Length; i++) pcm[i] = BitConverter.ToInt16(wav, offset + i * 2) / 32768f;
                return pcm;
            }

            if (format == 3 && bits == 32)
            {
                var f = new float[size / 4];
                Buffer.BlockCopy(wav, offset, f, 0, f.Length * 4);
                return f;
            }

            throw new FormatException($"Unsupported WAV format {format}/{bits}-bit");
        }
    }
}
