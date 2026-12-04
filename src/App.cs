using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class NoticeWin { public Overlay Win; public DateTime Dies; public string Title, Body; }

public class App {
    public const string Name = "Weights and Measures", Bureau = "Bureau of Weights and Measures",
        Open = "The Bureau is open. Press Ctrl+Alt+M, or click the ruler in the tray, to measure anything on screen.",
        KeyTaken = "Ctrl+Alt+M is in use by another program. Click the ruler in the tray to measure.",
        Busy = "The clipboard is busy with another program. The Inspector will not force it. Please try again.",
        Help = "Drag a box, or click two points for a line. C copies the hex color, R the rgb color, Enter the size. Right-click copies the color and leaves. Arrow keys move one pixel. Esc leaves.";
    public readonly IShell Shell; public readonly Func<DateTime> Now;
    public bool Ended, Holder, MeasureKey, EscHeld;
    public Sheet Sheet; public int Count;
    public readonly List<NoticeWin> Notices = new List<NoticeWin>();
    public string LastNotice = "", LastCopy;
    DateTime lastRetry; DateTime? openAt; Host host; ContextMenuStrip menu; bool ending;

    public App(IShell s, Func<DateTime> now) { Shell = s; Now = now; }
    public IntPtr HostHandle { get { return host.Handle; } }

    // Ctrl+Alt+Q is shared by every Office program: the first one holds it, later ones listen for the leave message.
    public bool Start() {
        host = new Host(this); IntPtr h = host.Handle;
        if (Shell.RegisterQuit(h)) { Holder = true; Shell.HoldOffice(); }
        else if (!Shell.OfficeHolds()) { host.Dispose(); Ended = true; return false; }
        MeasureKey = Shell.RegisterMeasure(h);
        lastRetry = Now();
        BuildMenu();
        // The only thing this program ever shows on its own. Everything else is something you asked for, so Quiet Hours does not stop it.
        if (!Shell.Quiet()) Notice(Bureau, MeasureKey ? Open : KeyTaken, 6);
        return true;
    }

    public void Tick() {
        if (Ended) return;
        DateTime now = Now();
        if ((now - lastRetry).TotalSeconds >= 5) {
            lastRetry = now;
            if (!Holder && Shell.RegisterQuit(host.Handle)) { Holder = true; Shell.HoldOffice(); }
            if (!MeasureKey) MeasureKey = Shell.RegisterMeasure(host.Handle);
        }
        for (int i = Notices.Count - 1; i >= 0; i--) if (now >= Notices[i].Dies) { Kill(Notices[i].Win); Notices.RemoveAt(i); }
        if (openAt != null && now >= openAt.Value) { openAt = null; Measure(); }
    }

    // Opens the sheet now (the hotkey), or in a moment (from the tray, so the menu has gone before the picture is taken).
    public void Measure() {
        if (Ended || Sheet != null) return;
        openAt = null;
        foreach (NoticeWin n in Notices) Kill(n.Win);
        Notices.Clear();
        try { Sheet = new Sheet(this); }
        catch (Exception) { Sheet = null; Notice(Bureau, "The Inspector could not see the screen just now. Nothing was measured.", 5); return; }
        EscHeld = Shell.RegisterEsc(host.Handle);
    }
    public void MeasureSoon() { if (!Ended && Sheet == null) openAt = Now().AddSeconds(0.35); }

    public void SheetClosed(Sheet s) {
        if (Sheet == s) Sheet = null;
        if (EscHeld) { Shell.UnregisterEsc(host.Handle); EscHeld = false; }
    }
    public void Escape() { if (!Ended && Sheet != null) Sheet.Close(); }

    public void Copy(string text) {
        if (Ended) return;
        if (Shell.SetClipboard(text)) { LastCopy = text; Notice(Bureau, "Copied " + text + ". Certified by Inspector No. " + global::Measure.Seal + ".", 2.5); }
        else Notice(Bureau, Busy, 4);
    }

    // Ctrl+Alt+Q: every Office program leaves.
    public void Quit() { if (Ended) return; if (Holder) Shell.BroadcastLeave(); End(); }

    // A small paper notice in the corner of the monitor with the pointer. Left out of screenshots, never takes clicks.
    public void Notice(string title, string body, double secs) {
        LastNotice = body;
        if (Ended) return;
        List<Monitor> ms = Shell.Monitors(); if (ms.Count == 0) return;
        Point at0 = Sheet != null ? Sheet.Cur : Shell.Cursor;
        Monitor m = global::Measure.At(ms, at0);
        if (m == null) { m = ms[0]; foreach (Monitor x in ms) if (x.Bounds.Contains(0, 0)) m = x; }
        Bitmap b = Pictures.Notice(title, body, m.Scale);
        int pad = (int)(16 * m.Scale), y = m.Bounds.Bottom - pad;
        foreach (NoticeWin n in Notices) y = Math.Min(y, n.Win.Top - Shell.Offset.Y - pad / 2);
        Rectangle at = new Rectangle(m.Bounds.Right - b.Width - pad, y - b.Height, b.Width, b.Height); at.Offset(Shell.Offset);
        Overlay o = new Overlay(at, true); Shell.Exclude(o.Handle); o.Present(b);
        NoticeWin w = new NoticeWin(); w.Title = title; w.Body = body; w.Win = o; w.Dies = Now().AddSeconds(secs); Notices.Add(w);
    }
    static void Kill(Form f) { try { f.Close(); f.Dispose(); } catch (Exception) { } }
    // Run something after the current window message has finished.
    public void Later(Action a) { try { if (!Ended && host != null && host.IsHandleCreated) host.BeginInvoke(a); } catch (Exception) { } }

    void BuildMenu() {
        menu = new ContextMenuStrip();
        menu.Items.Add(Item("Measure (Ctrl+Alt+M)", MeasureSoon));
        menu.Items.Add(Item("How to measure", delegate { Notice(Bureau, Help, 12); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("Leave the Bureau (Ctrl+Alt+Q)", Quit));
        Shell.ShowTray(menu, Pictures.TrayIcon(), Name, MeasureSoon);
    }
    ToolStripMenuItem Item(string text, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); i.Click += delegate { if (!Ended) a(); }; return i; }
    public ContextMenuStrip Menu { get { return menu; } }

    public void End() {
        if (Ended || ending) return;
        ending = true; Ended = true; openAt = null;
        Action[] steps = {
            delegate { if (Holder) Shell.UnregisterQuit(host.Handle); Holder = false; },
            delegate { if (MeasureKey) Shell.UnregisterMeasure(host.Handle); MeasureKey = false; },
            delegate { if (Sheet != null) { Sheet s = Sheet; s.Close(); Sheet = null; } },
            delegate { if (EscHeld) Shell.UnregisterEsc(host.Handle); EscHeld = false; },
            delegate { foreach (NoticeWin n in Notices) Kill(n.Win); Notices.Clear(); },
            delegate { List<Form> left = new List<Form>(); foreach (Form f in Application.OpenForms) if (f is Overlay) left.Add(f); foreach (Form f in left) Kill(f); },
            delegate { Shell.Dispose(); },
            delegate { if (menu != null) menu.Dispose(); },
            delegate { host.Dispose(); } };
        foreach (Action s in steps) { try { s(); } catch (Exception) { } }
    }

    // A hidden top-level window (not message-only), so the Office leave broadcast reaches it.
    class Host : Form {
        readonly App a;
        // Never shown, so it has no taskbar button anyway. ShowInTaskbar = false would give it a hidden owner, and broadcasts skip owned windows.
        public Host(App app) { a = app; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = new Point(-32000, -32000); Size = new Size(1, 1); }
        protected override void WndProc(ref Message m) {
            try {
                if (m.Msg == 0x312) {
                    int id = m.WParam.ToInt32();
                    if (id == RealShell.QuitId) a.Quit(); else if (id == RealShell.EscId) a.Escape(); else if (id == RealShell.MeasureId) a.Measure();
                    return;
                }
                if (a.Shell != null && m.Msg == a.Shell.LeaveMessage && m.Msg != 0) { a.End(); return; }
            } catch (Exception) { a.End(); return; }
            base.WndProc(ref m);
        }
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static App app;
    static void Crash() { try { if (app != null) app.End(); } catch (Exception) { } Environment.Exit(1); }
    [STAThread]
    static void Main(string[] args) {
        try { if (!SetProcessDpiAwarenessContext((IntPtr)(-4))) SetProcessDPIAware(); } catch (Exception) { try { SetProcessDPIAware(); } catch (Exception) { } }
        Application.EnableVisualStyles(); OfficeIcon.UseForWindows();
        // Installed before any window exists: any fault anywhere takes the sheet down at once.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate { Crash(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { Crash(); };
        string sw = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        bool mine; System.Threading.Mutex one = new System.Threading.Mutex(true, @"Local\WeightsAndMeasures", out mine);
        if (!mine) { MessageBox.Show("The Bureau is already open. Look for the ruler in the tray, or press Ctrl+Alt+M.", App.Name); return; }
        RealShell shell = new RealShell();
        app = new App(shell, delegate { return DateTime.Now; });
        if (!app.Start()) {
            shell.Dispose();
            MessageBox.Show("Ctrl+Alt+Q is in use by another program. Weights and Measures will not start without a way out.", App.Name);
            return;
        }
        Timer t = new Timer(); t.Interval = 100;
        t.Tick += delegate { if (app.Ended) { t.Stop(); Application.ExitThread(); return; } try { app.Tick(); } catch (Exception) { app.End(); } };
        t.Start();
        if (sw == "/measure") app.MeasureSoon();
        Application.Run();
        GC.KeepAlive(one);
    }
}
