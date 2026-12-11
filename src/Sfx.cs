using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace Dailybolt
{
    // Console-style square-wave beeps, built in memory the first time each one plays.
    // Only heard when "Sound effects" is on in Settings.
    static class Sfx
    {
        public static readonly int[] Tick = { 784, 988, 1319 };
        public static readonly int[] Combo = { 784, 988, 1319, 1568 };
        public static readonly int[] Undo = { 330, 220 };
        public static readonly int[] Confirm = { 523, 784 };
        public static readonly int[] Move = { 880 };
        public static readonly int[] Coin = { 1319, 1760 };
        public static readonly int[] Fanfare = { 523, 659, 784, 1047, 784, 1047 };

        static readonly Dictionary<int[], SoundPlayer> players = new Dictionary<int[], SoundPlayer>();
        internal static bool Enabled;

        public static void Play(int[] notes)
        {
            if (!Enabled) return;
            try
            {
                SoundPlayer p;
                if (!players.TryGetValue(notes, out p))
                {
                    p = new SoundPlayer(Wave(notes, notes.Length > 4 ? 0.09 : notes.Length == 1 ? 0.035 : 0.06));
                    p.Load();
                    players[notes] = p;
                }
                p.Play();
            }
            catch (Exception) { } // no audio device: stay quiet
        }

        // 16-bit mono PCM, each note a square wave with a quick exponential fade.
        static Stream Wave(int[] notes, double len)
        {
            const int rate = 22050;
            int per = (int)(rate * len), n = per * notes.Length;
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(0x46464952); w.Write(36 + n * 2); w.Write(0x45564157);
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(n * 2);
            for (int k = 0; k < notes.Length; k++)
            {
                double period = (double)rate / notes[k];
                for (int i = 0; i < per; i++)
                {
                    double env = 0.16 * Math.Exp(-5.0 * i / per);
                    w.Write((short)((i % period) < period / 2 ? env * 32767 : -env * 32767));
                }
            }
            w.Flush();
            ms.Position = 0;
            return ms;
        }
    }
}
