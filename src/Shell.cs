using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public class Monitor {
    public Rectangle Bounds; public float Scale = 1f;
    public Monitor(Rectangle b, float s) { Bounds = b; Scale = s; }
}

// Everything that touches the real PC. Tests use a fake.
// The screen is read only while the measuring sheet is open: one still picture per monitor, kept in memory and freed on close.
// Nothing is saved to disk, sent anywhere, or changed in Windows.
public interface IShell : IDisposable {
    List<Monitor> Monitors();
    Bitmap Capture(Monitor m);
    Point Cursor { get; set; }
    Point Offset { get; }
    bool RegisterQuit(IntPtr h);
    void UnregisterQuit(IntPtr h);
    bool OfficeHolds();
    void HoldOffice();
    void BroadcastLeave();
    int LeaveMessage { get; }
    bool RegisterMeasure(IntPtr h);
    void UnregisterMeasure(IntPtr h);
    bool RegisterEsc(IntPtr h);
    void UnregisterEsc(IntPtr h);
    void ShowTray(ContextMenuStrip menu, Icon icon, string tip, Action click);
    bool Exclude(IntPtr h);
    void Focus(IntPtr h);
    bool ForegroundIsMine();
    bool SetClipboard(string text);
    bool Quiet();
}

public class RealShell : IShell {
    public const string OfficeMutex = "Local\\OfficeOfUselessSoftware.QuitKey", OfficeLeave = "OfficeOfUselessSoftware.Leave";
    public const int QuitId = 95, EscId = 96, MeasureId = 97;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId")] static extern uint ThreadOf(IntPtr h, IntPtr pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);

    NotifyIcon tray; Mutex office; readonly int leave; readonly uint me;

    public RealShell() { leave = RegisterWindowMessage(OfficeLeave); me = (uint)Process.GetCurrentProcess().Id; }
    public List<Monitor> Monitors() {
        List<Monitor> l = new List<Monitor>();
        foreach (Screen s in Screen.AllScreens) {
            float scale = 1f;
            try { uint dx, dy; if (GetDpiForMonitor(MonitorFromPoint(new Point(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2), 2), 0, out dx, out dy) == 0) scale = dx / 96f; } catch (Exception) { }
            l.Add(new Monitor(s.Bounds, scale));
        }
        return l;
    }
    // One still picture of one monitor, into memory, at full physical resolution.
    public Bitmap Capture(Monitor m) {
        Rectangle r = m.Bounds; Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(b)) {
            IntPtr dst = g.GetHdc(), src = GetDC(IntPtr.Zero);
            try { BitBlt(dst, 0, 0, r.Width, r.Height, src, r.X, r.Y, 0x00CC0020); }
            finally { ReleaseDC(IntPtr.Zero, src); g.ReleaseHdc(dst); }
        }
        return b;
    }
    public Point Cursor {
        get { Point p; return GetCursorPos(out p) ? p : System.Windows.Forms.Cursor.Position; }
        set { SetCursorPos(value.X, value.Y); }
    }
    public Point Offset { get { return Point.Empty; } }
    public bool RegisterQuit(IntPtr h) { return RegisterHotKey(h, QuitId, 0x4003, 0x51); }      // Ctrl+Alt+Q
    public void UnregisterQuit(IntPtr h) { UnregisterHotKey(h, QuitId); }
    public bool RegisterMeasure(IntPtr h) { return RegisterHotKey(h, MeasureId, 0x4003, 0x4D); } // Ctrl+Alt+M
    public void UnregisterMeasure(IntPtr h) { UnregisterHotKey(h, MeasureId); }
    public bool RegisterEsc(IntPtr h) { return RegisterHotKey(h, EscId, 0x4000, 0x1B); }
    public void UnregisterEsc(IntPtr h) { UnregisterHotKey(h, EscId); }
    public bool OfficeHolds() { Mutex m; if (Mutex.TryOpenExisting(OfficeMutex, out m)) { m.Dispose(); return true; } return false; }
    public void HoldOffice() { if (office == null) office = new Mutex(false, OfficeMutex); }
    public void BroadcastLeave() { PostMessage((IntPtr)0xFFFF, leave, IntPtr.Zero, IntPtr.Zero); }
    public int LeaveMessage { get { return leave; } }
    public void ShowTray(ContextMenuStrip menu, Icon icon, string tip, Action click) {
        if (tray == null) {
            tray = new NotifyIcon();
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left && click != null) click(); };
        }
        tray.Icon = icon; tray.Text = tip; tray.ContextMenuStrip = menu; tray.Visible = true;
    }
    // Give the sheet the keyboard, so keys do not go to the app underneath.
    public void Focus(IntPtr h) {
        try {
            uint fg = ThreadOf(GetForegroundWindow(), IntPtr.Zero), mine = GetCurrentThreadId();
            bool att = fg != 0 && fg != mine && AttachThreadInput(mine, fg, true);
            BringWindowToTop(h); SetForegroundWindow(h);
            if (att) AttachThreadInput(mine, fg, false);
        } catch (Exception) { }
    }
    public bool ForegroundIsMine() { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return pid == me; }
    // Leaves a window out of screenshots (Windows 10 2004 and later). Used for the small copy notices only.
    public bool Exclude(IntPtr h) { try { return SetWindowDisplayAffinity(h, 0x11); } catch (Exception) { return false; } }
    // Another program may hold the clipboard for a moment, so try a few times.
    public bool SetClipboard(string text) {
        for (int i = 0; i < 6; i++) {
            try { Clipboard.SetDataObject(text, true, 2, 30); return true; } catch (Exception) { Thread.Sleep(40); }
        }
        return false;
    }
    // Quiet Hours protocol v1: is the Department of Quiet Hours asking this program to keep quiet?
    // Never keeps a handle (a kept handle would keep the name alive after Quiet Hours exits) and never creates one.
    public bool Quiet() { return Exists(@"Local\OfficeOfUselessSoftware.Quiet") || Exists(@"Local\OfficeOfUselessSoftware.Quiet." + CatalogId); }
    public const string CatalogId = "WeightsAndMeasures";
    static bool Exists(string name) {
        Mutex m = null;
        try { return Mutex.TryOpenExisting(name, System.Security.AccessControl.MutexRights.Synchronize, out m); }
        catch (Exception) { return false; }                 // any trouble means "not quiet"
        finally { if (m != null) m.Dispose(); }
    }
    public void Dispose() {
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        if (office != null) { office.Dispose(); office = null; }
    }
}
