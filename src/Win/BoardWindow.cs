using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Meanwhile.Core;

namespace Meanwhile.Win
{
    /// Shows the wooden menu above the desktop icons. It never takes the keyboard focus.
    class BoardWindow : NativeWindow, IDisposable
    {
        const int Key = 0xff00ff;
        public Action<double, double> Pressed, Dragged;
        public Action Released;

        readonly Board board;
        readonly int[] shown = new int[Board.PixelW * Board.PixelH], frame = new int[Board.PixelW * Board.PixelH];
        GCHandle pin;
        View view;
        bool visible, fresh;

        public BoardWindow(Board b)
        {
            board = b;
            pin = GCHandle.Alloc(frame, GCHandleType.Pinned);
            CreateHandle(new CreateParams { Caption = "Meanwhile menu", Style = unchecked((int)0x80000000), ExStyle = 0x08080088, Width = 10, Height = 10 });
            Native.SetLayeredWindowAttributes(Handle, Key, 255, 1);
        }

        public bool Contains(Pt p) { return visible && Native.WindowFromPoint(p) == Handle; }

        /// Follows the menu: opens, closes and repaints the window when something changed.
        public void Sync(View v)
        {
            if (!board.Open)
            {
                if (visible) Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x97);
                visible = false;
                return;
            }
            board.Paint();
            if (!visible || !v.Same(view))
            {
                view = v;
                Native.SetWindowPos(Handle, new IntPtr(-1), v.Left + board.PixelX * v.Scale, v.Top + board.PixelY * v.Scale, Board.PixelW * v.Scale, Board.PixelH * v.Scale, 0x50);
                visible = fresh = true;
            }
            bool changed = fresh;
            for (int i = 0; i < shown.Length; i++)
                if (shown[i] != board.Pixels[i]) { shown[i] = board.Pixels[i]; changed = true; }
            if (changed) Draw(IntPtr.Zero);
        }

        void Draw(IntPtr to)
        {
            if (view == null) return;
            for (int i = 0; i < frame.Length; i++) frame[i] = shown[i] == 0 ? Key : shown[i];
            IntPtr dc = to != IntPtr.Zero ? to : Native.GetDC(Handle);
            if (dc == IntPtr.Zero) return;
            Native.SetStretchBltMode(dc, 3);
            var info = new BitmapHeader { Size = 40, Width = Board.PixelW, Height = -Board.PixelH, Planes = 1, Bits = 32 };
            Native.StretchDIBits(dc, 0, 0, Board.PixelW * view.Scale, Board.PixelH * view.Scale, 0, 0, Board.PixelW, Board.PixelH, pin.AddrOfPinnedObject(), ref info, 0, 0xCC0020);
            if (to == IntPtr.Zero) Native.ReleaseDC(Handle, dc);
            fresh = false;
        }

        void At(Message m, Action<double, double> tell)
        {
            long l = m.LParam.ToInt64();
            if (view != null && tell != null) tell(board.PixelX + (short)(l & 0xffff) / (double)view.Scale, board.PixelY + (short)(l >> 16 & 0xffff) / (double)view.Scale);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
            if (m.Msg == 0x14) { m.Result = new IntPtr(1); return; }
            if (m.Msg == 0xF) fresh = true;
            else if (m.Msg == 0x201 || m.Msg == 0x203) { Native.SetCapture(Handle); At(m, Pressed); return; }
            else if (m.Msg == 0x200 && (m.WParam.ToInt64() & 1) != 0) { At(m, Dragged); return; }
            else if (m.Msg == 0x202) { Native.ReleaseCapture(); if (Released != null) Released(); return; }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            DestroyHandle();
            if (pin.IsAllocated) pin.Free();
        }
    }
}
