using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

using System.Runtime.InteropServices;

public sealed class ChatArt : IDisposable
{
    public const int W = 750, H = 486, Bar = 66, Header = 56;
    public static Color Bg { get { return Theme.Current.Background; } }
    public static Color Text { get { return Theme.Current.Text; } }
    public static Color Muted { get { return Theme.Current.Muted; } }
    public static readonly string[] Prompts = { "Rewrite this clearly while keeping my tone:\r\n\r\n",
                                                "Summarise this in three short bullets:\r\n\r\n",
                                                "Explain this code step by step:\r\n\r\n" };
    public bool Empty = true, Ready, Busy, Focused, HasReply, Local, Streaming;
    public string Model = "qwen2.5:0.5b", Status = "";
    public int Hover = -1, Divider = H - Bar;
    public double Time, Focus;
    public static double Ease(double t)
    {
        t = Math.Min(1, Math.Max(0, t));
        return 1 - Math.Pow(1 - t, 3);
    }
    public static Font Face(float px, string setting="Fira Code")
    {
        return ThemeFonts.Face(Theme.Current.EffectiveFont(setting),Math.Max(1,px));
    }
    Font small;
    public ChatArt(string setting="Fira Code"){small=Face(12,setting);}
    public void ApplyFont(string setting){var next=Face(12,setting);small.Dispose();small=next;}
    public void Dispose()
    {
        small.Dispose();
    }
    public int Hit(int x, int y)
    {
        if (y >= 8 && y < Header)
        {
            if (x >= 697 && x < 742) return 10;
            if (x >= 589 && x < 691 && HasReply) return 9;
        }
        if (y >= Divider && y < H && x >= 680 && x < 741 && (Busy || Ready)) return 7;
        return -1;
    }
    static void Stroke(Graphics g, Color col, float w, params float[] points)
    {
        using (var p = new Pen(col, w) { StartCap = LineCap.Round, EndCap = LineCap.Round,
                                         LineJoin = LineJoin.Round })
        {
            for (int i = 0; i + 3 < points.Length; i += 2)
                g.DrawLine(p, points[i], points[i + 1], points[i + 2], points[i + 3]);
        }
    }
    public static void Label(Graphics g, string str, Font f, Color col, int x, int y, int w, int h)
    {
        using (var b = new SolidBrush(col)) using (var fmt = new StringFormat {
            LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        }) g.DrawString(str, f, b, new RectangleF(x, y, w, h), fmt);
    }
    public void Draw(Graphics g)
    {
        g.Clear(Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Color line = Color.FromArgb((int)(80 * Focus), Theme.Current.Accent);
        using (var p = new Pen(Theme.Current.Border)) using (
            var path = PanelArt.Round(1, 1, W - 2, H - 2, 26)) g.DrawPath(p, path);
        for (int i = 0; i < 5; i++)
        {
            double wave = Math.Sin(Time * (Streaming ? 11 : 6) - i * 1.2);
            float h = Busy ? (float)(3 + 8 * (.5 + .5 * wave)) : new float[] { 2, 6, 10, 6, 2 }[i];
            int gray = Busy ? (int)(188 + 66 * wave) : Ready ? 240 : 185;
            Stroke(g, Color.FromArgb(gray, Theme.Current.Accent), 2.4f, 21 + 5 * i, 28 - h, 21 + 5 * i, 28 + h);
        }
        string caption = (Local ? "local  /  " : "cloud  /  ") + Model;
        if (Busy) caption += Streaming ? "   ·   writing" : "   ·   thinking";
        Label(g, Status == "" ? caption : Status, small, Muted, 60, 9, HasReply ? 515 : 625, 38);
        if (HasReply) Label(g, "copy reply", small, Hover == 9 ? Theme.Current.Accent : Muted, 598, 9, 95, 38);
        using (var dots = new SolidBrush(Hover == 10 ? Text : Muted))
            for (int i = 0; i < 3; i++) g.FillEllipse(dots, 710 + 6 * i, 26.5f, 3, 3);
        Stroke(g, Theme.Current.Border, 1, 18, Header, W-18, Header);
        Stroke(g, Theme.Current.Border, 1, 18, Divider, W-18, Divider);
        Stroke(g, line, 1, 18, Divider, W-18, Divider);
        int cy = H - 33;
        if (Hover == 7)
            using (var shape = PanelArt.Round(690, cy-17, 36, 34, 14))
            using (var brush = new SolidBrush(Theme.Current.Selection)) g.FillPath(brush, shape);
        if (Busy)
        {
            using (var square = PanelArt.Round(702, cy-6, 12, 12, 4)) g.FillPath(Brushes.White, square);
        }
        else
        {
            Color ink = Ready ? Theme.Current.Accent : Muted;
            Stroke(g, ink, 1.8f, 708, cy+8, 708, cy-8);
            Stroke(g, ink, 1.8f, 701, cy-1, 708, cy-8, 715, cy-1);
        }
    }
}

public static class ChatText
{
    public static string Draft(string input)
    {
        string q = input.TrimStart();
        string cmd = BearCloud.Command(q);
        return cmd == "!ai" || cmd == "!ask" || cmd == ":ai" ? q.Substring(cmd.Length).TrimStart() : input;
    }
    // Called under the reply lock. Deliver every character exactly once.
    public static string Read(System.Text.StringBuilder buffer, ref int offset, bool final)
    {
        int end = buffer.Length;
        if (!final && end > offset && char.IsHighSurrogate(buffer[end - 1])) end--;
        string part = buffer.ToString(offset, end - offset);
        offset = end;
        return part;
    }
}

// The viewport follows the stream only while the reader is at the end.
public struct ChatScroll
{
    public readonly int Limit, Position, Length, Top, Travel;
    public ChatScroll(int total, int page, int position, int track, int minimum)
    {
        Limit = Math.Max(0, total - page);
        Position = Math.Max(0, Math.Min(position, Limit));
        Length = Limit == 0 ? 0 : Math.Min(track, Math.Max(minimum,
            (int)Math.Round(track * (double)page / Math.Max(1, total))));
        Travel = track - Length;
        Top = Limit == 0 ? 0 : (int)Math.Round(Position * (double)Travel / Limit);
    }
    public bool Follow(bool selecting)
    {
        return !selecting && Position >= Limit - 1;
    }
    public int Target(int y)
    {
        return Travel <= 0 ? 0 : (int)Math.Round(Math.Max(0, Math.Min(y, Travel)) * (double)Limit / Travel);
    }
}
