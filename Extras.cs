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
            TickPomo();
            long now=DateTime.UtcNow.Ticks;
            if(awake && caffeineUntil>0 && now>=caffeineUntil) ChangeCaffeine(false,0);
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
    void UpdatePulse(){pulse.Enabled=(pomo.Active && !pomo.Paused) || (awake && caffeineUntil>0) || (Visible && (page=="CPU usage" || (opt.Indicators && source==root && art.VisibleRows>0))) || (opt.On("Reminders") && reminders.Count>0);}
    bool runningBusy,runningPending;
    async void RefreshRunning()
    {
        if(!Visible || !opt.Indicators || source!=root || art.VisibleRows==0)return;
        if(runningBusy){runningPending=true;return;}
        var apps=root.Where(e=>e.Kind=="Application").ToArray();
        if(apps.Length==0)return;
        runningBusy=true;
        try{
            var states=await System.Threading.Tasks.Task.Run(delegate{
                var open=WindowsList().Select(w=>new {Process=w.App.ToLowerInvariant(),w.Title}).ToArray();
                return apps.Select(e=>{
                    string label=Catalog.Label(e.Name).ToLowerInvariant();
                    return open.Any(w=>Catalog.MatchesRunning(label,w.Process,w.Title));
                }).ToArray();
            });
            if(IsDisposed || Disposing || !opt.Indicators)return;
            bool changed=false;
            for(int i=0;i<apps.Length;i++){
                if(apps[i].Running==states[i])continue;
                apps[i].Running=states[i];changed=true;
            }
            if(changed && Visible && source==root)Invalidate();
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
        finally{
            runningBusy=false;
            if(runningPending && !IsDisposed && !Disposing){runningPending=false;RefreshRunning();}
        }
    }
    void ResizePanel()
    {
        art.VisibleRows =
            dictionaryOpen?8:previewItem!=null?11:Metrics.Rows(opt.Compact, source == root && input.TextLength == 0 && !expanded, shown.Count);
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
        if(!Save(config,opt)){opt.Compact=!opt.Compact;return;}
        Open(false);
    }
    void Indicators()
    {
        opt.Indicators = !opt.Indicators;
        if(!Save(config,opt)){opt.Indicators=!opt.Indicators;return;}
        UpdatePulse();
        if(!opt.Indicators)foreach(var e in root)e.Running=false;
        RefreshRunning();
        Open(false);
        Notice(opt.Indicators ? "Running dots on" : "Running dots off",false);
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
                if(!Save(config,opt)){opt.Images=!opt.Images;return;}
                foreach (var c in clips.Where(t => t.Png != null).ToList())
                {
                    c.Release();
                    clips.Remove(c);
                }
                Notice(opt.Images ? (opt.History ? "Images on" : "Enable clipboard history first")
                                  : "Image history off and cleared",false);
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
                                    ConfirmReminder(reminder,q);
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
    ReminderPopup activeReminder,confirmation;
    async void ConfirmReminder(BearReminder reminder,string query)
    {
        if(confirmation!=null)confirmation.Close();
        if(activeReminder!=null){
            activeReminder.AddMessage("Reminder set · "+reminder.LocalTime()+" · "+reminder.Confirmation(query));return;
        }
        var popup=new ReminderPopup(reminder.Confirmation(query),Icon,Theme.Current.EffectiveFont(opt.Font),
            confirmationTitle:"Reminder set · "+new DateTime(reminder.Due,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss"));
        confirmation=popup;
        popup.FormClosed+=delegate{if(confirmation==popup){confirmation=null;RefreshPomo();}};
        CloseCaffeineBar();
        if(playingBar!=null)playingBar.Close();
        if(pomoBar!=null)pomoBar.Hide();
        popup.Show();
        await System.Threading.Tasks.Task.Delay(3800);
        if(confirmation==popup && !popup.IsDisposed)popup.Dismiss();
    }
    void Alert(List<BearReminder> due)
    {
        if(confirmation!=null)confirmation.Close();
        if(pomoBar!=null)pomoBar.Hide();
        BarEvent("Reminder · "+due.Count+" due");
        string message = string.Join(Environment.NewLine, due.Select(r => r.Message));
        CloseCaffeineBar();
        if (playingBar!=null) playingBar.Close();
        if (activeReminder == null || activeReminder.IsDisposed)
        {
            activeReminder = new ReminderPopup(message, Icon, Theme.Current.EffectiveFont(opt.Font));
            activeReminder.FormClosed += delegate { activeReminder = null; RefreshPomo(); };
            RefreshPomo(); activeReminder.Show();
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
    const TextFormatFlags BaseText = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                     TextFormatFlags.PreserveGraphicsClipping;
    const TextFormatFlags BodyText = BaseText | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
    readonly Rectangle work;
    readonly float scale;
    readonly Color accent = Theme.Current.Accent;
    readonly Button dismiss;
    string message;
    Rectangle viewport, track, thumb;
    int count = 1, scroll, limit, dragY, dragStart;
    bool dragging, leaving, simplePomo;
    double exitFrom=1;
    Rectangle lastShape;
    internal bool IsLeaving { get { return leaving; } }
    int P(int n) { return (int)Math.Round(n * scale); }
    protected override bool ShowWithoutActivation { get { return true; } }

    readonly Action pomoAction;
    string pomoTitle,confirmationTitle;
    float pomoFraction;
    public void SetPomodoro(string heading,string text,float fraction)
    {
        pomoTitle=heading;
        message=text;
        pomoFraction=Math.Max(0,Math.Min(1,fraction));
        AccessibleDescription=heading+" "+text;
        Invalidate();
    }
    readonly string caffeine;
    readonly string artist;
    readonly Bitmap cover;
    public ReminderPopup(string text, Icon icon, string family, string performer=null, Bitmap artwork=null, string caffeineLabel=null, Action pomoClick=null,string confirmationTitle=null)
    {
        Icon = icon;
        artist=performer;
        cover=artwork;
        caffeine=caffeineLabel;
        pomoAction=pomoClick;
        this.confirmationTitle=confirmationTitle;
        Text = pomoClick!=null ? "raybear · Pomodoro" : caffeine!=null ? "raybear · "+caffeine : artist==null ? "raybear · Reminder" : "raybear · Now Playing";
        message = text;
        AccessibleName = Text;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = DoubleBuffered = KeyPreview = true;
        BackColor = Color.Black;
        work = Screen.FromPoint(Cursor.Position).WorkingArea;
        scale = Math.Min(Native.DisplayScale(work), Math.Min(work.Width / 410f, work.Height / 250f));
        body = ThemeFonts.Face(family, P(16));
        caption = ThemeFonts.Face(family, P(14));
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
        if(pomoAction!=null) {
            dismiss.AccessibleName="Hide Pomodoro";
            Cursor=Cursors.Hand;
            MouseClick+=delegate(object sender, MouseEventArgs e) { if(e.Button==MouseButtons.Left)pomoAction(); };
        }
        else if(caffeine!=null) dismiss.AccessibleName="Dismiss caffeine status";
        else if(artist!=null) dismiss.AccessibleName="Dismiss Now Playing";
        Controls.Add(dismiss);
        motion.Tick += delegate { Animate(); };
        LayoutBar();
        if (SystemInformation.IsMenuAnimationEnabled) Opacity = 0;
    }
    void LayoutBar()
    {
        if(artist!=null) {
            AccessibleDescription=message+" "+artist;
            ClientSize=new Size(P(406),P(88));
            Location=new Point(work.Left+(work.Width-Width)/2,work.Top+P(14));
            dismiss.Bounds=new Rectangle(Width-P(48),P(27),P(34),P(34));
            Shape(0);
            return;
        }
        AccessibleDescription = message;
        if(pomoAction!=null) {
            ClientSize=new Size(P(316),P(76));
            Location=new Point(work.Left+(work.Width-Width)/2,work.Top+P(14));
            dismiss.Bounds=new Rectangle(Width-P(48),P(21),P(34),P(34));
            Shape(0);
            return;
        }
        int width = P(388), textWidth = width - P(128);
        int height, top;
        using (var g = CreateGraphics())
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SystemDefault;
            var bounds = new Size(textWidth, Int32.MaxValue);
            int labelHeight = TextRenderer.MeasureText(g, "Reminder", caption, bounds,
                BaseText | TextFormatFlags.SingleLine).Height;
            top = Math.Max(P(35), P(14) + labelHeight + P(2));
            height = TextRenderer.MeasureText(g, message, body, bounds, BodyText).Height + P(2);
        }
        viewport = new Rectangle(P(64), top, textWidth, Math.Min(height,P(136)));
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
        var box=new Rectangle(inset,0,Width-2*inset,Height);
        if(box==lastShape)return;
        lastShape=box;
        using (var path = PanelArt.Round(inset,0,box.Width,Height,Math.Min(P(72),Math.Min(box.Width,Height))))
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
        double progress = BarLayout.Reveal(t,leaving)*(leaving?exitFrom:1);
        if (t >= 1) {
            motion.Stop();
            if (leaving) { Close(); return; }
        }
        Shape((int)(P(114)*(1-progress)));
        Opacity = progress;
        Top = work.Top + (int)(P(14)*progress);
    }
    public void Dismiss()
    {
        if (leaving) return;
        if (!SystemInformation.IsMenuAnimationEnabled) { Close(); return; }
        exitFrom=Opacity;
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
        if(pomoAction!=null) {
            if(!simplePomo) {
                try { PaintPomo(e.Graphics); return; }
                catch(Exception ex) {
                    if(!(ex is OutOfMemoryException || ex is ArgumentException || ex is ExternalException))throw;
                    simplePomo=true;
                    Startup.Trace("Pomodoro drawing fallback: "+ex);
                }
            }
            e.Graphics.Clear(Color.Black);
            TextRenderer.DrawText(e.Graphics,pomoTitle+"  "+message,SystemFonts.MessageBoxFont,
                new Rectangle(P(16),0,dismiss.Left-P(20),Height),Color.White,
                TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            return;
        }
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SystemDefault;
        using (var path = PanelArt.Round(1,1,Width-2,Height-2,P(72)-2))
        using (var edge = new Pen(Color.FromArgb(54,54,54),scale))
            g.DrawPath(edge,path);
        if(artist!=null) { PaintMusic(g); return; }
        using (var tint = new SolidBrush(Color.FromArgb(36,accent)))
        using (var pen = new Pen(accent,1.8f*scale)) {
            g.FillEllipse(tint,P(16),P(17),P(38),P(38));
            pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
            if(caffeine!=null) {
                g.DrawLine(pen,P(25),P(33),P(40),P(33));
                g.DrawLine(pen,P(25),P(33),P(25),P(37));
                g.DrawArc(pen,P(25),P(31),P(15),P(13),0,180);
                g.DrawLine(pen,P(40),P(33),P(40),P(37));
                g.DrawArc(pen,P(37),P(33),P(7),P(7),-90,180);
                g.DrawLine(pen,P(30),P(27),P(30),P(30));
                g.DrawLine(pen,P(35),P(26),P(35),P(29));
            } else {
            g.DrawEllipse(pen,P(26),P(28),P(18),P(18));
            g.DrawLine(pen,P(33),P(24),P(37),P(24));
            g.DrawLine(pen,P(42),P(30),P(44),P(28));
            g.DrawLine(pen,P(35),P(37),P(38),P(32));
            }
        }
        var title = new Rectangle(viewport.X, P(14), viewport.Width, viewport.Y - P(16));
        Color label = accent.GetBrightness() < 0.45f ? Color.Gainsboro : accent;
        TextRenderer.DrawText(g, pomoTitle ?? confirmationTitle ?? caffeine ?? (count == 1 ? "Reminder" : "Reminders · " + count), caption,
            title, label, BaseText | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis);
        var state = g.Save();
        g.SetClip(viewport, System.Drawing.Drawing2D.CombineMode.Intersect);
        var textBounds = new Rectangle(viewport.X, viewport.Y - scroll, viewport.Width, viewport.Height + limit);
        TextRenderer.DrawText(g, message, body, textBounds, Color.White, BodyText);
        g.Restore(state);
        if (limit > 0) {
            int h = Math.Max(P(18),(int)(track.Height*(double)track.Height/(track.Height+limit)));
            thumb = new Rectangle(track.X+P(3),track.Y+(int)((double)scroll*(track.Height-h)/limit),P(3),h);
            using (var path = PanelArt.Round(thumb.X,thumb.Y,thumb.Width,h,thumb.Width))
                g.FillPath(Brushes.DimGray,path);
        }
    }
    void PaintPomo(Graphics g)
    {
        g.Clear(Color.Black);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var path=PanelArt.Round(1,1,Width-2,Height-2,P(72)-2))
        using(var pen=new Pen(Color.FromArgb(54,54,54),scale))g.DrawPath(pen,path);
        PomoRing.Paint(g,scale,pomoFraction,accent);
        int left=P(62), width=dismiss.Left-left-P(6);
        var flags=BaseText|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g,pomoTitle??"Focus",caption,new Rectangle(left,P(13),width,P(22)),
            accent.GetBrightness()<0.45f?Color.Gainsboro:accent,flags);
        TextRenderer.DrawText(g,message,body,new Rectangle(left,P(35),width,P(26)),Color.White,flags);
    }
    void PaintMusic(Graphics g)
    {
        var tile=new Rectangle(P(19),P(16),P(56),P(56));
        var saved=g.Save();
        using(var path=PanelArt.Round(tile.X,tile.Y,tile.Width,tile.Height,P(14))) {
            g.SetClip(path,System.Drawing.Drawing2D.CombineMode.Intersect);
            if(cover!=null) {
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(cover,tile);
            } else {
                using(var tint=new SolidBrush(Color.FromArgb(48,accent))) g.FillRectangle(tint,tile);
                TextRenderer.DrawText(g,"♫",body,tile,Color.White,BaseText|TextFormatFlags.SingleLine|
                    TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            }
        }
        g.Restore(saved);
        var flags=BaseText|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        int x=P(87), w=dismiss.Left-x-P(7);
        var color=accent.GetBrightness()<0.45f ? Color.Gainsboro : accent;
        bool solo=String.IsNullOrWhiteSpace(artist);
        TextRenderer.DrawText(g,"Now Playing",caption,new Rectangle(x,P(solo?21:10),w,P(21)),color,flags);
        TextRenderer.DrawText(g,message,body,new Rectangle(x,P(solo?42:31),w,P(24)),Color.White,flags);
        if(!solo) TextRenderer.DrawText(g,artist,caption,new Rectangle(x,P(55),w,P(21)),Color.Silver,flags);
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
        if (disposing) { motion.Dispose(); body.Dispose(); caption.Dispose(); if(cover!=null) cover.Dispose(); }
        base.Dispose(disposing);
    }
}
