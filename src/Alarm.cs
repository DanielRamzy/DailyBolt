using System;
using System.IO;
using System.Media;
using System.Windows.Threading;

namespace Dailybolt
{
    // Synthesises a short bell chime in memory (no audio files shipped) and loops it.
    sealed class Alarm
    {
        const int SampleRate = 22050;

        SoundPlayer player;
        readonly DispatcherTimer autoStop = new DispatcherTimer();

        public Alarm()
        {
            autoStop.Tick += delegate { Stop(); };
        }

        public void PlayLooping(TimeSpan maxDuration)
        {
            try
            {
                Ensure().PlayLooping();
                autoStop.Stop();
                autoStop.Interval = maxDuration;
                autoStop.Start();
            }
            catch (InvalidOperationException) { }
            catch (IOException) { }
        }

        public void PlayOnce()
        {
            try
            {
                autoStop.Stop();
                Ensure().Play();
            }
            catch (InvalidOperationException) { }
            catch (IOException) { }
        }

        public void Stop()
        {
            autoStop.Stop();
            if (player != null) player.Stop();
        }

        SoundPlayer Ensure()
        {
            if (player == null)
            {
                player = new SoundPlayer(new MemoryStream(BuildChime()));
                player.Load();
            }
            return player;
        }

        // Rising three-note arpeggio with a soft bell timbre, then a pause before it repeats.
        static byte[] BuildChime()
        {
            double[] notes = { 880.0, 1108.73, 1318.51 };
            double[] starts = { 0.0, 0.14, 0.28 };
            const double length = 1.5, decay = 6.5, volume = 0.32;
            int n = (int)(SampleRate * length);
            var samples = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate, v = 0;
                for (int k = 0; k < notes.Length; k++)
                {
                    double nt = t - starts[k];
                    if (nt < 0) continue;
                    double env = Math.Exp(-nt * decay) * Math.Min(1, nt * 400); // tiny attack avoids clicks
                    double w = 2 * Math.PI * notes[k] * nt;
                    v += env * (Math.Sin(w) + 0.28 * Math.Sin(2 * w) + 0.08 * Math.Sin(3.01 * w));
                }
                double fadeOut = Math.Min(1, (length - t) * 20);
                samples[i] = (short)(Math.Max(-1, Math.Min(1, v * volume * fadeOut)) * short.MaxValue);
            }

            var ms = new MemoryStream(44 + n * 2);
            var w2 = new BinaryWriter(ms);
            w2.Write(0x46464952); // "RIFF"
            w2.Write(36 + n * 2);
            w2.Write(0x45564157); // "WAVE"
            w2.Write(0x20746d66); // "fmt "
            w2.Write(16);
            w2.Write((short)1);   // PCM
            w2.Write((short)1);   // mono
            w2.Write(SampleRate);
            w2.Write(SampleRate * 2);
            w2.Write((short)2);
            w2.Write((short)16);
            w2.Write(0x61746164); // "data"
            w2.Write(n * 2);
            foreach (var s in samples) w2.Write(s);
            w2.Flush();
            return ms.ToArray();
        }
    }
}
