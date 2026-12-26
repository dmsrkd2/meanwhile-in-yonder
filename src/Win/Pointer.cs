using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Meanwhile.Win
{
    /// Takes left clicks away from the desktop only while the pointer rests on snow or on a person.
    class Pointer : IDisposable
    {
        public const uint Moved = 0x8001, Clicked = 0x8002, Elsewhere = 0x8003;

        public struct Click { public bool Down; public Pt At; }

        readonly IntPtr target;
        readonly Native.HookProc proc;
        readonly Thread thread;
        readonly Queue<Click> clicks = new Queue<Click>();
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        ApplicationContext loop;
        volatile bool armed, holding, pending, listen;
        volatile int armedX, armedY, zoneTop = int.MaxValue;
        public int Error;

        public Pointer(IntPtr window)
        {
            target = window;
            proc = OnMouse;
            thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "pointer" };
            thread.Start();
            ready.WaitOne(3000);
        }

        public bool Holding { get { return holding; } }

        /// Tells the hook whether a click at this point belongs to the village.
        public void Arm(bool on, Pt at)
        {
            armedX = at.X;
            armedY = at.Y;
            armed = on;
        }

        /// Pointer moves above this row are not reported.
        public void Watch(int top) { zoneTop = top; }
        /// While on, every press that is not taken here is reported, but still goes where it was meant to go.
        public bool Listen { set { listen = value; } }
        public void Seen() { pending = false; }

        public bool Next(out Click click)
        {
            lock (clicks)
            {
                bool any = clicks.Count > 0;
                click = any ? clicks.Dequeue() : new Click();
                return any;
            }
        }

        void Run()
        {
            IntPtr hook = Native.SetWindowsHookExW(14, proc, Native.GetModuleHandleW(null), 0);
            if (hook == IntPtr.Zero) Error = Marshal.GetLastWin32Error();
            loop = new ApplicationContext();
            ready.Set();
            if (hook == IntPtr.Zero) return;
            Application.Run(loop);
            Native.UnhookWindowsHookEx(hook);
        }

        void Push(bool down, Pt at)
        {
            lock (clicks) clicks.Enqueue(new Click { Down = down, At = at });
            Native.PostMessageW(target, Clicked, IntPtr.Zero, IntPtr.Zero);
        }

        IntPtr OnMouse(int code, IntPtr wp, IntPtr lp)
        {
            if (code == 0)
            {
                int msg = wp.ToInt32();
                var at = new Pt(Marshal.ReadInt32(lp), Marshal.ReadInt32(lp, 4));
                if (msg == 0x200)
                {
                    if (!pending && (holding || armed || at.Y > zoneTop))
                    {
                        pending = true;
                        Native.PostMessageW(target, Moved, IntPtr.Zero, IntPtr.Zero);
                    }
                }
                else if (msg == 0x201 && armed && Math.Abs(at.X - armedX) < 16 && Math.Abs(at.Y - armedY) < 16)
                {
                    holding = true;
                    Push(true, at);
                    return new IntPtr(1);
                }
                else if (listen && (msg == 0x201 || msg == 0x204 || msg == 0x207)) Native.PostMessageW(target, Elsewhere, new IntPtr(at.X), new IntPtr(at.Y));
                else if (msg == 0x202 && holding)
                {
                    holding = false;
                    Push(false, at);
                    return new IntPtr(1);
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, wp, lp);
        }

        public void Dispose()
        {
            if (loop != null) loop.ExitThread();
            thread.Join(1000);
        }
    }
}
