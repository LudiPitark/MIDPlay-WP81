using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage;

namespace MIDPlay.BackgroundAudio
{
    /// <summary>
    /// Demo-service tracks have no URL, so each gets a generated tune (8 kHz 16-bit mono WAV in
    /// LocalFolder), written in small chunks to stay inside the background task's memory cap.
    /// Same melody generator as the Android port.
    /// </summary>
    internal static class ToneSynth
    {
        private const int Rate = 8000;
        private static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16 };
        private static readonly short[] Sine = BuildSine();

        private static short[] BuildSine()
        {
            short[] s = new short[1024];
            for (int i = 0; i < s.Length; i++) s[i] = (short)(Math.Sin(2 * Math.PI * i / s.Length) * 32767);
            return s;
        }

        public static async Task<StorageFile> FileForAsync(string id, int seconds)
        {
            seconds = Math.Max(5, Math.Min(seconds, 600));
            StringBuilder safe = new StringBuilder();
            foreach (char c in id) safe.Append(char.IsLetterOrDigit(c) ? c : '_');
            string name = "tone_" + safe + "_" + seconds + ".wav";
            StorageFolder folder = ApplicationData.Current.LocalFolder;

            try
            {
                StorageFile existing = await folder.GetFileAsync(name);
                var props = await existing.GetBasicPropertiesAsync();
                if (props.Size > 44) return existing;
            }
            catch (FileNotFoundException)
            {
            }

            // keep only one generated file around
            foreach (StorageFile old in await folder.GetFilesAsync())
            {
                if (old.Name.StartsWith("tone_", StringComparison.Ordinal))
                {
                    try
                    {
                        await old.DeleteAsync();
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            StorageFile f = await folder.CreateFileAsync(name, CreationCollisionOption.ReplaceExisting);
            using (Stream s = await f.OpenStreamForWriteAsync())
            {
                Write(s, id.GetHashCode(), seconds);
            }
            return f;
        }

        private static void Write(Stream o, int seed, int seconds)
        {
            int samples = Rate * seconds;
            int dataLen = samples * 2;
            BinaryWriter w = new BinaryWriter(o);
            w.Write(Encoding.UTF8.GetBytes("RIFF"));
            w.Write(36 + dataLen);
            w.Write(Encoding.UTF8.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);      // PCM
            w.Write((short)1);      // mono
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(Encoding.UTF8.GetBytes("data"));
            w.Write(dataLen);

            Random rnd = new Random(seed);
            int root = 48 + rnd.Next(12);
            int noteLen = Rate * (2 + rnd.Next(3)) / 8;
            int[] motif = new int[8];
            for (int i = 0; i < motif.Length; i++) motif[i] = Scale[rnd.Next(Scale.Length)];

            byte[] buf = new byte[16384];
            int bi = 0;
            long phase = 0, phase2 = 0;
            int step = 0, step2 = 0;
            for (int s = 0; s < samples; s++)
            {
                int inNote = s % noteLen;
                if (inNote == 0)
                {
                    int bar = (s / noteLen) / motif.Length;
                    int note = root + motif[(s / noteLen) % motif.Length] + (bar % 4 == 3 ? 5 : 0);
                    step = FreqStep(note);
                    step2 = FreqStep(note - 12);
                }
                phase += step;
                phase2 += step2;
                int env = inNote < 200 ? inNote * 255 / 200 : Math.Max(0, 255 - (inNote - 200) * 255 / noteLen);
                int v = (Sine[(int)((phase >> 16) & 1023)] + Sine[(int)((phase2 >> 16) & 1023)] / 2) / 4;
                v = v * env / 255;
                int left = samples - s;
                if (left < Rate) v = v * left / Rate;
                buf[bi++] = (byte)v;
                buf[bi++] = (byte)(v >> 8);
                if (bi == buf.Length)
                {
                    w.Write(buf, 0, bi);
                    bi = 0;
                }
            }
            w.Write(buf, 0, bi);
            w.Flush();
        }

        private static int FreqStep(int midi)
        {
            double hz = 440.0 * Math.Pow(2, (midi - 69) / 12.0);
            return (int)(hz * 1024 * 65536 / Rate);
        }
    }
}
