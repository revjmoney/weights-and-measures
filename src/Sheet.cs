using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The measuring sheet: every monitor frozen into a still picture, with a loupe and a readout card.
// Drag a box, or click two points for a line. C copies the hex color, R the rgb() color, Enter or M the measurement,
// a right-click copies the hex color and leaves, Esc leaves. Arrow keys nudge the pointer 1 pixel (Shift: 10).
public class Sheet {
    public const int Grain = 15;   // pixels across the loupe
    public const string Hint = "Drag a box, or click two points. C copies hex, R copies rgb, Enter copies the size, Esc leaves.";
    readonly App app;
    public readonly List<Monitor> Mons;
    readonly List<Bitmap> shots = new List<Bitmap>();
    public readonly List<Overlay> Wins = new List<Overlay>();
    public Point Cur; public Point? Pin; public Measurement Last, Live;
    public bool Closed;
    bool down; Point downAt; bool dragging; int shown = -1;

    public Sheet(App a) {
        app = a;
        Mons = a.Shell.Monitors();
        // Primary first, then left to right, so "Monitor 1" means what Windows means.
        Mons.Sort(delegate(Monitor x, Monitor y) {
            bool px = x.Bounds.Contains(0, 0), py = y.Bounds.Contains(0, 0);
            if (px != py) return px ? -1 : 1;
            return x.Bounds.X.CompareTo(y.Bounds.X);
        });
        try {
            // Every picture is taken before any window of ours appears, so nothing of ours is in them.
            foreach (Monitor m in Mons) shots.Add(a.Shell.Capture(m));
            Cur = Measure.Clamp(Mons, a.Shell.Cursor);
            for (int i = 0; i < Mons.Count; i++) {
                int k = i; Rectangle at = Mons[i].Bounds; at.Offset(a.Shell.Offset);
                Overlay o = new Overlay(at, false);
                o.Painter = delegate(Graphics g) { Draw(g, k); };
                o.Pointer = Pointer; o.KeyDownTo = Key;
                o.Deactivate += delegate { app.Later(CheckFocus); };
                o.Cursor = Cursors.Cross;
                Wins.Add(o);
            }
            foreach (Overlay o in Wins) o.Show();
            Overlay first = Wins[Math.Max(0, Index(Cur))];
            a.Shell.Focus(first.Handle);
        } catch (Exception) { Close(); throw; }
    }

    public int Index(Point p) { for (int i = 0; i < Mons.Count; i++) if (Mons[i].Bounds.Contains(p)) return i; return -1; }

    // The color of one physical pixel, from the still picture. Off the desktop there is no color.
    public Color? ColorAt(Point p) {
        int i = Index(p); if (i < 0 || i >= shots.Count) return null;
        Rectangle b = Mons[i].Bounds;
        return shots[i].GetPixel(p.X - b.X, p.Y - b.Y);
    }

    // Window events, in screen coordinates (tests move the windows far away, so the offset comes off here).
    void Pointer(int kind, Point screen, MouseButtons b) {
        Point o = app.Shell.Offset; Point p = new Point(screen.X - o.X, screen.Y - o.Y);
        if (kind == 0) Down(p, b); else if (kind == 1) Move(p); else Up(p, b);
    }

    public void Down(Point p, MouseButtons b) {
        if (Closed) return;
        Cur = Measure.Clamp(Mons, p);
        if (b == MouseButtons.Right) { CopyHex(); Close(); return; }
        if (b != MouseButtons.Left) return;
        down = true; dragging = false; downAt = Cur; Refresh();
    }
    public void Move(Point p) {
        if (Closed) return;
        Cur = Measure.Clamp(Mons, p);
        if (down && !dragging && (Math.Abs(Cur.X - downAt.X) >= 3 || Math.Abs(Cur.Y - downAt.Y) >= 3)) { dragging = true; Pin = null; }
        UpdateLive(); Refresh();
    }
    public void Up(Point p, MouseButtons b) {
        if (Closed || b != MouseButtons.Left || !down) return;
        Cur = Measure.Clamp(Mons, p); down = false;
        if (dragging) { dragging = false; Certify(Measurement.Make(Shape.Box, downAt, Cur, Mons)); }
        else if (Pin == null) { Pin = Cur; Last = null; }
        else { Point a = Pin.Value; Pin = null; Certify(Measurement.Make(Shape.Line, a, Cur, Mons)); }
        UpdateLive(); Refresh();
    }
    void Certify(Measurement m) { Last = m; app.Count++; }
    void UpdateLive() {
        if (dragging) Live = Measurement.Make(Shape.Box, downAt, Cur, Mons);
        else if (Pin != null) Live = Measurement.Make(Shape.Line, Pin.Value, Cur, Mons);
        else Live = null;
    }
    // What the card and Enter talk about: the one being made, else the last one certified.
    public Measurement Current { get { return Live ?? Last; } }

    public void Key(Keys k) { Key(k, false); }
    // A key held down repeats. Only the arrows act on repeats: a held C would stack notices, and the M of Ctrl+Alt+M,
    // still held after Ctrl and Alt are let go, would otherwise arrive here as a plain M.
    public void Key(Keys k, bool repeat) {
        if (Closed) return;
        Keys code = k & Keys.KeyCode; bool shift = (k & Keys.Shift) != 0;
        if (repeat && code != Keys.Left && code != Keys.Right && code != Keys.Up && code != Keys.Down) return;
        if ((k & (Keys.Control | Keys.Alt)) != 0) { if (code == Keys.C && (k & Keys.Alt) == 0) CopyMeasurement(); return; }
        switch (code) {
            case Keys.Escape: Close(); return;
            case Keys.C: CopyHex(); return;
            case Keys.R: CopyRgb(); return;
            case Keys.Enter: case Keys.M: CopyMeasurement(); return;
            case Keys.Delete: case Keys.Back: Pin = null; Last = null; Live = null; down = false; dragging = false; Refresh(); return;
            case Keys.Left: Nudge(shift ? -10 : -1, 0); return;
            case Keys.Right: Nudge(shift ? 10 : 1, 0); return;
            case Keys.Up: Nudge(0, shift ? -10 : -1); return;
            case Keys.Down: Nudge(0, shift ? 10 : 1); return;
        }
    }
    void Nudge(int dx, int dy) {
        Point p = Measure.Clamp(Mons, new Point(Cur.X + dx, Cur.Y + dy));
        Point o = app.Shell.Offset;
        app.Shell.Cursor = new Point(p.X + o.X, p.Y + o.Y);
        Move(p);
    }

    public void CopyHex() { Color? c = ColorAt(Cur); if (c != null) app.Copy(Measure.Hex(c.Value)); }
    public void CopyRgb() { Color? c = ColorAt(Cur); if (c != null) app.Copy(Measure.Rgb(c.Value)); }
    public void CopyMeasurement() {
        Measurement m = Current;
        if (m == null) { app.Notice("Bureau of Weights and Measures", "Nothing has been measured yet. The Inspector waits.", 3); return; }
        app.Copy(m.ClipText());
    }

    // Leaving the sheet: if the keyboard went to another program, the sheet goes too, so a still picture never hides the desktop.
    public void CheckFocus() { if (!Closed && !app.Shell.ForegroundIsMine()) Close(); }

    // Repaints only what changed: the monitor with the pointer (and the one it just left), or every monitor while a measurement is drawn.
    void Refresh() {
        int now = Index(Cur); bool all = Current != null || Pin != null || drawnMeasure;
        drawnMeasure = Current != null || Pin != null;
        for (int i = 0; i < Wins.Count; i++) if (!Wins[i].IsDisposed && (all || i == now || i == shown)) Wins[i].Invalidate();
        shown = now;
    }
    bool drawnMeasure;

    public void Close() {
        if (Closed) return;
        Closed = true;
        // Hidden at once; destroyed after the current window message, never from inside a window's own handler.
        List<Overlay> gone = new List<Overlay>(Wins); Wins.Clear();
        foreach (Overlay o in gone) { try { o.Hide(); } catch (Exception) { } }
        app.Later(delegate { foreach (Overlay o in gone) { try { o.Close(); o.Dispose(); } catch (Exception) { } } });
        foreach (Bitmap b in shots) b.Dispose();
        shots.Clear();
        app.SheetClosed(this);
    }

    // ---- Drawing. Everything is in physical pixels; sizes of text and loupe follow the monitor's scale. ----
    static readonly Color Paper = Color.FromArgb(245, 238, 214), Ink = Color.FromArgb(40, 36, 30), Rule = Color.FromArgb(150, 130, 100), Seal = Color.FromArgb(170, 30, 25);

    public void Draw(Graphics g, int i) {
        if (Closed || i >= shots.Count) return;
        Monitor m = Mons[i]; Rectangle b = m.Bounds;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        // An explicit pixel rectangle: never scaled by the picture's or the window's DPI.
        Bitmap shot = shots[i];
        g.DrawImage(shot, new Rectangle(0, 0, shot.Width, shot.Height), 0, 0, shot.Width, shot.Height, GraphicsUnit.Pixel);
        g.CompositingMode = CompositingMode.SourceOver;
        GraphicsState st = g.Save();
        g.TranslateTransform(-b.X, -b.Y);
        Measurement cur = Current;
        if (cur != null) DrawMeasurement(g, cur, m.Scale);
        if (Pin != null) Tick(g, Pin.Value, m.Scale);
        if (b.Contains(Cur)) Guides(g, b, m.Scale);
        g.Restore(st);
        if (b.Contains(Cur)) Panel(g, i);
    }

    static void TwoTone(Graphics g, Action<Pen> draw) {
        using (Pen w = new Pen(Color.White, 1)) draw(w);
        using (Pen k = new Pen(Color.Black, 1)) { k.DashPattern = new float[] { 4, 4 }; draw(k); }
    }

    static void DrawMeasurement(Graphics g, Measurement me, float scale) {
        g.SmoothingMode = SmoothingMode.None;
        if (me.Shape == Shape.Box) {
            Rectangle r = me.Box;
            using (SolidBrush f = new SolidBrush(Color.FromArgb(36, 40, 120, 255))) g.FillRectangle(f, r);
            TwoTone(g, delegate(Pen p) { g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); });
        } else {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            TwoTone(g, delegate(Pen p) { g.DrawLine(p, me.A.X + 0.5f, me.A.Y + 0.5f, me.B.X + 0.5f, me.B.Y + 0.5f); });
            Tick(g, me.A, scale); Tick(g, me.B, scale);
        }
    }
    static void Tick(Graphics g, Point p, float scale) {
        float r = 4 * scale; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (Pen w = new Pen(Color.White, 3)) g.DrawEllipse(w, p.X + 0.5f - r, p.Y + 0.5f - r, r * 2, r * 2);
        using (Pen k = new Pen(Color.Black, 1)) g.DrawEllipse(k, p.X + 0.5f - r, p.Y + 0.5f - r, r * 2, r * 2);
    }
    // Faint guide lines through the pointer, with a gap so the measured pixel itself stays visible.
    void Guides(Graphics g, Rectangle b, float scale) {
        g.SmoothingMode = SmoothingMode.None;
        int gap = (int)(8 * scale);
        using (Pen p = new Pen(Color.FromArgb(110, 255, 0, 160), 1)) {
            g.DrawLine(p, b.Left, Cur.Y, Cur.X - gap, Cur.Y); g.DrawLine(p, Cur.X + gap, Cur.Y, b.Right, Cur.Y);
            g.DrawLine(p, Cur.X, b.Top, Cur.X, Cur.Y - gap); g.DrawLine(p, Cur.X, Cur.Y + gap, Cur.X, b.Bottom);
        }
    }

    // The loupe and the readout card, next to the pointer, kept on its monitor. Returns where it went (monitor coordinates).
    public Rectangle PanelRect(int i, Size size) {
        Rectangle b = Mons[i].Bounds; float s = Mons[i].Scale; int off = (int)(24 * s);
        int x = Cur.X - b.X + off, y = Cur.Y - b.Y + off;
        if (x + size.Width > b.Width) x = Cur.X - b.X - off - size.Width;
        if (y + size.Height > b.Height) y = Cur.Y - b.Y - off - size.Height;
        x = Math.Max(0, Math.Min(b.Width - size.Width, x)); y = Math.Max(0, Math.Min(b.Height - size.Height, y));
        return new Rectangle(x, y, size.Width, size.Height);
    }
    public static int Zoom(float scale) { return Math.Max(6, (int)Math.Round(9 * scale)); }

    public List<string> CardLines(int i) {
        List<string> l = new List<string>();
        Color? c = ColorAt(Cur);
        Rectangle b = Mons[i].Bounds;
        l.Add(c == null ? "No color" : Measure.Hex(c.Value) + "   " + Measure.Rgb(c.Value));
        l.Add("Monitor " + (i + 1) + " (" + Measure.Percent(Mons[i].Scale) + "): x " + (Cur.X - b.X) + ", y " + (Cur.Y - b.Y));
        Measurement m = Current;
        if (m != null) l.AddRange(m.Lines());
        else if (Pin != null) l.Add("Click the second point.");
        return l;
    }

    void Panel(Graphics g, int i) {
        Monitor mon = Mons[i]; float s = mon.Scale;
        int z = Zoom(s), loupe = Grain * z, pad = (int)(10 * s), w = Math.Max(loupe, (int)(300 * s)) + pad * 2;
        List<string> lines = CardLines(i);
        bool certified = Last != null && Live == null;
        string foot = certified ? Measure.Certified(app.Count) : Hint;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (Font tf = new Font("Arial", 10f * s, FontStyle.Bold, GraphicsUnit.Pixel))
        using (Font bf = new Font("Segoe UI", 13f * s, GraphicsUnit.Pixel))
        using (Font ff = new Font("Georgia", 11f * s, FontStyle.Italic, GraphicsUnit.Pixel)) {
            int lh = (int)Math.Ceiling(bf.GetHeight(g)), th = (int)Math.Ceiling(tf.GetHeight(g));
            int fh = (int)Math.Ceiling(g.MeasureString(foot, ff, w - pad * 2).Height);
            int h = pad + th + pad / 2 + loupe + pad + lines.Count * lh + pad / 2 + fh + pad;
            Rectangle r = PanelRect(i, new Size(w, h));
            g.SmoothingMode = SmoothingMode.None; g.CompositingMode = CompositingMode.SourceOver;
            using (SolidBrush p = new SolidBrush(Paper)) g.FillRectangle(p, r);
            using (Pen p = new Pen(Rule, 1)) { g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); g.DrawRectangle(p, r.X + 3, r.Y + 3, r.Width - 7, r.Height - 7); }
            int y = r.Y + pad;
            using (SolidBrush k = new SolidBrush(Seal)) g.DrawString("BUREAU OF WEIGHTS AND MEASURES", tf, k, r.X + pad, y);
            y += th + pad / 2;
            Rectangle lr = new Rectangle(r.X + (r.Width - loupe) / 2, y, loupe, loupe);
            Loupe(g, lr, z);
            y += loupe + pad;
            Color? c = ColorAt(Cur);
            using (SolidBrush k = new SolidBrush(Ink)) {
                for (int n = 0; n < lines.Count; n++) {
                    int x = r.X + pad;
                    if (n == 0 && c != null) {
                        int sw = lh - (int)(4 * s);
                        using (SolidBrush cb = new SolidBrush(c.Value)) g.FillRectangle(cb, x, y + 2, sw, sw);
                        g.DrawRectangle(Pens.Black, x, y + 2, sw, sw); x += sw + (int)(6 * s);
                    }
                    g.DrawString(lines[n], bf, k, x, y); y += lh;
                }
            }
            y += pad / 2;
            using (SolidBrush k = new SolidBrush(certified ? Seal : Rule)) g.DrawString(foot, ff, k, new RectangleF(r.X + pad, y, w - pad * 2, fh + 2));
            if (certified) Stamp(g, new Point(lr.Right - (int)(10 * s), lr.Bottom - (int)(14 * s)), s);
        }
    }

    void Loupe(Graphics g, Rectangle at, int z) {
        int half = Grain / 2;
        using (Bitmap cells = new Bitmap(Grain, Grain)) {
            for (int yy = 0; yy < Grain; yy++) for (int xx = 0; xx < Grain; xx++) {
                Color? c = ColorAt(new Point(Cur.X - half + xx, Cur.Y - half + yy));
                cells.SetPixel(xx, yy, c ?? (((xx + yy) & 1) == 0 ? Color.FromArgb(70, 70, 70) : Color.FromArgb(50, 50, 50)));
            }
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(cells, at, 0, 0, Grain, Grain, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }
        using (Pen p = new Pen(Color.FromArgb(40, 0, 0, 0), 1))
            for (int n = 1; n < Grain; n++) { g.DrawLine(p, at.X + n * z, at.Y, at.X + n * z, at.Bottom - 1); g.DrawLine(p, at.X, at.Y + n * z, at.Right - 1, at.Y + n * z); }
        Rectangle mid = new Rectangle(at.X + half * z, at.Y + half * z, z, z);
        g.DrawRectangle(Pens.White, mid.X - 1, mid.Y - 1, mid.Width + 1, mid.Height + 1);
        g.DrawRectangle(Pens.Black, mid.X - 2, mid.Y - 2, mid.Width + 3, mid.Height + 3);
        g.DrawRectangle(Pens.Black, at.X, at.Y, at.Width - 1, at.Height - 1);
    }

    // A small red rubber stamp, a little crooked, as stamps are.
    static void Stamp(Graphics g, Point centre, float s) {
        GraphicsState st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(centre.X, centre.Y); g.RotateTransform(-9);
        using (Font f = new Font("Arial", 12f * s, FontStyle.Bold, GraphicsUnit.Pixel)) {
            SizeF z = g.MeasureString("CERTIFIED", f);
            RectangleF r = new RectangleF(-z.Width, -z.Height / 2, z.Width, z.Height);
            using (SolidBrush back = new SolidBrush(Color.FromArgb(200, 245, 238, 214))) g.FillRectangle(back, r);
            using (Pen p = new Pen(Color.FromArgb(220, Seal), 2 * s)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
            using (SolidBrush k = new SolidBrush(Color.FromArgb(220, Seal))) g.DrawString("CERTIFIED", f, k, r.X, r.Y);
        }
        g.Restore(st);
    }
}
