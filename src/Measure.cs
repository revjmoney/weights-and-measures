using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

// The arithmetic of the Bureau, kept apart from any window so it can be checked on its own.
// All positions are physical screen pixels (the program is per-monitor DPI aware).
//
// Counting rules:
//  - A box counts pixels inclusively: dragging from the first pixel of a 100 px button to its last pixel reads 100.
//  - A line measures from the centre of one pixel to the centre of the other: two pixels side by side are 1 px apart.
//  - Logical pixels are physical pixels divided by the monitor's scale (125% means 1.25), shown to one decimal when not whole.
//    In a browser at 100% zoom, logical pixels are CSS pixels.
public enum Shape { Box, Line }

public class Measurement {
    public Shape Shape; public Point A, B;
    // The scale both ends agree on, or 0 when the ends sit on monitors with different scales (then logical is not shown).
    public float Scale;

    public Measurement(Shape s, Point a, Point b, float scale) { Shape = s; A = a; B = b; Scale = scale; }

    public static Measurement Make(Shape s, Point a, Point b, IList<Monitor> mons) {
        float sa = Measure.ScaleAt(mons, a), sb = Measure.ScaleAt(mons, b);
        return new Measurement(s, a, b, Math.Abs(sa - sb) < 0.001f ? sa : 0f);
    }

    public Rectangle Box { get { return Rectangle.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X) + 1, Math.Max(A.Y, B.Y) + 1); } }
    public int Width { get { return Shape == Shape.Box ? Math.Abs(B.X - A.X) + 1 : Math.Abs(B.X - A.X); } }
    public int Height { get { return Shape == Shape.Box ? Math.Abs(B.Y - A.Y) + 1 : Math.Abs(B.Y - A.Y); } }
    public double Length { get { return Shape == Shape.Box ? Math.Sqrt((double)Width * Width + (double)Height * Height) : Math.Sqrt((double)(B.X - A.X) * (B.X - A.X) + (double)(B.Y - A.Y) * (B.Y - A.Y)); } }
    // Degrees, counter-clockwise from pointing right, like a protractor (screen y grows downward, so it is flipped).
    public double Angle { get { double d = Math.Atan2(A.Y - B.Y, B.X - A.X) * 180 / Math.PI; return d < 0 ? d + 360 : d; } }
    public bool HasLogical { get { return Scale > 0 && Math.Abs(Scale - 1f) > 0.001f; } }

    // The line that goes on the clipboard.
    public string ClipText() {
        if (Shape == Shape.Box) {
            string s = Width + " x " + Height + " px";
            return HasLogical ? s + " (" + Measure.Num(Width / Scale) + " x " + Measure.Num(Height / Scale) + " logical)" : s;
        }
        string l = Measure.Num(Length) + " px";
        return HasLogical ? l + " (" + Measure.Num(Length / Scale) + " logical)" : l;
    }

    // Lines for the readout card.
    public List<string> Lines() {
        List<string> l = new List<string>();
        if (Shape == Shape.Box) {
            l.Add("Box: " + Width + " x " + Height + " px");
            if (HasLogical) l.Add("Logical: " + Measure.Num(Width / Scale) + " x " + Measure.Num(Height / Scale) + " (at " + Measure.Percent(Scale) + ")");
            else if (Scale == 0) l.Add("Logical: not certified (the box spans two scales)");
            l.Add("Diagonal: " + Measure.Num(Length) + " px");
        } else {
            l.Add("Distance: " + Measure.Num(Length) + " px");
            if (HasLogical) l.Add("Logical: " + Measure.Num(Length / Scale) + " (at " + Measure.Percent(Scale) + ")");
            else if (Scale == 0) l.Add("Logical: not certified (the line spans two scales)");
            l.Add("Across " + Width + ", down " + Height + ", angle " + Measure.Num(Angle) + "°");
        }
        return l;
    }
}

public static class Measure {
    public static string Num(double v) { return Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture); }
    public static string Percent(float s) { return Math.Round(s * 100).ToString(CultureInfo.InvariantCulture) + "%"; }
    public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
    public static string Rgb(Color c) { return "rgb(" + c.R + ", " + c.G + ", " + c.B + ")"; }

    public static Monitor At(IList<Monitor> mons, Point p) {
        foreach (Monitor m in mons) if (m.Bounds.Contains(p)) return m;
        return null;
    }
    public static float ScaleAt(IList<Monitor> mons, Point p) { Monitor m = At(mons, p); return m == null ? 1f : m.Scale; }

    // Keeps a point on some monitor: the nearest one, if it fell off the desktop.
    public static Point Clamp(IList<Monitor> mons, Point p) {
        if (mons.Count == 0 || At(mons, p) != null) return p;
        Point best = p; double bd = double.MaxValue;
        foreach (Monitor m in mons) {
            Rectangle r = m.Bounds;
            Point q = new Point(Math.Max(r.Left, Math.Min(r.Right - 1, p.X)), Math.Max(r.Top, Math.Min(r.Bottom - 1, p.Y)));
            double d = (double)(q.X - p.X) * (q.X - p.X) + (double)(q.Y - p.Y) * (q.Y - p.Y);
            if (d < bd) { bd = d; best = q; }
        }
        return best;
    }

    public const int Seal = 10;
    // The Inspector's certification line under every readout.
    public static string Certified(int no) { return "CERTIFIED by Inspector No. " + Seal + ", Measurement No. " + no.ToString("0000"); }
}
