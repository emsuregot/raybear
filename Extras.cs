using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
partial class Launcher
{
    Timer pulse = new Timer { Interval = 1000 };
    List<BearReminder> reminders = new List<BearReminder>();
    string reminderFile = Path.Combine(home, "reminders.json");
    int ticks;
    bool expanded;
    ulong lastIdle, lastTotal;
    Entry cpu;
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool LockWorkStation();
    void InitExtras()
    {
        art.Pack = opt.IconPack;
        try
        {
            if (File.Exists(reminderFile))
                reminders = json.Deserialize<List<BearReminder>>(File.ReadAllText(reminderFile)) ?? reminders;
        }
        catch (Exception ex)
        {
            Startup.Trace(ex.Message);
        }
        reminders.RemoveAll(r => r == null || r.Due < 1 || r.Due > DateTime.MaxValue.Ticks ||
                                 String.IsNullOrEmpty(r.Message));
        pulse.Tick += delegate
        {
            long now=DateTime.UtcNow.Ticks;
            var due=reminders.Count!=0 && opt.On("Reminders") ? reminders.FindAll(r=>r.Due<=now) : null;
            if (due!=null && due.Count > 0)
            {
                foreach (var r in due)
                    reminders.Remove(r);
                Save(reminderFile, reminders);
                Alert(due);
                UpdatePulse();
            }
            if (!Visible)
                return;
            if (page == "CPU usage")
                UpdateCpu();
            if (opt.Indicators && source == root && art.VisibleRows > 0 && ++ticks % 3 == 0)
                RefreshRunning();
        };
        VisibleChanged += delegate { UpdatePulse(); };
        UpdatePulse();
    }
    void UpdatePulse(){pulse.Enabled=(Visible && (page=="CPU usage" || (opt.Indicators && source==root && art.VisibleRows>0))) || (opt.On("Reminders") && reminders.Count>0);}
    void RefreshRunning()
    {
        if(!opt.Indicators)return;
        var open=WindowsList();
        bool changed = false;
        foreach (var e in root.Where(e => e.Kind == "Application")) {
            bool running = open.Any(w => Catalog.SameApp(e.Name, w.App, w.Title));
            if (e.Running != running) { e.Running = running; changed = true; }
        }
        if (changed) Invalidate();
    }
    void ResizePanel()
    {
        art.VisibleRows =
            Metrics.Rows(opt.Compact, source == root && input.TextLength == 0 && !expanded, shown.Count);
        int height = Px(art.PanelHeight);
        if (ClientSize.Height == height)
            return;
        ClientSize = new Size(Px(750), height);
        using (var border = PanelArt.Round(0, 0, Width, Height, Px(24))) Region = new Region(border);
        if (Visible)
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            if (Bottom > work.Bottom)
                Top = Math.Max(work.Top, work.Bottom - Height);
        }
    }
    void Compact()
    {
        opt.Compact = !opt.Compact;
        Save(config, opt);
        Open(false);
    }
    void Indicators()
    {
        opt.Indicators = !opt.Indicators;UpdatePulse();
        if(!opt.Indicators)foreach(var e in root)e.Running=false;
        Save(config, opt);
        RefreshRunning();
        Open(false);
        Notice(opt.Indicators ? "Running dots on" : "Running dots off");
    }
    void Packs()
    {
        var names = new[] { "Native", "Mono", "Tiles" };
        Push(names
                 .Select(n => new Entry(n + (n == opt.IconPack ? "  ✓" : ""),
                                        () =>
                                        {
                                            art.Pack = opt.IconPack = n;
                                            Save(config, opt);
                                            Open(false);
                                        },
                                        "\uE790", "Icon pack"))
                 .ToList(),
             "choose icon pack");
    }
    void Extras()
    {
        Add("appearance:effects", "\uE790", AppearanceSettings, "transparent transparency acrylic mica blur");
        Add("appearance:themes", "\uE790", PickTheme, "themes theme palette import css colors");
        Add("appearance:compact", "\uE740", Compact, "compact mode");
        Add("appearance:icons", "\uE790", Packs, "icon packs");
        Add("appearance:running", "\uE9D9", Indicators, "running indicators");
        Add("sys:cpu", "\uE9D9", CpuPanel, "cpu usage performance");
        foreach (string action in new[] { "lock", "sleep", "shutdown", "restart" })
        {
            Add("sys:" + action,
                action == "lock"      ? "\uE72E"
                : action == "sleep"   ? "\uE708"
                : action == "restart" ? "\uE777"
                                      : "\uE7E8",
                () => Power(action), "system power " + action);
        }
        Add("reminders:list", "\uE823", ReminderList, "pending timers cancel");
        Add("!remind", "\uEA8F",
            () =>
            {
                input.Text = opt.Display("!remind ");
                input.SelectionStart = input.TextLength;
            },
            "timer reminder");
        Add("clipboard:images", "\uE91B",
            () =>
            {
                opt.Images = !opt.Images;
                Save(config, opt);
                foreach (var c in clips.Where(t => t.Png != null).ToList())
                {
                    c.Release();
                    clips.Remove(c);
                }
                Notice(opt.Images ? (opt.History ? "Images on" : "Enable clipboard history first")
                                  : "Image history off and cleared");
            },
            "toggle image capture");
    }
    void CpuPanel()
    {
        lastTotal = lastIdle = 0;
        cpu = new Entry("Measuring…", () => Copy(cpu.Name, false), "\uE9D9", "Live");
        Push(new List<Entry> { cpu,
                               new Entry(Environment.ProcessorCount + " logical processors", GoBack,
                                         "\uE950", "CPU"),
                               new Entry("Task Manager", () => Start("taskmgr.exe"), "\uE9D9") },
             "CPU usage");
        UpdateCpu();
    }
    void UpdateCpu()
    {
        ulong idle, kernel, user;
        if (!GetSystemTimes(out idle, out kernel, out user))
        {
            cpu.Name = "CPU reading unavailable";
            Invalidate();
            return;
        }
        ulong total = kernel + user;
        if (lastTotal > 0 && total > lastTotal && idle >= lastIdle)
        {
            cpu.Name = "CPU   " + Metrics.Cpu(idle - lastIdle, total - lastTotal).ToString("0.0") + "%";
            Invalidate();
        }
        lastIdle = idle;
        lastTotal = total;
    }
    void Power(string action)
    {
        if (action == "lock")
        {
            if (!LockWorkStation())
                throw new InvalidOperationException("Windows could not lock");
            Hide();
            return;
        }
        Push(new List<Entry> { new Entry("Cancel", GoBack, "←", "Back"),
                               new Entry(
                                   "Confirm " + action + " · save your work first",
                                   () =>
                                   {
                                       Hide();
                                       if (action == "sleep")
                                       {
                                           if (!Application.SetSuspendState(PowerState.Suspend, false, false))
                                               throw new InvalidOperationException("Sleep is unavailable");
                                       }
                                       else
                                           Start(Path.Combine(Environment.SystemDirectory, "shutdown.exe"),
                                                 action == "shutdown" ? "/s /t 0" : "/r /t 0");
                                   },
                                   "\uE7E8", "Confirm") },
             "confirm " + action);
    }
    bool ReminderQuery(string q)
    {
        if (!q.StartsWith("!remind", StringComparison.OrdinalIgnoreCase))
            return false;
        shown.Clear();
        var parsed = BearReminder.Parse(q, DateTime.UtcNow);
        if (parsed == null)
        {
            shown.Add(new Entry("Try "+opt.Prefix+"remind 15m or "+opt.Prefix+"remind 1h Take a break",
                                () =>
                                {
                                    input.Text = opt.Display("!remind 15m");
                                    input.SelectionStart = input.TextLength;
                                },
                                "\uEA8F", "Example"));
            shown.Add(new Entry("View pending reminders", ReminderList, "\uE823", "List"));
        }
        else
            shown.Add(new Entry("Set · " + parsed.LocalTime() + " · " + parsed.Message,
                                () =>
                                {
                                    var reminder = BearReminder.Parse(q, DateTime.UtcNow);
                                    if (reminder == null)
                                        return;
                                    reminders.Add(reminder);UpdatePulse();
                                    if (!Save(reminderFile, reminders))
                                    {
                                        reminders.Remove(reminder);
                                        return;
                                    }
                                    Hide();
                                    // Keep scheduling silent. Only the due reminder should play audio.
                                },
                                "\uEA8F", "Reminder"));
        return true;
    }
    void ReminderList()
    {
        var entries =
            reminders.OrderBy(x => x.Due)
                .Select(r => new Entry(r.LocalTime() + " · " + r.Message,
                                       () =>
                                       {
                                           Push(new List<Entry> { new Entry("Keep reminder", GoBack, "←"),
                                                                  new Entry("Cancel reminder",
                                                                            () =>
                                                                            {
                                                                                reminders.Remove(r);
                                                                                UpdatePulse();
                                                                                Save(reminderFile, reminders);
                                                                                GoBack();
                                                                                GoBack();
                                                                                ReminderList();
                                                                            },
                                                                            "×") },
                                                "manage reminder");
                                       },
                                       "\uE823", "Pending"))
                .ToList();
        if (entries.Count == 0)
            entries.Add(new Entry("No pending reminders", GoBack, "←", "Back"));
        Push(entries, "pending reminders");
    }
    ReminderPopup activeReminder;
    void Alert(List<BearReminder> due)
    {
        string message = string.Join(Environment.NewLine, due.Select(r => r.Message));
        if (activeReminder == null || activeReminder.IsDisposed)
        {
            activeReminder = new ReminderPopup(message, Icon, Theme.Current.EffectiveFont(opt.Font));
            activeReminder.FormClosed += delegate { activeReminder = null; };
            activeReminder.Show();
        }
        else
        {
            activeReminder.AddMessage(message);
        }
        if (opt.Sounds) NotificationSound.Play();
    }
    void ClearClips()
    {
        foreach (var clip in clips)
            clip.Release();
        clips.Clear();
    }
    void AddClip(ClipItem c)
    {
        if (c == null)
            return;
        foreach (var old in clips
                     .Where(x => x.Text == c.Text &&
                                 ((x.Png == null && c.Png == null) ||
                                  (x.Png != null && c.Png != null && x.Png.Length == c.Png.Length &&
                                   x.Png.SequenceEqual(c.Png))))
                     .ToList())
        {
            old.Release();
            clips.Remove(old);
        }
        clips.Insert(0, c);
        while (clips.Count > 50 || clips.Sum(x => x.Png == null ? 0L : x.Png.LongLength) > 48L * 1024 * 1024)
        {
            var old = clips.Last();
            old.Release();
            clips.Remove(old);
        }
    }
    void CopyEntry(Entry e)
    {
        if (e.Clip != null)
            RestoreClip(e.Clip, false);
        else
            Copy(e.Data ?? e.Path ?? e.Name, false);
    }
    void RestoreClip(ClipItem c, bool paste)
    {
        if (!clips.Contains(c))
        {
            Notice("Clipboard item expired");
            return;
        }
        if (c.Png == null)
        {
            Copy(c.Text, paste);
            return;
        }
        using (var ms = new MemoryStream(c.Png)) using (var image = new Bitmap(ms))
        {
            var data = new DataObject();
            data.SetImage(image);
            data.SetData("PNG", false, new MemoryStream(c.Png));
            Clipboard.SetDataObject(data, true, 5, 40);
        }
        if (paste)
            Later(() => Native.Chord(Keys.ControlKey, Keys.V), true);
        else
            Hide();
    }
}
class ReminderPopup : Form
{
    readonly Timer motion = new Timer { Interval = 15 };
    readonly Stopwatch clock = new Stopwatch();
    readonly Font body, caption;
    readonly Rectangle work;
    readonly float scale;
    readonly Color accent = Theme.Current.Accent;
    readonly Button dismiss;
    string message;
    Rectangle viewport, track, thumb;
    int count = 1, scroll, limit, dragY, dragStart;
    bool dragging, leaving;
    int P(int n) { return (int)Math.Round(n * scale); }
    protected override bool ShowWithoutActivation { get { return true; } }

    public ReminderPopup(string text, Icon icon, string family)
    {
        Icon = icon;
        Text = "raybear · Reminder";
        message = text;
        AccessibleName = Text;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = DoubleBuffered = KeyPreview = true;
        BackColor = Color.Black;
        work = Screen.FromPoint(Cursor.Position).WorkingArea;
        using (var g = CreateGraphics())
            scale = Math.Min(g.DpiX / 96f, Math.Min(work.Width / 410f, work.Height / 250f));
        body = ThemeFonts.Face(family, P(15));
        caption = ThemeFonts.Face(family, P(12));
        dismiss = new Button { AccessibleName = "Dismiss reminders", TabStop = false,
            FlatStyle = FlatStyle.Flat, BackColor = Color.Black, Cursor = Cursors.Hand };
        dismiss.FlatAppearance.BorderSize = 0;
        dismiss.FlatAppearance.MouseOverBackColor = dismiss.FlatAppearance.MouseDownBackColor = Color.Black;
        dismiss.Paint += delegate(object sender, PaintEventArgs e) {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool hover = dismiss.ClientRectangle.Contains(dismiss.PointToClient(Cursor.Position));
            using (var brush = new SolidBrush(hover ? Color.FromArgb(57,57,57) : Color.FromArgb(29,29,29)))
                g.FillEllipse(brush,P(5),P(5),P(24),P(24));
            using (var pen = new Pen(hover ? Color.White : Color.Silver,1.5f * scale)) {
                g.DrawLine(pen,P(13),P(13),P(21),P(21));
                g.DrawLine(pen,P(21),P(13),P(13),P(21));
            }
        };
        dismiss.Click += delegate { Dismiss(); };
        Controls.Add(dismiss);
        motion.Tick += delegate { Animate(); };
        LayoutBar();
        if (SystemInformation.IsMenuAnimationEnabled) Opacity = 0;
    }
    void LayoutBar()
    {
        AccessibleDescription = message;
        int width = P(388), textWidth = width - P(128);
        int height;
        using (var g = CreateGraphics())
            height = (int)Math.Ceiling(g.MeasureString(message,body,textWidth).Height) + P(2);
        viewport = new Rectangle(P(62), P(34), textWidth, Math.Min(height,P(136)));
        ClientSize = new Size(width, Math.Max(P(72),viewport.Bottom + P(15)));
        Location = new Point(work.Left + (work.Width - Width)/2, work.Top + P(14));
        dismiss.Bounds = new Rectangle(Width-P(48),P(19),P(34),P(34));
        track = new Rectangle(viewport.Right+P(3),viewport.Top,P(10),viewport.Height);
        limit = height - viewport.Height;
        scroll = 0;
        dragging = Capture = false;
        Shape(0);
        Invalidate();
    }
    void Shape(int inset)
    {
        using (var path = PanelArt.Round(inset,0,Width-2*inset,Height,P(72)))
            Region = new Region(path);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (Opacity < 1) { clock.Restart(); motion.Start(); Animate(); }
    }
    void Animate()
    {
        double t = Math.Min(1, clock.Elapsed.TotalMilliseconds / (leaving ? 140 : 260));
        double progress = leaving ? 1-t*t : 1-Math.Pow(1-t,3);
        if (t >= 1) {
            motion.Stop();
            if (leaving) { Close(); return; }
        }
        Shape((int)(P(114)*(1-progress)));
        Opacity = progress;
        Top = work.Top + (int)(P(14)*progress);
    }
    void Dismiss()
    {
        if (leaving) return;
        if (!SystemInformation.IsMenuAnimationEnabled) { Close(); return; }
        leaving = true;
        clock.Restart();
        motion.Start();
    }
    public void AddMessage(string text)
    {
        motion.Stop();
        leaving = false;
        Opacity = 1;
        message = text + Environment.NewLine + Environment.NewLine + message;
        count++;
        LayoutBar();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var path = PanelArt.Round(1,1,Width-2,Height-2,P(72)-2))
        using (var edge = new Pen(Color.FromArgb(54,54,54),scale))
            g.DrawPath(edge,path);
        using (var tint = new SolidBrush(Color.FromArgb(36,accent)))
        using (var ink = new SolidBrush(accent))
        using (var pen = new Pen(accent,1.8f*scale)) {
            g.FillEllipse(tint,P(16),P(17),P(38),P(38));
            pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
            g.DrawEllipse(pen,P(26),P(28),P(18),P(18));
            g.DrawLine(pen,P(33),P(24),P(37),P(24));
            g.DrawLine(pen,P(42),P(30),P(44),P(28));
            g.DrawLine(pen,P(35),P(37),P(38),P(32));
            g.DrawString(count == 1 ? "Reminder" : "Reminders · " + count,caption,ink,P(62),P(15));
        }
        var state = g.Save();
        g.SetClip(viewport);
        g.DrawString(message,body,Brushes.White,new RectangleF(viewport.X,viewport.Y-scroll,
                     viewport.Width,viewport.Height+limit));
        g.Restore(state);
        if (limit > 0) {
            int h = Math.Max(P(18),(int)(track.Height*(double)track.Height/(track.Height+limit)));
            thumb = new Rectangle(track.X+P(3),track.Y+(int)((double)scroll*(track.Height-h)/limit),P(3),h);
            using (var path = PanelArt.Round(thumb.X,thumb.Y,thumb.Width,h,thumb.Width))
                g.FillPath(Brushes.DimGray,path);
        }
    }
    void ScrollTo(int offset) { scroll = Math.Max(0,Math.Min(limit,offset)); Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollTo(scroll - e.Delta*P(42)/120);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || limit == 0 || !track.Contains(e.Location)) return;
        if (e.Y < thumb.Top || e.Y >= thumb.Bottom) {
            ScrollTo(scroll + (e.Y < thumb.Top ? -1 : 1)*(viewport.Height-P(20)));
            return;
        }
        dragY = e.Y;
        dragStart = scroll;
        dragging = Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging && Capture)
            ScrollTo(dragStart + (int)((e.Y-dragY)*(double)limit/Math.Max(1,track.Height-thumb.Height)));
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        dragging = Capture = false;
        base.OnMouseUp(e);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter) { e.Handled = true; Dismiss(); }
        else if (e.KeyCode == Keys.PageDown || e.KeyCode == Keys.PageUp) {
            e.Handled = true;
            ScrollTo(scroll + (e.KeyCode == Keys.PageDown ? 1 : -1)*(viewport.Height-P(20)));
        }
        else base.OnKeyDown(e);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { motion.Dispose(); body.Dispose(); caption.Dispose(); }
        base.Dispose(disposing);
    }
}
