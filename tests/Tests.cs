using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A pretend PC: Rev's two monitors, fake screenshots with known pixels, a fake clipboard and pointer,
// and every window kept far off-screen.
class FakeShell : IShell {
    public List<Monitor> Mons = new List<Monitor> { new Monitor(new Rectangle(-1360, 0, 1360, 768), 1f), new Monitor(new Rectangle(0, 0, 1920, 1080), 1.25f) };
    public bool QuitFree = true, MeasureFree = true, OfficeHeld, Disposed, EscOk = true, ClipOk = true, Mine = true, CaptureFails;
    public int QuitHeld, MeasureHeld, EscHeld, Broadcasts, Captures, Held, Focused, OursAtCapture;
    public string Clip; public ContextMenuStrip Menu; public Action TrayClick;
    public Point Cur = new Point(500, 400);
    public List<Monitor> Monitors() { return new List<Monitor>(Mons); }
    // Teal everywhere, with a few known pixels.
    public static readonly Color A = Color.FromArgb(1, 2, 3), B = Color.FromArgb(250, 128, 0), C = Color.FromArgb(58, 123, 213);
    public Bitmap Capture(Monitor m) {
        if (CaptureFails) throw new InvalidOperationException("no screen");
        Captures++;
        foreach (Form f in Application.OpenForms) if (f is Overlay && f.Visible) OursAtCapture++;
        Bitmap b = new Bitmap(m.Bounds.Width, m.Bounds.Height, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Teal);
        if (m.Bounds.X == 0) { b.SetPixel(100, 200, A); b.SetPixel(1919, 1079, C); }
        else b.SetPixel(5, 6, B);
        return b;
    }
    public Point Cursor { get { return Cur; } set { Cur = value; } }
    public Point Offset { get { return new Point(-30000, -30000); } }
    public bool RegisterQuit(IntPtr h) { if (QuitFree) QuitHeld++; return QuitFree; }
    public void UnregisterQuit(IntPtr h) { QuitHeld--; }
    public bool RegisterMeasure(IntPtr h) { if (MeasureFree) MeasureHeld++; return MeasureFree; }
    public void UnregisterMeasure(IntPtr h) { MeasureHeld--; }
    public bool OfficeHolds() { return OfficeHeld; }
    public void HoldOffice() { Held++; }
    public void BroadcastLeave() { Broadcasts++; }
    public int LeaveMessage { get { return 0xC0DE; } }
    public bool RegisterEsc(IntPtr h) { if (EscOk) EscHeld++; return EscOk; }
    public void UnregisterEsc(IntPtr h) { EscHeld--; }
    public void ShowTray(ContextMenuStrip m, Icon i, string t, Action click) { Menu = m; TrayClick = click; }
    public bool Exclude(IntPtr h) { return true; }
    public void Focus(IntPtr h) { Focused++; }
    public bool ForegroundIsMine() { return Mine; }
    public bool SetClipboard(string text) { if (ClipOk) Clip = text; return ClipOk; }
    public bool IsQuiet; public bool Quiet() { return IsQuiet; }
    public void Dispose() { Disposed = true; }
}

static class Tests {
    static int passes, fails; static DateTime clock = new DateTime(2026, 12, 4, 9, 0, 0);
    static void Ok(bool b, string what) { if (b) passes++; else { fails++; Console.WriteLine("FAIL " + what); } }
    static void Eq<T>(T a, T b, string what) { Ok(Equals(a, b), what + " (got " + a + ", want " + b + ")"); }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    class Rig {
        public FakeShell S = new FakeShell(); public App A;
        public Rig Go() { A = new App(S, delegate { return clock; }); Ok(A.Start(), "starts"); return this; }
        public void Run(double sec) { for (double i = 0; i < sec - 1e-9; i += 0.1) { clock = clock.AddSeconds(0.1); A.Tick(); Application.DoEvents(); } }
        public void Key(int id) { SendMessage(A.HostHandle, 0x312, (IntPtr)id, IntPtr.Zero); }
        public void Msg(int m) { SendMessage(A.HostHandle, m, IntPtr.Zero, IntPtr.Zero); }
        public Sheet Open() { Key(RealShell.MeasureId); Ok(A.Sheet != null, "sheet opens"); return A.Sheet; }
        public void Drag(Point a, Point b) { Sheet s = A.Sheet; s.Move(a); s.Down(a, MouseButtons.Left); s.Move(new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2)); s.Move(b); s.Up(b, MouseButtons.Left); }
        public void Click(Point p) { Sheet s = A.Sheet; s.Move(p); s.Down(p, MouseButtons.Left); s.Up(p, MouseButtons.Left); }
        public void Gone(string what) {
            Ok(A.Ended && A.Sheet == null && S.QuitHeld == 0 && S.MeasureHeld == 0 && S.EscHeld == 0 && S.Disposed, what + ": ended, keys released");
            Application.DoEvents(); Ok(Application.OpenForms.Count == 0, what + ": no window left (" + Application.OpenForms.Count + ")");
        }
        public int Sheets() { Application.DoEvents(); int n = 0; foreach (Form f in Application.OpenForms) { Overlay o = f as Overlay; if (o != null && !o.ClickThrough) n++; } return n; }
    }

    static void MathTests() {
        List<Monitor> mons = new FakeShell().Mons;
        Measurement m = Measurement.Make(Shape.Box, new Point(10, 10), new Point(19, 14), mons);
        Eq(m.Width, 10, "box counts pixels inclusively (width)"); Eq(m.Height, 5, "box counts pixels inclusively (height)");
        Eq(m.Box, new Rectangle(10, 10, 10, 5), "box rectangle covers exactly the pixels");
        Measurement r = Measurement.Make(Shape.Box, new Point(19, 14), new Point(10, 10), mons);
        Ok(r.Width == 10 && r.Height == 5 && r.Box == m.Box, "dragging backwards measures the same");
        Measurement one = Measurement.Make(Shape.Box, new Point(5, 5), new Point(5, 5), mons);
        Ok(one.Width == 1 && one.Height == 1, "one pixel is 1 x 1");
        Eq(m.Scale, 1.25f, "scale of the 125% monitor");
        Measurement hundred = Measurement.Make(Shape.Box, new Point(0, 0), new Point(99, 49), mons);
        Eq(hundred.ClipText(), "100 x 50 px (80 x 40 logical)", "box clipboard text at 125%");
        Measurement odd = Measurement.Make(Shape.Box, new Point(0, 0), new Point(100, 0), mons);
        Eq(odd.ClipText(), "101 x 1 px (80.8 x 0.8 logical)", "logical shown to one decimal");
        Measurement left = Measurement.Make(Shape.Box, new Point(-1000, 10), new Point(-901, 59), mons);
        Eq(left.ClipText(), "100 x 50 px", "100% monitor: no separate logical numbers");
        Ok(!left.Lines().Exists(delegate(string s) { return s.StartsWith("Logical"); }), "100% monitor: no logical line on the card");
        Measurement span = Measurement.Make(Shape.Box, new Point(-10, 10), new Point(9, 19), mons);
        Ok(span.Scale == 0 && !span.HasLogical, "a box across two scales has no logical size");
        Eq(span.Width, 20, "a box across monitors still counts physical pixels");
        Ok(span.Lines().Exists(delegate(string s) { return s.Contains("spans two scales"); }), "the card says why logical is missing");
        Eq(span.ClipText(), "20 x 10 px", "spanning clipboard text is physical only");
        Measurement line = Measurement.Make(Shape.Line, new Point(0, 0), new Point(3, 4), mons);
        Eq(line.Length, 5.0, "line is centre to centre (3-4-5)");
        Eq(line.ClipText(), "5 px (4 logical)", "line clipboard text");
        Measurement nb = Measurement.Make(Shape.Line, new Point(7, 7), new Point(8, 7), mons);
        Eq(nb.Length, 1.0, "neighbouring pixels are 1 px apart");
        Eq(Measure.Num(Measurement.Make(Shape.Line, new Point(0, 0), new Point(10, 0), mons).Angle), "0", "angle pointing right");
        Eq(Measure.Num(Measurement.Make(Shape.Line, new Point(0, 10), new Point(0, 0), mons).Angle), "90", "angle pointing up");
        Eq(Measure.Num(Measurement.Make(Shape.Line, new Point(10, 0), new Point(0, 0), mons).Angle), "180", "angle pointing left");
        Eq(Measure.Num(Measurement.Make(Shape.Line, new Point(0, 0), new Point(10, 10), mons).Angle), "315", "angle pointing down-right");
        Ok(Measurement.Make(Shape.Box, new Point(0, 0), new Point(2, 3), mons).Lines()[2].StartsWith("Diagonal: 5 px"), "box diagonal (3 by 4)");
        Eq(Measure.Hex(Color.FromArgb(58, 123, 213)), "#3A7BD5", "hex");
        Eq(Measure.Rgb(Color.FromArgb(58, 123, 213)), "rgb(58, 123, 213)", "rgb");
        Eq(Measure.Hex(Color.FromArgb(0, 0, 0)), "#000000", "hex keeps zeros");
        Eq(Measure.Percent(1.25f), "125%", "percent");
        Eq(Measure.Num(1234.56), "1234.6", "numbers use a dot, no thousands separator");
        Eq(Measure.Clamp(mons, new Point(5000, 500)), new Point(1919, 500), "off the right edge comes back");
        Eq(Measure.Clamp(mons, new Point(-3000, -40)), new Point(-1360, 0), "off the left monitor comes back");
        Eq(Measure.Clamp(mons, new Point(-50, 900)), new Point(0, 900), "the gap under the small monitor goes to the nearest one");
        Eq(Measure.Clamp(mons, new Point(-50, 100)), new Point(-50, 100), "a point on a monitor stays");
        Eq(Measure.Certified(7), "CERTIFIED by Inspector No. 10, Measurement No. 0007", "the certification line");
        Eq(Sheet.Zoom(1f), 9, "loupe zoom at 100%"); Eq(Sheet.Zoom(1.25f), 11, "loupe zoom at 125%");
        foreach (string t in new string[] { App.Open, App.KeyTaken, App.Busy, App.Help, Sheet.Hint })
            Ok(t.IndexOf('—') < 0 && t.IndexOf("--") < 0, "no em dashes or double hyphens: " + t.Substring(0, 20));
    }

    static void StartTests() {
        Rig r = new Rig().Go();
        Ok(r.A.Holder && r.S.QuitHeld == 1 && r.S.Held == 1, "holds Ctrl+Alt+Q and the Office mutex");
        Ok(r.A.MeasureKey && r.S.MeasureHeld == 1, "holds Ctrl+Alt+M");
        Eq(r.A.LastNotice, App.Open, "says how to measure");
        Ok(r.S.Menu != null && r.S.TrayClick != null, "tray menu and click");
        r.Run(7); Eq(r.A.Notices.Count, 0, "the opening notice goes away");
        r.Key(RealShell.QuitId);
        Eq(r.S.Broadcasts, 1, "Ctrl+Alt+Q tells every Office program to leave"); r.Gone("quit");

        r = new Rig(); r.S.MeasureFree = false; r.Go();
        Ok(!r.A.MeasureKey, "starts even when Ctrl+Alt+M is taken"); Eq(r.A.LastNotice, App.KeyTaken, "says so");
        r.S.MeasureFree = true; r.Run(5.5);
        Ok(r.A.MeasureKey && r.S.MeasureHeld == 1, "picks up Ctrl+Alt+M when it is free again");
        r.A.End(); r.Gone("end");

        r = new Rig(); r.S.IsQuiet = true; r.Go();
        Ok(r.A.Notices.Count == 0 && r.A.LastNotice == "", "Quiet Hours: no opening notice");
        r.Open(); r.A.Sheet.Move(new Point(100, 200)); r.A.Sheet.Key(Keys.C);
        Ok(r.S.Clip == "#010203" && r.A.Notices.Count == 1, "Quiet Hours: what you ask for still happens");
        r.A.End(); r.Gone("quiet");

        r = new Rig(); r.S.QuitFree = false; r.A = new App(r.S, delegate { return clock; });
        Ok(!r.A.Start(), "will not start with no way out"); Application.DoEvents(); Eq(Application.OpenForms.Count, 0, "no window left behind");

        r = new Rig(); r.S.QuitFree = false; r.S.OfficeHeld = true; r.Go();
        Ok(!r.A.Holder, "listens when another Office program holds Ctrl+Alt+Q");
        r.S.QuitFree = true; r.Run(5.5); Ok(r.A.Holder && r.S.QuitHeld == 1, "takes over Ctrl+Alt+Q when it frees up");
        r.S.QuitFree = false;
        r.Open(); r.Msg(r.S.LeaveMessage);
        Eq(r.S.Broadcasts, 0, "leaving on the broadcast does not broadcast again"); r.Gone("leave broadcast with the sheet open");
    }

    static void SheetTests() {
        Rig r = new Rig().Go();
        Sheet s = r.Open();
        Eq(r.S.Captures, 2, "one picture per monitor");
        Eq(r.S.OursAtCapture, 0, "nothing of ours is on screen when the pictures are taken");
        Eq(r.Sheets(), 2, "one sheet window per monitor");
        Eq(s.Mons[0].Bounds.X, 0, "Monitor 1 is the primary");
        bool placed = true; for (int i = 0; i < s.Wins.Count; i++) { Rectangle want = s.Mons[i].Bounds; want.Offset(r.S.Offset); placed &= s.Wins[i].Bounds == want; }
        Ok(placed, "each sheet window covers its monitor exactly");
        Ok(r.S.Focused == 1, "the sheet takes the keyboard");
        Ok(r.A.EscHeld && r.S.EscHeld == 1, "Esc is held while the sheet is open");
        Eq(s.ColorAt(new Point(100, 200)), (Color?)Color.FromArgb(255, FakeShell.A), "reads a pixel on Monitor 1");
        Eq(s.ColorAt(new Point(-1355, 6)), (Color?)Color.FromArgb(255, FakeShell.B), "reads a pixel on the left monitor (negative x)");
        Eq(s.ColorAt(new Point(1919, 1079)), (Color?)Color.FromArgb(255, FakeShell.C), "reads the very last pixel");
        Ok(s.ColorAt(new Point(-50, 900)) == null, "no color off the desktop");

        r.Key(RealShell.MeasureId); Eq(r.S.Captures, 2, "Ctrl+Alt+M while open does nothing");

        s.Move(new Point(100, 200)); s.Key(Keys.C); Eq(r.S.Clip, "#010203", "C copies the hex color under the pointer");
        Ok(r.A.LastNotice.Contains("#010203") && r.A.LastNotice.Contains("Inspector No. 10"), "the copy is certified");
        s.Key(Keys.R); Eq(r.S.Clip, "rgb(1, 2, 3)", "R copies rgb()");
        Ok(s.CardLines(0)[0].StartsWith("#010203"), "the card shows the color");
        Ok(s.CardLines(0)[1] == "Monitor 1 (125%): x 100, y 200", "the card shows the position on its monitor: " + s.CardLines(0)[1]);
        r.S.Clip = null; s.Key(Keys.Enter); Ok(r.S.Clip == null && r.A.LastNotice.Contains("Nothing has been measured"), "Enter with nothing measured copies nothing");

        r.Drag(new Point(10, 10), new Point(109, 59));
        Ok(s.Last != null && s.Last.Shape == Shape.Box && s.Live == null, "a drag certifies a box");
        Eq(r.A.Count, 1, "Measurement No. 1");
        s.Key(Keys.Enter); Eq(r.S.Clip, "100 x 50 px (80 x 40 logical)", "Enter copies the size");
        s.Key(Keys.M); Eq(r.S.Clip, "100 x 50 px (80 x 40 logical)", "M copies the size too");
        s.Key(Keys.Control | Keys.C); Eq(r.S.Clip, "100 x 50 px (80 x 40 logical)", "Ctrl+C copies the size");

        s.Move(new Point(20, 20)); s.Down(new Point(20, 20), MouseButtons.Left); s.Move(new Point(21, 21));
        Ok(s.Last != null && s.Last.Width == 100, "a 1 px wobble is still a click, not a drag");
        s.Up(new Point(21, 21), MouseButtons.Left);
        Ok(s.Pin == new Point(21, 21) && s.Last == null, "first click pins the start of a line");
        s.Move(new Point(24, 25)); Ok(s.Live != null && s.Live.Shape == Shape.Line && s.Live.Length == 5, "the line follows the pointer");
        Ok(s.CardLines(0).Exists(delegate(string l) { return l.StartsWith("Distance: 5 px"); }), "the card shows the live distance");
        r.Click(new Point(24, 25));
        Ok(s.Pin == null && s.Last != null && s.Last.Shape == Shape.Line && s.Live == null, "second click certifies the line");
        Eq(r.A.Count, 2, "Measurement No. 2");
        s.Key(Keys.Enter); Eq(r.S.Clip, "5 px (4 logical)", "Enter copies the distance");

        s.Key(Keys.Delete); Ok(s.Last == null && s.Pin == null, "Delete clears the measurement");

        s.Move(new Point(500, 500)); s.Key(Keys.Right); Eq(r.S.Cur, new Point(501 - 30000, 500 - 30000), "Right nudges the real pointer 1 px");
        Eq(s.Cur, new Point(501, 500), "and the sheet follows");
        s.Key(Keys.Shift | Keys.Down); Eq(s.Cur, new Point(501, 510), "Shift+Down nudges 10 px");
        s.Key(Keys.Left); s.Key(Keys.Up); Eq(s.Cur, new Point(500, 509), "Left and Up");
        s.Move(new Point(0, 5)); s.Key(Keys.Left); Eq(s.Cur, new Point(-1, 5), "nudging left crosses onto the left monitor");
        s.Move(new Point(-50, 700)); s.Key(Keys.Down); s.Key(Keys.Shift | Keys.Down); s.Key(Keys.Shift | Keys.Down); s.Key(Keys.Shift | Keys.Down); s.Key(Keys.Shift | Keys.Down); s.Key(Keys.Shift | Keys.Down); s.Key(Keys.Shift | Keys.Down); s.Key(Keys.Shift | Keys.Down);
        Ok(s.Index(s.Cur) >= 0, "nudging never leaves the desktop");

        // A box from the 100% monitor onto the 125% one.
        r.Drag(new Point(-20, 100), new Point(19, 139));
        Ok(s.Last.Width == 40 && !s.Last.HasLogical, "spanning box is measured in physical pixels only");

        r.S.ClipOk = false; s.Key(Keys.C); Eq(r.A.LastNotice, App.Busy, "a busy clipboard is reported, not forced"); r.S.ClipOk = true;

        // Drawing.
        s.Key(Keys.Delete); s.Move(new Point(1000, 300));
        using (Bitmap b = new Bitmap(1920, 1080)) {
            using (Graphics g = Graphics.FromImage(b)) s.Draw(g, 0);
            Eq(b.GetPixel(100, 200), Color.FromArgb(255, FakeShell.A), "the picture is shown untouched away from the pointer");
            Eq(b.GetPixel(1500, 900), Color.FromArgb(255, Color.Teal), "no tint over the picture");
            Rectangle pr = Rectangle.Empty;
            for (int y = 0; y < 1080 && pr.IsEmpty; y += 2) for (int x = 1000; x < 1920; x += 2) if (b.GetPixel(x, y).ToArgb() == Color.FromArgb(245, 238, 214).ToArgb()) { pr = new Rectangle(x, y, 1, 1); break; }
            Ok(!pr.IsEmpty && pr.X > 1000 && pr.Y > 300, "the card sits below and right of the pointer");
        }
        r.Drag(new Point(200, 400), new Point(299, 449)); s.Move(new Point(1000, 700));   // guides off the box edges
        using (Bitmap b = new Bitmap(1920, 1080)) {
            using (Graphics g = Graphics.FromImage(b)) s.Draw(g, 0);
            Color edge = b.GetPixel(200, 420), right = b.GetPixel(299, 420), outside = b.GetPixel(300, 420), inside = b.GetPixel(250, 420);
            Ok(edge.ToArgb() == Color.White.ToArgb() || edge.ToArgb() == Color.Black.ToArgb(), "the box edge is drawn on its first pixel");
            Ok(right.ToArgb() == Color.White.ToArgb() || right.ToArgb() == Color.Black.ToArgb(), "and on its last pixel");
            Eq(outside, Color.FromArgb(255, Color.Teal), "nothing drawn just outside the box");
            Ok(inside.ToArgb() != Color.Teal.ToArgb(), "the inside of the box is lightly shaded");
        }
        using (Bitmap b = new Bitmap(1360, 768)) {
            using (Graphics g = Graphics.FromImage(b)) s.Draw(g, 1);
            Eq(b.GetPixel(700, 400), Color.FromArgb(255, Color.Teal), "the other monitor has no card");
        }
        s.Move(new Point(1915, 1075));
        Rectangle at = s.PanelRect(0, new Size(400, 500));
        Ok(at.Right <= 1920 && at.Bottom <= 1080 && at.X >= 0 && at.Y >= 0, "the card flips to stay on the monitor in the corner");
        s.Move(new Point(-1360, 0)); at = s.PanelRect(1, new Size(400, 500));
        Ok(at.X >= 0 && at.Y >= 0, "and in the top-left corner of the left monitor");

        r.Key(RealShell.EscId);
        Ok(r.A.Sheet == null && s.Closed, "Esc (held key) closes the sheet");
        Ok(!r.A.EscHeld && r.S.EscHeld == 0, "Esc is given back");
        Eq(r.Sheets(), 0, "the sheet windows are gone");
        Ok(s.ColorAt(new Point(100, 200)) == null, "the pictures are thrown away");

        s = r.Open(); s.Move(new Point(-1355, 6)); s.Down(new Point(-1355, 6), MouseButtons.Right);
        Eq(r.S.Clip, "#FA8000", "right-click copies the color"); Ok(r.A.Sheet == null, "and leaves");
        Eq(r.Sheets(), 0, "no sheet window after a right-click");

        s = r.Open(); s.Key(Keys.Escape); Ok(r.A.Sheet == null, "Esc key on the sheet closes it");

        s = r.Open(); r.S.Mine = true; s.CheckFocus(); Ok(r.A.Sheet != null, "stays while it has the keyboard");
        r.S.Mine = false; s.CheckFocus(); Ok(r.A.Sheet == null, "closes when another program takes the keyboard"); r.S.Mine = true;

        r.S.TrayClick(); Ok(r.A.Sheet == null, "the tray waits for its menu to go first");
        r.Run(0.5); Ok(r.A.Sheet != null, "then opens the sheet");
        r.A.Sheet.Close();

        r.S.CaptureFails = true; r.Key(RealShell.MeasureId);
        Ok(r.A.Sheet == null && r.Sheets() == 0 && r.S.EscHeld == 0, "a failed screenshot leaves nothing behind");
        Ok(r.A.LastNotice.Contains("could not see"), "and says so");
        r.S.CaptureFails = false;

        r.S.EscOk = false; s = r.Open(); s.Key(Keys.Escape); Ok(r.A.Sheet == null, "the Esc key on the sheet works even if the Esc hotkey was taken"); r.S.EscOk = true;

        // Key repeats: only the arrows repeat.
        s = r.Open(); r.S.Clip = null; int before = r.A.Notices.Count;
        s.Key(Keys.M, true); Ok(r.A.Notices.Count == before && r.S.Clip == null, "a held M from Ctrl+Alt+M does nothing");
        s.Move(new Point(100, 200)); s.Key(Keys.C, true); Ok(r.S.Clip == null, "a repeating C copies nothing");
        s.Key(Keys.Escape, true); Ok(r.A.Sheet != null, "a repeating Esc is ignored too (the first press already counted)");
        s.Key(Keys.Right, true); Eq(s.Cur, new Point(101, 200), "a held arrow keeps moving");
        s.Close();

        // The real window path: messages sent to the sheet windows themselves.
        s = r.Open(); Overlay w = s.Wins[0];
        Func<int, int, IntPtr> xy = delegate(int x, int y) { return (IntPtr)((y << 16) | (x & 0xFFFF)); };
        SendMessage(w.Handle, 0x200, IntPtr.Zero, xy(300, 400));
        Eq(s.Cur, new Point(300, 400), "a real mouse move reaches the sheet, offset removed");
        SendMessage(w.Handle, 0x201, (IntPtr)1, xy(300, 400)); SendMessage(w.Handle, 0x200, (IntPtr)1, xy(350, 430)); SendMessage(w.Handle, 0x200, (IntPtr)1, xy(399, 449));
        SendMessage(w.Handle, 0x202, IntPtr.Zero, xy(399, 449));
        Ok(s.Last != null && s.Last.Width == 100 && s.Last.Height == 50, "a real drag measures 100 x 50");
        PostMessage(w.Handle, 0x100, (IntPtr)0x0D, (IntPtr)1); Application.DoEvents();
        Eq(r.S.Clip, "100 x 50 px (80 x 40 logical)", "a real Enter key copies the size");
        PostMessage(w.Handle, 0x100, (IntPtr)0x43, (IntPtr)0x40000001); Application.DoEvents();
        Eq(r.S.Clip, "100 x 50 px (80 x 40 logical)", "a real repeating C is ignored");
        PostMessage(w.Handle, 0x100, (IntPtr)0x27, (IntPtr)1); Application.DoEvents();
        Eq(s.Cur, new Point(400, 449), "a real Right arrow reaches the sheet (not swallowed by the form)");
        Overlay w2 = s.Wins[1];
        SendMessage(w2.Handle, 0x204, (IntPtr)2, xy(5, 6));
        Eq(r.S.Clip, "#FA8000", "a real right-click on the left monitor copies its color");
        Ok(r.A.Sheet == null, "and leaves"); Eq(r.Sheets(), 0, "windows gone after a real right-click");
        s = r.Open(); PostMessage(s.Wins[0].Handle, 0x100, (IntPtr)0x1B, (IntPtr)1); Application.DoEvents();
        Ok(r.A.Sheet == null, "a real Esc key closes the sheet");

        // Speed of one full repaint of the big monitor (the pointer moving).
        s = r.Open(); s.Move(new Point(900, 500));
        using (Bitmap b = new Bitmap(1920, 1080)) using (Graphics g = Graphics.FromImage(b)) {
            s.Draw(g, 0); System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            for (int n = 0; n < 10; n++) { s.Move(new Point(900 + n, 500)); s.Draw(g, 0); }
            double ms = sw.Elapsed.TotalMilliseconds / 10; Console.WriteLine("  repaint of 1920 x 1080: " + ms.ToString("0.0") + " ms");
            Ok(ms < 40, "a repaint is quick enough to follow the pointer");
        }
        // The picture is drawn pixel for pixel even when the window works at 120 dpi (125%).
        using (Bitmap b = new Bitmap(1920, 1080)) {
            b.SetResolution(120, 120);
            using (Graphics g = Graphics.FromImage(b)) s.Draw(g, 0);
            Eq(b.GetPixel(1919, 1079), Color.FromArgb(255, FakeShell.C), "the last pixel lands on the last pixel at 120 dpi");
        }
        s.Close();

        r.Open(); r.Drag(new Point(10, 10), new Point(50, 50));
        r.Key(RealShell.QuitId); r.Gone("quit with the sheet open");
    }

    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [STAThread]
    static int Main(string[] args) {
        try { SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch (Exception) { }   // same as the real program
        Action[] all = { MathTests, StartTests, SheetTests };
        foreach (Action a in all) {
            try { a(); } catch (Exception e) { fails++; Console.WriteLine("CRASH in " + a.Method.Name + ": " + e); }
            List<Form> left = new List<Form>(); foreach (Form f in Application.OpenForms) left.Add(f);
            foreach (Form f in left) { f.Close(); f.Dispose(); }
        }
        Console.WriteLine(passes + " passed, " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
}
