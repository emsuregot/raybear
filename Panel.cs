using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

public class PanelArt : IDisposable
{
    public const int W = 750, H = 474, Rows = 11;
    public Color Ink { get { return Theme.Current.Text; } }
    public Color Muted { get { return Theme.Current.Muted; } }
    public Color Accent { get { return Theme.Current.Accent; } }
    public Color Line { get { return Theme.Current.Border; } }
    internal static float FitScale(float desired,Rectangle area)
    {
        return Math.Max(.1f,Math.Min(desired,Math.Min(area.Width/(float)W,area.Height/(float)H)));
    }
    internal static Point Position(Rectangle area,Size size,float factor)
    {
        return new Point(area.Left+Math.Max(0,(area.Width-size.Width)/2),
            area.Top+Math.Max(0,Math.Min((int)Math.Round(137*factor),area.Height-size.Height)));
    }
    public int VisibleRows = 11;
    public string Pack = "Native";
    public int PanelHeight
    {
        get {
            return VisibleRows == 0 ? 54 : 100 + 34 * VisibleRows;
        }
    }
    public Font Normal, Small, Title, Icons, Emoji;
    readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
    readonly LinkedList<string> recency=new LinkedList<string>();
    readonly Dictionary<string,LinkedListNode<string>> iconNodes=new Dictionary<string,LinkedListNode<string>>();
    internal int CachedIcons { get {return cache.Count;} }
    internal void TrimIcons(int keep)
    {
        while(cache.Count>Math.Max(keep,0)){
            var key=recency.Last.Value;
            var bmp=cache[key];
            recency.RemoveLast();iconNodes.Remove(key);cache.Remove(key);
            if(bmp!=null)bmp.Dispose();
        }
    }
    internal Bitmap CachedIcon(string path)
    {
        LinkedListNode<string> node;
        if(iconNodes.TryGetValue(path,out node)){
            if(node!=recency.First){recency.Remove(node);recency.AddFirst(node);}
            return cache[path];
        }
        if(DeferIcons)return null;
        return StoreIcon(path,IconLoader(path));
    }
    static readonly Lazy<Bitmap> ObsidianLogo=new Lazy<Bitmap>(delegate {
        using(var stream=typeof(PanelArt).Assembly.GetManifestResourceStream("obsidian.png"))
        using(var img=new Bitmap(stream))return new Bitmap(img);
    });
    internal bool DeferIcons;
    internal bool MissingIcon(string path){return !cache.ContainsKey(path);}
    internal Bitmap StoreIcon(string path,Bitmap image)
    {
        TrimIcons(63);
        iconNodes[path]=recency.AddFirst(path);
        cache[path]=image;
        return image;
    }
    readonly float scale;
    internal Func<string, Bitmap> IconLoader;
    static readonly bool windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
    int Px(int n)
    {
        return (int)Math.Round(n * scale);
    }
    Rectangle Box(int x, int y, int w, int h)
    {
        return Rectangle.FromLTRB(Px(x), Px(y), Px(x + w), Px(y + h));
    }
    GraphicsPath Outline(int x, int y, int w, int h, int d)
    {
        var r = Box(x, y, w, h);
        return Round(r.X, r.Y, r.Width, r.Height, Px(d));
    }
    public Rectangle IconBox(int row)
    {
        var r = Box(9, 50 + 34 * row, 32, 34);
        int side = Px(20);
        return new Rectangle(r.X + (r.Width - side) / 2, r.Y + (r.Height - side) / 2, side, side);
    }
    public PanelArt(string font, float scale = 1f)
    {
        this.scale = scale;
        IconLoader=path=>LoadIcon(path,Px(20));
        Normal = ThemeFonts.Face(font, Math.Max(1,Px(16)));
        Small = ThemeFonts.Face(font, Math.Max(1,Px(13)));
        Title = ThemeFonts.Face(font, Math.Max(1,Px(18)));
        Icons = Make("Segoe MDL2 Assets", 19);
        Emoji = Make("Segoe UI Emoji", 18);
    }
    Font Make(string family, int pixels)
    {
        return new Font(family, Px(pixels), FontStyle.Regular, GraphicsUnit.Pixel);
    }
    public static GraphicsPath Round(float x, float y, float w, float h, float d)
    {
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    public void Text(Graphics g, string value, Font f, Color color, int x, int y, int w, int h,
                     bool center = false)
    {
        if (w <= 0)
            return;
        Rectangle rect = Box(x, y, w, h);
        if (windows)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (center)
                flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g, value, f, rect, color, flags);
            return;
        }
        // Headless cross-platform renderer for geometry tests.
        using (var brush = new SolidBrush(color)) using (var format = new StringFormat {
            LineAlignment = StringAlignment.Center,
            Alignment = center ? StringAlignment.Center : StringAlignment.Near,
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap
        }) g.DrawString(value, f, brush, rect, format);
    }
    int Keys(Graphics g, string combo, int x, int y)
    {
        foreach (string k in combo.Split('+').Reverse())
        {
            float measured = windows
                                 ? TextRenderer
                                       .MeasureText(g, k, Small, new Size(4096, 4096),
                                                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                                                        TextFormatFlags.NoPrefix)
                                       .Width
                                 : g.MeasureString(k, Small).Width;
            int width = Math.Max(18, (int)Math.Ceiling(measured / scale) + 7);
            x -= width;
            using (var p = Outline(x, y, width, 18, 7)) using (var pen = new Pen(Muted,Math.Max(1f,scale))) g.DrawPath(pen, p);
            Text(g, k, Small, Ink, x, y, width, 18, true);
            x -= 5;
        }
        return x;
    }
    public void Draw(Graphics g, List<Entry> items, int index, int offset, string message, bool bind)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = windows ? System.Drawing.Text.TextRenderingHint.ClearTypeGridFit
                                      : System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        int bottom = PanelHeight - 48;
        g.Clear(Theme.Current.Background);
        using (var pen = new Pen(Line,Math.Max(1f,scale))) using (var frame = Outline(1, 1, W - 2, PanelHeight - 2, 23))
        {
            g.DrawPath(pen, frame);
            if (VisibleRows == 0)
                return;
            g.DrawLine(pen, Px(1), Px(bottom), Px(W - 2), Px(bottom));
        }
        for (int i = 0; i < VisibleRows && i + offset < items.Count; i++)
        {
            var e = items[i + offset];
            int y = 50 + 34 * i;
            if (i + offset == index)
                using (var path = Outline(8, y, 734, 34, 16)) using (
                    var b = new SolidBrush(Theme.Current.Selection)) g.FillPath(b, path);
            Bitmap icon = null;
            if(Pack=="Native" && !e.Indexed && e.Path!=null)icon=CachedIcon(e.Path);
            if(e.Glyph==Bridge.Logo || e.Kind=="Obsidian" ||
               (e.Kind=="Application" && String.Equals(e.Name,"Obsidian",StringComparison.OrdinalIgnoreCase)))
                g.DrawImage(ObsidianLogo.Value,IconBox(i));
            else if (e.Clip != null && e.Clip.Thumb != null)
            {
                var img = e.Clip.Thumb;
                int size = Px(28), w = Math.Max(1, size * img.Width / Math.Max(img.Width, img.Height)),
                    h = Math.Max(1, size * img.Height / Math.Max(img.Width, img.Height));
                g.DrawImage(img, new Rectangle(Px(25) - w / 2, Px(y + 17) - h / 2, w, h));
            }
            else if (Pack == "Tiles" && (e.Kind == "Application" || e.Kind == "Command" || e.Kind == "File"))
            {
                Color[] palette = { Color.FromArgb(47, 93, 128), Color.FromArgb(115, 68, 105),
                                    Color.FromArgb(46, 100, 89), Color.FromArgb(135, 80, 52),
                                    Color.FromArgb(83, 78, 139) };
                int hash = 0;
                foreach (char c in e.Name)
                    hash = (hash * 31 + c) % palette.Length;
                using (var brush = new SolidBrush(palette[hash])) using (
                    var tile = Outline(14, y + 6, 22, 22, 9)) g.FillPath(brush, tile);
                if (e.Kind == "Command")
                    Text(g, e.Glyph, e.Glyph[0] >= 0xE000 && e.Glyph[0] <= 0xF8FF ? Icons : Emoji,
                         Color.White, 10, y, 30, 34, true);
                else
                    Text(g, e.Name.Substring(0, 1).ToUpperInvariant(), Normal, Color.White, 10, y, 30, 34,
                         true);
            }
            else if (icon != null)
                g.DrawImage(icon, IconBox(i), 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel);
            else
            {
                string glyph = e.Glyph;
                if (Pack == "Mono" && e.Kind == "Application")
                {
                    using (var pen = new Pen(Ink, Math.Max(1, scale))) using (
                        var tile = Outline(15, y + 7, 20, 20, 9)) g.DrawPath(pen, tile);
                    glyph = e.Name.Substring(0, 1).ToUpperInvariant();
                }
                if (e.Kind == "Command" || e.Kind == "Application" || e.Kind == "File")
                {
                    switch (glyph)
                    {
                    case "□":
                        glyph = e.Kind == "Application" ? "\uECAA" : "\uE8A5";
                        break;
                    case "⚙":
                        glyph = "\uE713";
                        break;
                    case "↗":
                        glyph = "\uE8A7";
                        break;
                    case "⧉":
                        glyph = "\uE77F";
                        break;
                    case "↺":
                        glyph = "\uE7A7";
                        break;
                    case "▣":
                        glyph = "\uE8B7";
                        break;
                    case "↻":
                        glyph = "\uE72C";
                        break;
                    }
                }
                Text(g, glyph,
                     glyph[0] >= 0xE000 && glyph[0] <= 0xF8FF
                         ? Icons
                         : (Pack == "Mono" && e.Kind == "Application" ? Small : Emoji),
                     Pack == "Mono" ? Ink : Accent, 9, y, 32, 34, true);
            }
            if (e.Running)
                using (var dot = new SolidBrush(Accent))
                    g.FillEllipse(dot, Box(632, y + 14, 6, 6));
            int end = e.Key == "" ? 633 : Keys(g, e.Key, 629, y + 8);
            if (e.Swatch != null)
            {
                int x = 550;
                foreach (var c in new[] { e.Swatch.Background, e.Swatch.Selection, e.Swatch.Text, e.Swatch.Accent })
                {
                    var circle = Box(x, y + 11, 12, 12);
                    using (var fill = new SolidBrush(c)) g.FillEllipse(fill, circle);
                    using (var line = new Pen(Line)) g.DrawEllipse(line, circle);
                    x += 19;
                }
                end = 540;
            }
            Text(g, e.Pinned?"★ "+e.Name:e.Name, Normal, e.Kind == "Active" ? Accent : Ink, 42, y, end - 44, 34);
            Text(g, e.Kind, Small, e.Kind == "Application" || e.Kind == "Active" ? Accent : Muted, 645, y, 95, 34);
        }
        if (items.Count == 0)
            Text(g, "No results", Normal, Muted, 0, 50, W, bottom - 50, true);
        int edge = Keys(g, "Ctrl+K", 736, bottom + 15);
        Text(g, "Actions", Small, Ink, edge - 66, bottom + 7, 66, 34);
        edge -= 83;
        if (bind)
        {
            edge = Keys(g, "Ctrl+B", edge, bottom + 15);
            Text(g, "Set Hotkey", Small, Ink, edge - 92, bottom + 7, 92, 34);
            edge -= 96;
        }
        Text(g, message, Small, Muted, 15, bottom + 7, edge - 18, 34);
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfoIcon
    {
        public IntPtr handle;
        public int index;
        public uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string display;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, out FileInfoIcon info, uint size,
                                       uint flags);
    [DllImport("comctl32.dll")]
    static extern IntPtr ImageList_GetIcon(IntPtr list, int index, uint style);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern int SHGetImageList(int size,ref Guid iid,out IntPtr list);
    [DllImport("comctl32.dll")]
    static extern bool ImageList_GetIconSize(IntPtr list,out int width,out int height);
    static IntPtr ShellIcon(IntPtr list,int index,int pixels)
    {
        int w,h;
        if(pixels>32 && ImageList_GetIconSize(list,out w,out h) && pixels>w){
            // SHIL_EXTRALARGE avoids scaling a 32px primary-screen icon on a 4K secondary.
            IntPtr extra=IntPtr.Zero;
            try{
                Guid iid=new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                if(SHGetImageList(2,ref iid,out extra)==0 && extra!=IntPtr.Zero){
                    int ew,eh;
                    if(ImageList_GetIconSize(extra,out ew,out eh) && ew>w){
                        var large=ImageList_GetIcon(extra,index,1);
                        if(large!=IntPtr.Zero)return large;
                    }
                }
            }catch(EntryPointNotFoundException){}
            finally{if(extra!=IntPtr.Zero)Marshal.Release(extra);}
        }
        return ImageList_GetIcon(list,index,1);
    }
    internal static Bitmap LoadIcon(string path,int pixels=32)
    {
        // Read the base image from the shell list without shortcut overlays.
        try
        {
            FileInfoIcon info;
            IntPtr list =
                SHGetFileInfo(path, 0, out info, (uint)Marshal.SizeOf(typeof(FileInfoIcon)), 0x4000);
            if (list != IntPtr.Zero)
            {
                IntPtr h = ShellIcon(list,info.index,pixels);
                if (h != IntPtr.Zero)
                {
                    try
                    {
                        using (var icon = Icon.FromHandle(h)) return icon.ToBitmap();
                    }
                    finally
                    {
                        DestroyIcon(h);
                    }
                }
            }
        }
        catch (Exception)
        {
        }
        try
        {
            using (var icon = Icon.ExtractAssociatedIcon(path)) return icon == null ? null : icon.ToBitmap();
        }
        catch (Exception)
        {
            return null;
        }
    }
    public void Dispose()
    {
        TrimIcons(0);
        foreach (var f in new[] { Normal, Small, Title, Icons, Emoji })
            f.Dispose();
    }
}

// Keep the first few milliseconds of a long countdown out of GDI+ DrawArc.
// Quantize the ring to distinct vertices and use an ellipse at completion.
internal static class PomoRing
{
    internal static int Steps(float fraction)
    {
        if(float.IsNaN(fraction) || fraction<=0)return 0;
        return fraction>=1 ? 72 : (int)(72*fraction);
    }
    internal static void Paint(Graphics g, float scale, float fraction, Color accent)
    {
        int steps=Steps(fraction);
        float r=12*scale, x=35*scale, y=36*scale;
        using(var pen=new Pen(Color.FromArgb(74,74,74),Math.Max(1f,3*scale))) {
            g.DrawEllipse(pen,x-r,y-r,2*r,2*r);
            if(steps==0)return;
            pen.Color=accent;
            if(steps==72) { g.DrawEllipse(pen,x-r,y-r,2*r,2*r); return; }
            var points=new PointF[steps+1];
            for(int i=0;i<=steps;i++) {
                double angle=i*Math.PI/36;
                points[i]=new PointF(x+r*(float)Math.Sin(angle),y-r*(float)Math.Cos(angle));
            }
            pen.LineJoin=LineJoin.Round;
            g.DrawLines(pen,points);
        }
    }
}
