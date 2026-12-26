using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Meanwhile.Win
{
    /// Streams the synth to the default output. The device is closed while everything is off.
    class Speaker : IDisposable
    {
        const int Buffers = 4, Frames = 1024;
        public readonly Synth Synth = new Synth();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Action<int> failed;
        readonly Thread thread;
        volatile bool stop;

        public Speaker(Action<int> onFail)
        {
            failed = onFail;
            thread = new Thread(Run) { IsBackground = true, Name = "sound", Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        public void Wake() { wake.Set(); }

        void Run()
        {
            int lastError = 0;
            while (!stop)
            {
                if (Synth.Silent) { wake.WaitOne(); continue; }
                int error = 0;
                try { error = Play(); }
                catch (Exception) { error = -1; }
                if (error != 0)
                {
                    if (error != lastError) failed(error);
                    lastError = error;
                    wake.WaitOne(10000);
                }
                else lastError = 0;
            }
        }

        int Play()
        {
            var format = new WaveFormat { Tag = 1, Channels = 2, Rate = Synth.Rate, BytesPerSecond = Synth.Rate * 4, Align = 4, Bits = 16 };
            var done = new AutoResetEvent(false);
            IntPtr wave;
            int error = Native.waveOutOpen(out wave, -1, ref format, done.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);
            if (error != 0) return error;
            int head = Marshal.SizeOf(typeof(WaveHeader)), flags = Marshal.OffsetOf(typeof(WaveHeader), "Flags").ToInt32();
            var headers = new IntPtr[Buffers];
            var data = new IntPtr[Buffers];
            var samples = new short[Frames * 2];
            for (int i = 0; i < Buffers; i++)
            {
                data[i] = Marshal.AllocHGlobal(Frames * 4);
                headers[i] = Marshal.AllocHGlobal(head);
                Marshal.StructureToPtr(new WaveHeader { Data = data[i], Length = Frames * 4 }, headers[i], false);
                error = Native.waveOutPrepareHeader(wave, headers[i], head);
                Marshal.WriteInt32(headers[i], flags, Marshal.ReadInt32(headers[i], flags) | 1);
            }
            while (!stop && error == 0 && !Synth.Silent)
            {
                bool wrote = false;
                for (int i = 0; i < Buffers && error == 0; i++)
                {
                    int f = Marshal.ReadInt32(headers[i], flags);
                    if ((f & 1) == 0) continue;
                    Synth.Fill(samples);
                    Marshal.Copy(samples, 0, data[i], samples.Length);
                    Marshal.WriteInt32(headers[i], flags, f & ~1);
                    error = Native.waveOutWrite(wave, headers[i], head);
                    wrote = true;
                }
                if (!wrote && !done.WaitOne(3000)) error = -2;
            }
            Native.waveOutReset(wave);
            for (int i = 0; i < Buffers; i++)
            {
                Native.waveOutUnprepareHeader(wave, headers[i], head);
                Marshal.FreeHGlobal(headers[i]);
                Marshal.FreeHGlobal(data[i]);
            }
            Native.waveOutClose(wave);
            done.Close();
            return error;
        }

        public void Dispose()
        {
            stop = true;
            wake.Set();
            thread.Join(1500);
        }
    }
}
