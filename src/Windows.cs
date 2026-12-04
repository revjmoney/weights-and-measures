using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A borderless topmost window. The sheet paints itself through Painter; notices show one picture and let clicks through.
public class Overlay : Form {
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
    readonly bool through; Bitmap pic;
    public Action<Graphics> Painter;
    public Action<int, Point, MouseButtons> Pointer;   // 0 down, 1 move, 2 up; screen position
    public Action<Keys, bool> KeyDownTo;   // key, and whether it is a key held down repeating
    public bool ClickThrough { get { return through; } }
    public Bitmap Picture { get { return pic; } }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            CreateParams c = base.CreateParams; c.ExStyle |= 0x8 | 0x80;   // topmost, tool window (no taskbar button)
            if (through) c.ExStyle |= 0x80000 | 0x20 | 0x08000000;           // layered, transparent to clicks, never activated
            return c;
        }
    }
    public Overlay(Rectangle at, bool clickThrough) {
        through = clickThrough; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black; DoubleBuffered = true; Bounds = at; AutoScaleMode = AutoScaleMode.None;
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        if (through) SetLayeredWindowAttributes(Handle, 0, 255, 2);
    }
    // Takes ownership of the picture.
    public void Present(Bitmap b) {
        Bitmap old = pic; pic = b; if (old != null && old != b) old.Dispose();
        if (IsDisposed) return;
        if (!Visible) Show();
        Invalidate(); Update();
    }
    protected override void OnPaintBackground(PaintEventArgs e) { if (pic == null && Painter == null) base.OnPaintBackground(e); }
    protected override void OnPaint(PaintEventArgs e) {
        try {
            if (Painter != null) { Painter(e.Graphics); return; }
            if (pic == null) return;
            e.Graphics.CompositingMode = CompositingMode.SourceCopy;
            e.Graphics.DrawImage(pic, new Rectangle(0, 0, pic.Width, pic.Height), 0, 0, pic.Width, pic.Height, GraphicsUnit.Pixel);
        } catch (Exception) { }
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (Pointer != null) Pointer(0, PointToScreen(e.Location), e.Button); }
    protected override void OnMouseMove(MouseEventArgs e) { if (Pointer != null) Pointer(1, PointToScreen(e.Location), e.Button); }
    protected override void OnMouseUp(MouseEventArgs e) { if (Pointer != null) Pointer(2, PointToScreen(e.Location), e.Button); }
    // Every key, arrows included, goes to the sheet (a form with no controls would otherwise swallow the arrows).
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        if (KeyDownTo != null && (msg.Msg == 0x100 || msg.Msg == 0x104)) { KeyDownTo(keyData, (msg.LParam.ToInt64() & 0x40000000) != 0); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool d) { if (d && pic != null) { pic.Dispose(); pic = null; } base.Dispose(d); }
}

public static class Pictures {
    static readonly Color Paper = Color.FromArgb(245, 238, 214), InkC = Color.FromArgb(40, 36, 30), Rule = Color.FromArgb(150, 130, 100);
    public static Bitmap Notice(string title, string body, float scale) {
        int w = (int)(360 * scale), pad = (int)(14 * scale);
        using (Font tf = new Font("Arial", 12f * scale, FontStyle.Bold, GraphicsUnit.Pixel))
        using (Font bf = new Font("Georgia", 14f * scale, GraphicsUnit.Pixel)) {
            Size tz, bz;
            using (Bitmap t = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(t)) {
                tz = Size.Ceiling(g.MeasureString(title, tf, w - pad * 2)); bz = Size.Ceiling(g.MeasureString(body, bf, w - pad * 2));
            }
            int h = pad * 3 + tz.Height + bz.Height + (int)(6 * scale);
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Paper);
                using (Pen p = new Pen(Rule, Math.Max(1, scale))) { g.DrawRectangle(p, 0, 0, w - 1, h - 1); g.DrawRectangle(p, 3, 3, w - 7, h - 7); }
                using (SolidBrush k = new SolidBrush(Color.FromArgb(120, 30, 20))) g.DrawString(title, tf, k, new RectangleF(pad, pad, w - pad * 2, tz.Height + 2));
                using (Pen p = new Pen(Rule, 1)) g.DrawLine(p, pad, pad + tz.Height + 4 * scale, w - pad, pad + tz.Height + 4 * scale);
                using (SolidBrush k = new SolidBrush(InkC)) g.DrawString(body, bf, k, new RectangleF(pad, pad * 2 + tz.Height, w - pad * 2, bz.Height + 2));
            }
            return b;
        }
    }
    // The tray icon: a yellow carpenter's ruler with tick marks.
    public static Icon TrayIcon() {
        using (Bitmap b = new Bitmap(32, 32)) {
            using (Graphics g = Graphics.FromImage(b)) {
                g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(16, 16); g.RotateTransform(-35);
                using (SolidBrush y = new SolidBrush(Color.FromArgb(240, 196, 40))) g.FillRectangle(y, -16, -6, 32, 12);
                using (Pen k = new Pen(Color.FromArgb(60, 45, 10), 1.6f)) {
                    g.DrawRectangle(k, -16, -6, 32, 12);
                    for (int i = -12; i <= 12; i += 4) g.DrawLine(k, i, -6, i, i % 8 == 0 ? 1 : -2);
                }
            }
            IntPtr h = b.GetHicon();
            try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
        }
    }
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
}
