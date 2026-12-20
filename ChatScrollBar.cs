using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Clip the system scroll strip outside the text viewport. Keeping it allocated
// avoids a change in line width the moment a response exceeds one screen.
sealed class ChatScrollBar : Control
{
    const int WM_SETREDRAW = 11, WM_VSCROLL = 0x115, SB_BOTTOM = 7, EM_SETSCROLLPOS = 0x04DE;
    [StructLayout(LayoutKind.Sequential)]
    struct Info
    {
        public int size, mask, min, max, page, pos, track;
    }
    [DllImport("user32.dll")]
    static extern bool GetScrollInfo(IntPtr window, int bar, ref Info info);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", EntryPoint="SendMessageW")]
    static extern IntPtr SetPoint(IntPtr window, int msg, IntPtr w, ref Point point);

    readonly RichTextBox box;
    readonly Panel clip = new Panel { BackColor = Theme.Current.Background, TabStop = false };
    bool hot, dragging, updating;
    int grab;
    public ChatScrollBar(Control owner, RichTextBox transcript)
    {
        box = transcript;
        box.ScrollBars = RichTextBoxScrollBars.ForcedVertical;
        box.WordWrap = true;
        clip.Controls.Add(box);
        owner.Controls.Add(clip);
        owner.Controls.Add(this);
        TabStop = false;
        BackColor = Theme.Current.Background;
        DoubleBuffered = true;
        box.VScroll += delegate { if (!updating) Invalidate(); };
        box.TextChanged += delegate { if (!updating) Invalidate(); };
        box.HandleCreated += delegate { Fit(); };
    }
    public void ApplyPalette()
    {
        BackColor = clip.BackColor = Theme.Current.Background;
        Invalidate();
    }
    void Fit()
    {
        if (clip.Width < 1 || !box.IsHandleCreated) return;
        int extra = Math.Max(0, box.Width - box.ClientSize.Width);
        box.SetBounds(0, 0, clip.Width + Math.Max(extra,SystemInformation.VerticalScrollBarWidth), clip.Height);
    }
    public void Arrange(Rectangle area, int gutter)
    {
        Rectangle viewport = new Rectangle(area.X, area.Y, area.Width-gutter, area.Height);
        if (clip.Bounds == viewport) return;
        bool end = box.IsHandleCreated && Read().Follow(box.SelectionLength > 0);
        SetBounds(viewport.Right, area.Y, gutter, area.Height);
        clip.Bounds = viewport;
        Fit();
        if (end) BottomOfChat();
        Invalidate();
    }
    ChatScroll Read()
    {
        Info i = new Info { size = Marshal.SizeOf(typeof(Info)), mask = 7 };
        if (!box.IsHandleCreated || !GetScrollInfo(box.Handle, 1, ref i) || i.page <= 0)
            return new ChatScroll();
        return new ChatScroll(i.max - i.min + 1, i.page, i.pos - i.min, Height, Width*2);
    }
    void BottomOfChat()
    {
        SendMessage(box.Handle, WM_VSCROLL, (IntPtr)SB_BOTTOM, IntPtr.Zero);
    }
    void Scroll(int y)
    {
        Point p = new Point(0, y);
        SetPoint(box.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref p);
        Invalidate();
    }
    public void Append(Action write, bool newQuestion)
    {
        ChatScroll before = Read();
        int start = box.SelectionStart, length = box.SelectionLength;
        bool follow = newQuestion || before.Follow(length > 0 || dragging || box.Capture);
        // RichEdit can move its viewport while AppendText moves the selection.
        // Expose only the final position for each batch.
        updating = true;
        SendMessage(box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        try
        {
            write();
            if (!follow)
            {
                box.Select(start, length);
                Scroll(before.Position);
            }
            else BottomOfChat();
        }
        finally
        {
            SendMessage(box.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            updating = false;
            box.Invalidate();
            Invalidate();
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Current.Background);
        var s = Read();
        if (s.Length == 0) return;
        int w = Math.Max(3, Width * (hot || dragging ? 5 : 3) / 10);
        Color thumb = hot || dragging ? Theme.Current.Accent : Theme.Current.Scrollbar;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var b = new SolidBrush(thumb))
        using (var path = PanelArt.Round((Width-w)/2, s.Top, w, s.Length, w))
            e.Graphics.FillPath(b, path);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        var s = Read();
        if (e.Button != MouseButtons.Left || s.Length == 0) return;
        grab = e.Y >= s.Top && e.Y < s.Top+s.Length ? e.Y-s.Top : s.Length/2;
        dragging = Capture = true;
        Scroll(s.Target(e.Y-grab));
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging) Scroll(Read().Target(e.Y-grab));
    }
    protected override void OnMouseUp(MouseEventArgs e) { Capture = false; }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) { dragging = false; Invalidate(); }
    }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        SendMessage(box.Handle, 0x020A, (IntPtr)(e.Delta << 16), IntPtr.Zero);
        Invalidate();
    }
}
