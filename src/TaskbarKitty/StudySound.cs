using System;
using System.Runtime.InteropServices;

namespace TaskbarKitty
{
    /// <summary>Plays one of the <see cref="Ambience.Kinds"/> round and round, next to whatever else makes a sound.</summary>
    static class StudySound
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Format { public short Tag, Channels; public int Rate, Bytes; public short Block, Bits, More; }

        [StructLayout(LayoutKind.Sequential)]
        struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }

        const int LoopsOnce = 4 | 8;            // it begins and ends with this one piece
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr wave, int device, ref Format format, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr wave, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveOutPause(IntPtr wave);
        [DllImport("winmm.dll")] static extern int waveOutRestart(IntPtr wave);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr wave);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr wave);

        static IntPtr wave, header, data;
        static int kind, loudness;
        static bool paused;
        static readonly int Size = Marshal.SizeOf(typeof(Header));

        /// <summary>It is being heard, or would be if she weren't meowing.</summary>
        public static bool Playing { get { return wave != IntPtr.Zero; } }

        /// <summary>Call this all the time.</summary>
        /// <param name="wanted">0 for silence.</param>
        /// <param name="pause">She has something to say herself.</param>
        public static void Tick(int wanted, int loud, bool pause)
        {
            if (wanted != kind || wanted != 0 && loud != loudness)
            {
                Stop();
                kind = wanted; loudness = loud;             // a PC without speakers is only asked once
                if (wanted != 0) Start();
            }
            if (!Playing || pause == paused) return;
            paused = pause;
            if (pause) waveOutPause(wave); else waveOutRestart(wave);
        }

        static void Start()
        {
            var s = Ambience.Round(kind, loudness, out int rate);
            var format = new Format { Tag = 1, Channels = 1, Rate = rate, Bytes = rate * 2, Block = 2, Bits = 16 };
            if (waveOutOpen(out wave, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0) { wave = IntPtr.Zero; return; }
            data = Marshal.AllocHGlobal(s.Length * 2); Marshal.Copy(s, 0, data, s.Length);
            header = Marshal.AllocHGlobal(Size);
            Marshal.StructureToPtr(new Header { Data = data, Length = s.Length * 2 }, header, false);
            if (waveOutPrepareHeader(wave, header, Size) != 0) { Stop(); return; }
            var ready = (Header)Marshal.PtrToStructure(header, typeof(Header));
            ready.Flags |= LoopsOnce; ready.Loops = -1;
            Marshal.StructureToPtr(ready, header, false);
            if (waveOutWrite(wave, header, Size) != 0) Stop();
        }

        public static void Stop()
        {
            kind = 0; paused = false;
            if (wave == IntPtr.Zero) return;
            waveOutReset(wave); waveOutUnprepareHeader(wave, header, Size); waveOutClose(wave);
            Marshal.FreeHGlobal(header); Marshal.FreeHGlobal(data);
            wave = header = data = IntPtr.Zero;
        }
    }
}
