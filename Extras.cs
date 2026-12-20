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
                                    Notice("Reminder set for " + reminder.LocalTime());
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
    void Alert(List<BearReminder> due)
    {
        string message = string.Join(Environment.NewLine, due.Select(r => r.Message));
        try
        {
            tray.ShowBalloonTip(6000, "raybear · Reminder",
                                message.Substring(0, Math.Min(220, message.Length)), ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
        if(opt.Sounds)NotificationSound.Play();
        var popup = new ReminderPopup(message, Icon);
        popup.Show();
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
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    public ReminderPopup(string message, Icon icon)
    {
        Icon = icon;
        Text = "raybear · Reminder";
        ShowInTaskbar = true;
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        BackColor = Theme.Current.Background;
        ForeColor = Theme.Current.Text;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(368, 164);
        var work = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(work.Right - Width - 16, work.Bottom - Height - 16);
        var label = new TextBox { Multiline = true,
                                  ReadOnly = true,
                                  BorderStyle = BorderStyle.None,
                                  BackColor = BackColor,
                                  ForeColor = Theme.Current.Text,
                                  Font = new Font("Segoe UI", 11),
                                  Text = message,
                                  ScrollBars = ScrollBars.Vertical,
                                  Bounds = new Rectangle(16, 16, 338, 87) };
        var dismiss = new Button { Text = "Dismiss", BackColor = Theme.Current.Selection,
                                   FlatStyle = FlatStyle.Flat, Bounds = new Rectangle(246, 114, 106, 34) };
        dismiss.Click += delegate
        {
            Close();
        };
        Controls.Add(label);
        Controls.Add(dismiss);
    }
}
