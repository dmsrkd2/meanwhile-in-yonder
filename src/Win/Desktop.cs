using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Meanwhile.Core;

namespace Meanwhile.Win
{
    /// Where the 480x320 frame lands on the main monitor.
    class View
    {
        public int Width, Height, Scale, Left, Top;

        public static View Measure()
        {
            Rc work;
            int w = Native.GetSystemMetrics(0), h = Native.GetSystemMetrics(1);
            int bottom = Native.GetWorkArea(0x30, 0, out work, 0) && work.B > h / 2 && work.B <= h ? work.B : h;
            int s = Math.Max(1, (w + Painter.W - 1) / Painter.W);
            return new View { Width = w, Height = h, Scale = s, Left = (w - Painter.W * s) / 2, Top = bottom - Painter.H * s };
        }

        public bool Same(View o) { return o != null && o.Width == Width && o.Height == Height && o.Top == Top; }
        public double X(int px) { return (px - Left) / (double)Scale; }
        public double Y(int py) { return (py - Top) / (double)Scale; }
    }

    /// The window between the wallpaper and the desktop icons.
    class DesktopLayer : NativeWindow, IDisposable
    {
        const int Tile = 16;
        const long NoRedirection = 0x200000, Layered = 0x80000;
        const uint NoMoveSizeActivate = 0x13;

        public View View;
        public readonly bool Plain;
        public bool FullRedraw = true;
        readonly Action<string, object[]> log;
        readonly int[] shown = new int[Painter.W * Painter.H];
        readonly int[] frame;
        GCHandle pin;
        IntPtr parent, worker, icons;
        bool raised;
        readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        public DesktopLayer(int[] pixels, bool plain, Action<string, object[]> logger)
        {
            frame = pixels;
            Plain = plain;
            log = logger;
            pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            View = View.Measure();
        }

        public bool Attached { get { return Handle != IntPtr.Zero; } }

        bool Large(IntPtr h)
        {
            Rc r;
            return Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r) && r.R - r.L > View.Width / 2;
        }

        struct Layers { public IntPtr Progman, Host, Icons, Worker; public bool Raised; }

        Layers Find()
        {
            var f = new Layers { Progman = Native.FindWindowW("Progman", null) };
            f.Raised = f.Progman != IntPtr.Zero && (Native.GetLong(f.Progman, -20) & NoRedirection) != 0;
            IntPtr host = f.Progman != IntPtr.Zero && Native.FindWindowExW(f.Progman, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero ? f.Progman : IntPtr.Zero;
            IntPtr below = IntPtr.Zero, any = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr _)
            {
                if (Native.FindWindowExW(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { if (host == IntPtr.Zero) host = h; }
                else if (Native.ClassName(h) == "WorkerW" && Large(h))
                {
                    if (any == IntPtr.Zero) any = h;
                    if (host != IntPtr.Zero && below == IntPtr.Zero) below = h;
                }
                return true;
            }, IntPtr.Zero);
            f.Host = host;
            if (host != IntPtr.Zero) f.Icons = Native.FindWindowExW(host, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (f.Raised)
            {
                IntPtr child = IntPtr.Zero;
                do child = Native.FindWindowExW(f.Progman, child, "WorkerW", null);
                while (child != IntPtr.Zero && !Large(child));
                f.Worker = child;
            }
            else f.Worker = below != IntPtr.Zero ? below : any;
            return f;
        }

        /// Creates the window under the icons. False when Explorer is not ready.
        public bool Attach()
        {
            Detach();
            View = View.Measure();
            Layers f = Find();
            if (!Plain && f.Progman != IntPtr.Zero && f.Icons != IntPtr.Zero && f.Worker == IntPtr.Zero)
            {
                IntPtr done;
                for (int round = 0; round < 2 && f.Worker == IntPtr.Zero; round++)
                {
                    Native.SendMessageTimeoutW(f.Progman, 0x52C, new IntPtr(round == 0 ? 0xD : 0), new IntPtr(round == 0 ? 1 : 0), 0, 1000, out done);
                    for (int i = 0; i < 10 && f.Worker == IntPtr.Zero; i++) { Thread.Sleep(50); f = Find(); }
                }
            }
            string how;
            raised = f.Raised;
            worker = f.Worker;
            icons = f.Icons;
            if (Plain) { parent = IntPtr.Zero; how = "log.attach.window"; }
            else if (f.Icons == IntPtr.Zero) { log("log.attach.none", new object[0]); return false; }
            else if (raised) { parent = f.Progman; how = "log.attach.raised"; }
            else if (worker != IntPtr.Zero) { parent = worker; how = "log.attach.classic"; }
            else if (f.Host == f.Progman) { parent = f.Progman; raised = true; how = "log.attach.direct"; }
            else { log("log.attach.none", new object[0]); return false; }

            long ex = 0x08000080 | (parent != IntPtr.Zero && raised ? Layered : 0);
            CreateHandle(new CreateParams { Caption = "Meanwhile", Style = unchecked((int)0x80000000), ExStyle = (int)ex, Width = 10, Height = 10 });
            var origin = new Pt(0, 0);
            IntPtr after = new IntPtr(1);
            if (parent != IntPtr.Zero)
            {
                if (raised) Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);
                Native.SetLong(Handle, -16, 0x44000000);
                Native.SetParent(Handle, parent);
                Native.MapWindowPoints(IntPtr.Zero, parent, ref origin, 1);
                after = raised ? icons : IntPtr.Zero;
            }
            Native.SetWindowPos(Handle, after, origin.X, origin.Y, View.Width, View.Height, 0x70);
            if (parent != IntPtr.Zero && raised && worker != IntPtr.Zero) Native.SetWindowPos(worker, Handle, 0, 0, 0, 0, NoMoveSizeActivate);
            FullRedraw = true;
            log(how, new object[0]);
            log("log.screen", new object[] { View.Width, View.Height, View.Scale });
            return true;
        }

        /// Repairs the order under the icons. False when the window has to be attached again.
        public bool Healthy()
        {
            if (!Attached || !Native.IsWindow(Handle)) return false;
            if (parent == IntPtr.Zero) return true;
            if (Native.GetAncestor(Handle, 1) != parent) return false;
            if (!raised) return Native.IsWindowVisible(parent);
            if (!Native.IsWindow(icons)) return false;
            for (IntPtr h = icons; h != IntPtr.Zero; h = Native.GetWindow(h, 2))
            {
                if (h == Handle) return true;
                if (Native.ClassName(h) == "WorkerW" && Large(h)) break;
            }
            Native.SetWindowPos(Handle, icons, 0, 0, 0, 0, NoMoveSizeActivate);
            return true;
        }

        public void Detach()
        {
            if (Attached && Native.IsWindow(Handle)) DestroyHandle();
            else if (Attached) ReleaseHandle();
        }

        /// Uncovers the user's own wallpaper, which was never changed.
        public void Dispose()
        {
            Detach();
            if (parent != IntPtr.Zero)
            {
                Native.RedrawWindow(parent, IntPtr.Zero, IntPtr.Zero, 0x85);
                if (!raised) Native.RefreshWallpaper(0x14, 0, IntPtr.Zero, 1);
            }
            if (pin.IsAllocated) pin.Free();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x14) { m.Result = new IntPtr(1); return; }
            if (m.Msg == 0xF) FullRedraw = true;
            base.WndProc(ref m);
        }

        /// Is the point on bare desktop, with nothing else over it?
        public bool IsDesktop(Pt p)
        {
            IntPtr h = Native.WindowFromPoint(p);
            if (h == IntPtr.Zero) return false;
            IntPtr root = Native.GetAncestor(h, 2);
            if (root == Handle) return true;
            string name = Native.ClassName(root);
            return name == "Progman" || name == "WorkerW";
        }

        public static bool IsIcon(Pt p)
        {
            Accessibility.IAccessible acc;
            object child;
            try
            {
                if (Native.AccessibleObjectFromPoint(p, out acc, out child) != 0 || acc == null) return false;
                object role = acc.get_accRole(child ?? 0);
                Marshal.ReleaseComObject(acc);
                return role is int && (int)role == 34;
            }
            catch (Exception) { return false; }
        }

        /// Copies only the tiles that differ from what is on screen.
        public void Show()
        {
            IntPtr dc = Native.GetDC(Handle);
            if (dc == IntPtr.Zero) return;
            Native.SetStretchBltMode(dc, 3);
            if (FullRedraw)
            {
                Fill(dc, 0, View.Top, frame[0]);
                Fill(dc, View.Top + Painter.H * View.Scale, View.Height, frame[frame.Length - 1]);
                Blit(dc, 0, 0, Painter.W, Painter.H);
                Array.Copy(frame, shown, frame.Length);
                FullRedraw = false;
            }
            else
            {
                int first = Math.Max(0, -View.Top / View.Scale / Tile);
                for (int ty = first; ty < Painter.H / Tile; ty++)
                {
                    int from = -1;
                    for (int tx = 0; tx <= Painter.W / Tile; tx++)
                    {
                        bool dirty = tx < Painter.W / Tile && Differs(tx * Tile, ty * Tile);
                        if (dirty && from < 0) from = tx;
                        if (dirty || from < 0) continue;
                        Blit(dc, from * Tile, ty * Tile, (tx - from) * Tile, Tile);
                        from = -1;
                    }
                }
            }
            Native.ReleaseDC(Handle, dc);
        }

        bool Differs(int x, int y)
        {
            bool found = false;
            for (int j = 0; j < Tile; j++)
            {
                int at = (y + j) * Painter.W + x;
                for (int i = 0; i < Tile; i++)
                    if (frame[at + i] != shown[at + i])
                    {
                        found = true;
                        Array.Copy(frame, at + i, shown, at + i, Tile - i);
                        break;
                    }
            }
            return found;
        }

        void Fill(IntPtr dc, int top, int bottom, int color)
        {
            if (bottom <= top) return;
            var r = new Rc { L = 0, T = top, R = View.Width, B = bottom };
            IntPtr brush = Native.CreateSolidBrush((uint)((color & 255) << 16 | color & 0xff00 | (color >> 16) & 255));
            Native.FillRect(dc, ref r, brush);
            Native.DeleteObject(brush);
        }

        void Blit(IntPtr dc, int x, int y, int w, int h)
        {
            var info = new BitmapHeader { Size = 40, Width = Painter.W, Height = -h, Planes = 1, Bits = 32 };
            IntPtr rows = new IntPtr(pin.AddrOfPinnedObject().ToInt64() + (long)y * Painter.W * 4);
            Native.StretchDIBits(dc, View.Left + x * View.Scale, View.Top + y * View.Scale, w * View.Scale, h * View.Scale, x, 0, w, h, rows, ref info, 0, 0xCC0020);
        }

        /// True when some window hides the whole village.
        public bool Covered()
        {
            bool hidden = false;
            int bottom = Math.Min(View.Height, View.Top + Painter.H * View.Scale);
            Native.EnumWindows(delegate(IntPtr h, IntPtr _)
            {
                Rc r;
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || !Native.GetWindowRect(h, out r)) return true;
                if (r.L > 4 || r.T > 4 || r.R < View.Width - 4 || r.B < bottom - 4) return true;
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                string name = Native.ClassName(h);
                if (pid == me || name == "Progman" || name == "WorkerW") return true;
                long ex = Native.GetLong(h, -20);
                if ((ex & 0x80000A0) != 0 || Native.Cloaked(h)) return true;
                hidden = true;
                return false;
            }, IntPtr.Zero);
            return hidden;
        }
    }
}
