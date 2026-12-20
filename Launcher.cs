using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

partial class Launcher : Form
{
    static string home =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "raybear");
    string config = Path.Combine(home, "settings.json"), stats = Path.Combine(home, "usage.json");
    Options opt = Options.Fresh();
    Dictionary<string, Hit> usage = new Dictionary<string, Hit>();
    JavaScriptSerializer json = new JavaScriptSerializer();
    PanelArt art;
    TextBox input = new TextBox();
    Label hint = new Label();
    NotifyIcon tray;
    List<Entry> root = new List<Entry>(), source, shown = new List<Entry>();
    List<ClipItem> clips = new List<ClipItem>();
    Dictionary<int, Entry> bound = new Dictionary<int, Entry>();
    int selected, offset;
    float scale;
    string page = "search apps", status = "", shortcut;
    bool awake, loading;
    IntPtr previous;
    Entry binding;
    Stack<Action> back = new Stack<Action>();
    Timer delay = new Timer { Interval = 175 };
    bool stayOpen = true;
    bool painted;
    public void Reopen()
    {
        stayOpen = true;
        WindowState = FormWindowState.Normal;
        Open(false);
        BringToFront();
        Startup.Trace("Reopened");
    }
    protected override void SetVisibleCore(bool value)
    {
        if (!value)
            stayOpen = false;
        base.SetVisibleCore(value);
    }

    ToggleStates savedSwitches;
    bool Save(string file, object value)
    {
        try
        {
            File.WriteAllText(file + ".new", json.Serialize(value));
            if (File.Exists(file))
                File.Replace(file + ".new", file, null);
            else
                File.Move(file + ".new", file);
            if(file==config && ReferenceEquals(value,opt)) {
                var current=new ToggleStates(opt);
                bool? cue=current.CueSince(savedSwitches);
                savedSwitches=current;
                if(cue.HasValue)NotificationSound.Toggle(cue.Value);
            }
            return true;
        }
        catch (Exception ex)
        {
            Notice(ex.Message);
            return false;
        }
    }
    void Notice(string text, bool chime=true)
    {
        if (art != null && art.VisibleRows == 0 && Visible)
        {
            expanded = true;
            Filter();
        }
        status = text;
        Invalidate();
        if (String.IsNullOrWhiteSpace(text)) return;
        if(chime && opt.Sounds)NotificationSound.Play();
        if (!Visible && tray != null)
            tray.ShowBalloonTip(3000, "raybear", text, ToolTipIcon.Info);
    }
    public Launcher()
    {
        Directory.CreateDirectory(home);
        ImportPreferences();
        Startup.Trace("Loading preferences");
        if (File.Exists(config))
        {
            try
            {
                Options o = json.Deserialize<Options>(File.ReadAllText(config));
                if (o == null || o.Shortcuts == null || o.Aliases == null || o.Links == null ||
                    o.Launcher == null || o.ClipboardKey == null ||
                    o.Links.Any(x => String.IsNullOrEmpty(x.Value)))
                    throw new FormatException();
                o.Normalize(); opt = o;
            }
            catch
            {
                File.Copy(config, config + "." + DateTime.Now.Ticks + ".bak");
                status = "Invalid settings backed up. Defaults restored.";
                Save(config, opt);
            }
        }
        else
            Save(config, opt);
        savedSwitches=new ToggleStates(opt);
        try
        {
            usage = json.Deserialize<Dictionary<string, Hit>>(File.ReadAllText(stats)) ?? usage;
        }
        catch
        {
        }
        LoadTheme();
        Text = "raybear for Windows";
        Icon = SystemIcons.Application;
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        }
        catch (Exception ex)
        {
            Startup.Trace("Icon fallback " + ex.GetType().Name);
        }
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Theme.Current.Background;
        TopMost = true;
        ShowInTaskbar = true;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = CreateGraphics()) scale =
            Math.Min(g.DpiX / 96f, Math.Min(Screen.PrimaryScreen.WorkingArea.Width / 750f,
                                            Screen.PrimaryScreen.WorkingArea.Height / 474f));
        Startup.Trace("Preparing fonts");
        try
        {
            art = new PanelArt(Theme.Current.EffectiveFont(opt.Font), scale);
        }
        catch
        {
            art = new PanelArt("Consolas", scale);
        }
        ClientSize = new Size(Px(750), Px(474));
        using (var border = PanelArt.Round(0, 0, Width, Height, Px(24))) Region = new Region(border);
        input.Font = art.Title;
        input.ForeColor = art.Ink;
        input.BackColor = Theme.Current.Background;
        input.BorderStyle = BorderStyle.None;
        input.SetBounds(Px(16), (Px(50) - input.PreferredHeight) / 2, Px(716), input.PreferredHeight);
        input.MaxLength = 2048;
        hint.Font = input.Font;
        hint.ForeColor = art.Muted;
        hint.TextAlign = ContentAlignment.MiddleLeft;
        hint.SetBounds(Px(20), Px(10), Px(705), Px(30));
        hint.Click += delegate
        {
            input.Focus();
        };
        Controls.Add(input);
        Controls.Add(hint);
        hint.BringToFront();
        input.TextChanged += delegate
        {
            if (!loading)
                Filter();
        };
        input.MouseWheel += Wheel;
        MouseWheel += Wheel;
        Deactivate += delegate
        {
            if (Visible && !stayOpen)
            {
                binding = null;
                Hide();
            }
        };
        bool silent = Environment.GetCommandLineArgs().Contains("--hidden");
        if (silent)
            Location = new Point(-30000, -30000);
        else
        {
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2),
                                 area.Top + Math.Max(0, (area.Height - Height) / 3));
        }
        Shown += delegate
        {
            if (silent)
            {
                Hide();
            }
            else
            {
                Reopen();
                Refresh();
            }
            BeginInvoke(new Action(delegate {
                Startup.Trace("Registering keyboard shortcuts");
                BindKeys();
                Startup.Trace("Shortcut " + shortcut);
                if (!silent && !opt.Compact)
                    Notice("Ready · " + shortcut + " · Esc to hide");
                SyncClipboard();
                WindowAppearance.Apply(this, opt);
                Scan();
                InitUpdates();
            }));
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open raybear", null, delegate { Open(false); });
        menu.Items.Add("Settings", null, delegate {Open(false);Settings();});
        menu.Opening += delegate {
            foreach(ToolStripItem item in menu.Items)
                item.Available=!opt.Minimal || item.Text=="Open raybear" || item.Text=="Settings" || item.Text=="Quit" ||
                    (item.Text=="Clipboard history" && opt.History) || (item.Text=="Pending reminders" && opt.On("Reminders")) ||
                    (item.Text=="AI settings" && opt.AIEnabled);
        };
        menu.Items.Add("Clipboard history", null, delegate { Open(true); });
        menu.Items.Add("Pending reminders", null, delegate {
            Open(false);
            ReminderList();
        });
        menu.Items.Add("AI settings", null, delegate { ConfigureAI(); });
        aiSwitch = new ToolStripMenuItem();
        aiSwitch.Click += delegate
        {
            try
            {
                ToggleAI();
            }
            catch
            {
                Notice("Could not access AI credentials");
            }
        };
        menu.Items.Add(aiSwitch);
        menu.Items.Add("Edit settings", null, delegate { Edit(); });
        menu.Items.Add("Restart", null, delegate { Restart(); });
        menu.Items.Add("Quit", null, delegate { Close(); });
        tray = new NotifyIcon { Icon = Icon, Text = "raybear", Visible = true, ContextMenuStrip = menu };
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Open(false);
        };
        InitExtras();
        Build();
        SetPage(root, "search apps", "", 0);
        Startup.Trace("Panel initialized");
    }
    int Px(int n)
    {
        return (int)Math.Round(scale * n);
    }
    void Restart()
    {
        restarting=true;
        if(!Release.Configured||!(manualInstall||opt.AutoUpdates)||!File.Exists(metadata)||!File.Exists(stage)||
            !Path.GetFileName(Application.ExecutablePath).Equals("raybear.exe",StringComparison.OrdinalIgnoreCase))
            Process.Start(Application.ExecutablePath, "--restart");
        Close();
    }
    void Edit()
    {
        Start("notepad.exe", "\"" + config + "\"");
    }
    void ReleaseKeys()
    {
        foreach (int id in bound.Keys)
            Native.UnregisterHotKey(Handle, id);
        bound.Clear();
    }
    void BindKeys()
    {
        ReleaseKeys();
        shortcut = opt.Launcher;
        if (!Native.Bind(Handle, 1, shortcut))
        {
            shortcut = "Ctrl+Alt+Space";
            if (!Native.Bind(Handle, 1, shortcut))
                shortcut = "Tray only";
            status = opt.Launcher + " busy · " + shortcut;
        }
        bound[1] = null;
        if ((opt.History || !opt.Minimal) && Native.Bind(Handle, 2, opt.ClipboardKey))
            bound[2] = null;
        else if(opt.History || !opt.Minimal)
            status = "Clipboard hotkey unavailable";
        int id = 10;
        foreach (var e in root)
        {
            e.Key = e.Name == "clipboard:history" && bound.ContainsKey(2) ? opt.ClipboardKey : "";
            string combo;
            if (opt.Available(e) && opt.Shortcuts.TryGetValue(e.Id, out combo) && !String.IsNullOrEmpty(combo))
            {
                if (Native.Bind(Handle, id, combo))
                {
                    bound[id++] = e;
                    e.Key = combo;
                }
                else
                    status = "Shortcut unavailable · " + combo;
            }
        }
        tray.Text = "raybear · " + (shortcut.Length > 42 ? "Open" : shortcut);
        if(page==GuidePage && source!=null){int row=selected;source=GuideRows();Filter();SelectRow(row);}
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312)
        {
            int id = m.WParam.ToInt32();
            Entry e;
            if (binding != null)
            {
                Notice("Already assigned · try another");
                return;
            }
            if (id == 1 && Visible)
                Hide();
            else if (id == 1 || id == 2)
                Open(id == 2);
            else if (bound.TryGetValue(id, out e) && e != null)
            {
                RememberWindow();
                Open(false);
                if(opt.Available(e))Execute(e);
            }
            return;
        }
        if (m.Msg == 0x31D && opt.History && aiSettings == null)
            QueueClipboard();
        base.WndProc(ref m);
    }
    void RememberWindow()
    {
        var w = Native.GetForegroundWindow();
        if (w != Handle)
            previous = w;
    }
    void Open(bool history)
    {
        RememberWindow();
        expanded = false;
        status = "";
        RefreshRunning();
        back.Clear();
        binding = null;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2),
                             area.Top + Math.Max(0, Math.Min(Px(137), area.Height - Height)));
        SetPage(root, "search apps", "", 0);
        if (!Visible)
            Show();
        Native.SetForegroundWindow(Handle);
        Activate();
        input.Focus();
        if (history)
            History();
    }
    void SetPage(List<Entry> entries, string title, string query, int row)
    {
        source = entries;
        page = title;
        loading = true;
        input.Text = query;
        input.SelectionStart = query.Length;
        loading = false;
        Filter();
        SelectRow(row);
    }
    void Push(List<Entry> entries, string title)
    {
        var before = source;
        var name = page;
        var q = input.Text;
        var i = selected;
        back.Push(() => SetPage(name == LinkPage ? LinkRows() : name == UpdatesPage ? UpdateRows() : name == FeaturesPage ? FeatureRows() : name == GuidePage ? GuideRows() : name == ExtensionsPage ? ExtensionRows() : name == CalendarPage ? CalendarRows() : name == "Spotify" ? MusicRows() : name == "Obsidian" ? VaultRows() : before, name, q, i));
        SetPage(entries, title, "", 0);
    }
    void GoBack()
    {
        if (back.Count > 0)
            back.Pop()();
        else
            Hide();
    }
    static readonly Dictionary<string,Hit> noUsage=new Dictionary<string,Hit>();
    void Filter()
    {
        hint.Text = page;
        hint.Visible = input.TextLength == 0;
        string q = input.Text.Trim();
        bool collapsed=source==root && opt.Compact && input.TextLength==0 && !expanded;
        shown = collapsed ? new List<Entry>() : page==PrefixPage ? PrefixRows(input.Text) : page==GuidePage ? Keybinds.Filter(source,q) : Search.Rank(source, q, source == root && opt.Ranking ? usage : noUsage, opt);
        if (source == root)
        {
            shown.RemoveAll(e=>!opt.VisibleInSearch(e,q));
            Special(q);
        }
        if (page == "search symbols")
            AddCodepoint(q);
        if (source == root && input.TextLength != 0)
            expanded = false;
        ResizePanel();
        UpdatePulse();
        if (art.VisibleRows == 0)
        {
            shown.Clear();
            hint.Text = opt.Minimal && !opt.AIEnabled ? "search apps" : "search apps    ↓     Tab  chat";
        }
        offset = 0;
        SelectRow(0);
    }
    void SelectRow(int i)
    {
        selected = Math.Max(0, Math.Min(i, shown.Count - 1));
        offset = Math.Max(0, Math.Min(offset, selected));
        if (selected >= offset + Math.Max(1, art.VisibleRows))
            offset = selected + 1 - Math.Max(1, art.VisibleRows);
        Invalidate();
    }
    Entry Current
    {
        get {
            return shown.Count > 0? shown[selected] : null;
        }
    }
    void Execute(Entry e, bool fresh = false)
    {
        if (e == null)
            return;
        try
        {
            if (source == root && opt.Ranking && root.Contains(e))
            {
                Hit h;
                if (!usage.TryGetValue(e.Id, out h) || h == null)
                    usage[e.Id] = h = new Hit();
                long now = DateTime.UtcNow.Ticks;
                h.Weight = h.Value(now) + 1;
                h.Time = now;
                Save(stats, usage);
            }
            status = "";
            if (e.Kind == "Application")
                LaunchApp(e, fresh);
            else
                e.Run();
        }
        catch (Exception ex)
        {
            Notice(ex.Message);
        }
    }
    void Actions()
    {
        var e = Current;
        if (e == null)
            return;
        var list = new List<Entry> { new Entry("Open",
                                               () =>
                                               {
                                                   GoBack();
                                                   Execute(e);
                                               },
                                               "↵"),
                                     new Entry("Copy", () => CopyEntry(e), "⧉") };
        if (e.Kind == "Application")
            list.Add(new Entry("Launch again",
                               () =>
                               {
                                   GoBack();
                                   Execute(e, true);
                               },
                               "↗"));
        if (e.Kind == "Application")
            list.Add(new Entry("Manage installed apps", () => Start("ms-settings:appsfeatures"), "⚙"));
        if (e.Path != null)
            list.Add(new Entry("Show in Explorer", () => Start("explorer.exe", "/select,\"" + e.Path + "\""),
                               "→"));
        if (source == root && root.Contains(e))
            list.Add(new Entry("Set Hotkey",
                               () =>
                               {
                                   GoBack();
                                   BeginBind(e);
                               },
                               "⌨"));
        if (page == "clipboard history")
            list.Add(new Entry("Clear history",
                               () =>
                               {
                                   ClearClips();
                                   GoBack();
                                   GoBack();
                               },
                               "×"));
        Push(list, "actions");
    }
    void BeginBind(Entry e)
    {
        if (e!=null && e.GuideTarget!=null) e=e.GuideTarget;
        if (e == null || !root.Contains(e))
            return;
        binding = e;
        Notice("Shortcut · Del clears · Esc cancels");
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        Keys c = k & Keys.KeyCode;
        if (binding != null)
        {
            if (c == Keys.Escape)
            {
                binding = null;
                Notice("");
                return true;
            }
            if (c == Keys.Delete)
            {
                opt.Shortcuts.Remove(binding.Id);
                status = "Shortcut removed";
            }
            else
            {
                if ((k & (Keys.Control | Keys.Alt)) == 0 || c == Keys.ControlKey || c == Keys.Menu ||
                    c == Keys.ShiftKey)
                    return true;
                string combo = ((k & Keys.Control) != 0 ? "Ctrl+" : "") +
                               ((k & Keys.Alt) != 0 ? "Alt+" : "") + ((k & Keys.Shift) != 0 ? "Shift+" : "") +
                               c;
                if (!Native.Bind(Handle, 9999, combo))
                {
                    Notice("Shortcut unavailable · try another");
                    return true;
                }
                Native.UnregisterHotKey(Handle, 9999);
                opt.Shortcuts[binding.Id] = combo;
                status = "Saved " + combo;
            }
            binding = null;
            Save(config, opt);
            BindKeys();
            Invalidate();
            return true;
        }
        switch (k)
        {
        case Keys.Escape:
            GoBack();
            return true;
        case Keys.Back:
            if (input.TextLength == 0 && back.Count > 0)
            {
                GoBack();
                return true;
            }
            break;
        case Keys.Up:
            SelectRow(selected == 0 ? shown.Count - 1 : selected - 1);
            return true;
        case Keys.Down:
            if (art.VisibleRows == 0)
            {
                expanded = true;
                Filter();
                RefreshRunning();
                return true;
            }
            SelectRow(selected + 1 >= shown.Count ? 0 : selected + 1);
            return true;
        case Keys.PageDown:
            SelectRow(selected + art.VisibleRows);
            return true;
        case Keys.PageUp:
            SelectRow(selected - art.VisibleRows);
            return true;
        case Keys.Tab:
            if (source != root || (opt.Minimal && !opt.AIEnabled))
                return true;
            Ask(ChatText.Draft(opt.ParseCommand(input.Text) ?? input.Text), false);
            return true;
        case Keys.Control | Keys.D:
            if(page!=GuidePage)break;
            ToggleListing();return true;
        case Keys.Control | Keys.Oemcomma:
            if(page==PrefixPage || page.StartsWith("settings · "))return true;
            Settings();return true;
        case Keys.Control | Keys.Tab:
            if(opt.On("Windows"))Switcher();
            return true;
        case Keys.Control | Keys.Enter:
            if (Current != null && Current.Kind == "Application")
                Execute(Current, true);
            return true;
        case Keys.Enter:
            Execute(Current);
            return true;
        case Keys.Control | Keys.X:
            if (Current != null && Current.Kind == "Application")
            {
                Start("ms-settings:appsfeatures");
                return true;
            }
            break;
        case Keys.Control | Keys.K:
            Actions();
            return true;
        case Keys.Control | Keys.B:
            BeginBind(Current);
            return true;
        case Keys.Control | Keys.C:
            if (input.SelectionLength == 0 && Current != null)
            {
                try
                {
                    CopyEntry(Current);
                }
                catch (Exception ex)
                {
                    Notice(ex.Message);
                }
                return true;
            }
            break;
        }
        return base.ProcessCmdKey(ref m, k);
    }
    void Wheel(object s, MouseEventArgs e)
    {
        SelectRow(selected - Math.Sign(e.Delta) * 3);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        int y = (int)(e.Y / scale), x = (int)(e.X / scale);
        input.Focus();
        if (binding != null)
            return;
        if (art.VisibleRows == 0)
            return;
        if (y >= 50 && y < art.PanelHeight - 50)
        {
            int i = offset + (y - 50) / 34;
            if (i < shown.Count)
            {
                SelectRow(i);
                if (e.Button == MouseButtons.Right)
                    Actions();
                else
                    Execute(Current);
            }
        }
        else if (y > art.PanelHeight - 48)
        {
            if (x > 595)
                Actions();
            else if (x > 405)
                BeginBind(Current);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (art == null || scale <= 0)
            return;

        art.Draw(e.Graphics, shown, selected, offset,
                 status != "" ? status : page==GuidePage ? (Current!=null && Current.GuideCopy?"Enter  copy label":"Enter  select   Ctrl+D  hide/show") : (page == "search apps" ? "" : page == "themes   /   choose a palette" ? "Enter  apply     Esc  back" : page),
                 Current != null && (root.Contains(Current) || Current.GuideTarget!=null) && binding == null);
        if (!painted)
        {
            painted = true;
            Startup.Trace("Panel painted");
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ReleaseKeys();
        StopPlayingBar();
        if (musicCancel != null) musicCancel.Cancel();
        if (calendarJob != null) calendarJob.Cancel();
        Native.RemoveClipboardFormatListener(Handle);
        if (clipboardRetry != null) clipboardRetry.Dispose();
        StopPomo();
        CloseCaffeineBar();
        if (awake)
            Native.SetThreadExecutionState(0x80000000);
        StopAI();
        if (aiSettings != null)
            aiSettings.Close();
        updateTimer.Dispose();
        pulse.Dispose();
        NotificationSound.Release();
        ClearClips();
        tray.Dispose();
        art.Dispose();
        delay.Dispose();
        base.OnFormClosed(e);
    }
}
