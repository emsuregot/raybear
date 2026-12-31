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
        if (!value){
            System.Threading.Interlocked.Increment(ref vaultGeneration);
            stayOpen=false;StopQuery();ClosePreview();
            if(art!=null)art.TrimIcons(16);
        }
        base.SetVisibleCore(value);
    }

    // WM edit control owns the placeholder and caret. No overlapping child window.
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling=true)]
    static extern IntPtr SendMessageW(IntPtr handle,int message,IntPtr focused,string value);
    string cueText;
    string Cue {
        set {
            if (cueText==value) return;
            cueText=value;
            SendMessageW(input.Handle,0x1501,new IntPtr(1),value);
        }
    }
    bool usageLoaded;
    void EnsureUsage()
    {
        if(usageLoaded || !(opt.Ranking || opt.HourRanking))return;
        usageLoaded=true;
        try{
            if(File.Exists(stats))usage=json.Deserialize<Dictionary<string,Hit>>(File.ReadAllText(stats))??usage;
        }catch(Exception ex){Startup.Trace("Usage: "+ex.GetType().Name);}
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
                var saved=File.ReadAllText(config);
                Options o = json.Deserialize<Options>(saved);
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
        var initialArea=Screen.FromPoint(Cursor.Position).WorkingArea;
        scale=PanelArt.FitScale(Native.DisplayScale(initialArea),initialArea);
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
        Controls.Add(input);
        input.TextChanged += delegate
        {
            if (!loading) {
                // Paint text before expanding the panel or scoring applications.
                input.Invalidate();
                input.Update();
                Filter();
            }
        };
        Activated += delegate { ResumeTyping(); };
        GotFocus += delegate { ResumeTyping(); };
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
                if(IsDisposed || Disposing)return;
                EnsureUsage();
                StartAppWatch();
                Scan();
                BindYasb();
                if (!silent && !opt.Compact)Notice("Ready · " + shortcut + " · Esc to hide");
                SyncClipboard();
                if(!silent || opt.Transparent)WindowAppearance.Apply(this,opt);
                StartOptionalWork(silent);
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
        source=root;
        BindKeys();
        Startup.Trace("Hotkey registration · " + shortcut);
        if(!silent){
            Cue=opt.Minimal && !opt.AIEnabled?"search apps":"search apps    ↓     Tab  chat";
            ResizePanel();
        }
        Startup.Trace("Panel initialized");
    }
    async void StartOptionalWork(bool silent)
    {
        if(silent)await Task.Delay(5000);
        if(IsDisposed || Disposing)return;
        if(opt.IndexOn() && building==null && refreshed==default(DateTime))RefreshIndex();
        if(silent)await Task.Delay(10000);
        if(!IsDisposed && !Disposing)InitUpdates();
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
            if (opt.Shortcuts.TryGetValue(e.Id, out combo) && !String.IsNullOrEmpty(combo) && opt.Available(e))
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
    bool pendingDisplay;
    void ApplyMonitor(Rectangle area)
    {
        float next=PanelArt.FitScale(Native.DisplayScale(area,Handle),area);
        if(Math.Abs(scale-next)<.0001f)return;
        PanelArt fresh;
        try{fresh=new PanelArt(Theme.Current.EffectiveFont(opt.Font),next);}
        catch{fresh=new PanelArt("Consolas",next);}
        var previousArt=art;
        fresh.VisibleRows=previousArt.VisibleRows;
        fresh.Pack=previousArt.Pack;
        SuspendLayout();
        try{
            art=fresh;scale=next;
            input.Font=art.Title;
            input.SetBounds(Px(16),(Px(50)-input.PreferredHeight)/2,Px(716),input.PreferredHeight);
            ClientSize=new Size(Px(PanelArt.W),Px(art.PanelHeight));
            using(var path=PanelArt.Round(0,0,Width,Height,Px(24)))Region=new Region(path);
        }finally{ResumeLayout();previousArt.Dispose();}
        Invalidate(true);
    }
    void ScheduleDisplay()
    {
        if(pendingDisplay || !Visible || art==null || Disposing || IsDisposed || !IsHandleCreated)return;
        pendingDisplay=true;
        BeginInvoke(new Action(delegate{
            pendingDisplay=false;
            if(!Visible || Disposing || IsDisposed)return;
            var area=Screen.FromControl(this).WorkingArea;
            ApplyMonitor(area);
            Location=PanelArt.Position(area,Size,scale);
        }));
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x02E0 || m.Msg==0x007E || (m.Msg==0x1A && m.WParam.ToInt64()==47))
            ScheduleDisplay();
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
                if(opt.Available(e)){
                    if(e.Id=="sys:mic"){ToggleMic();return;}
                }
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
        CheckAppAge();
        if(painted && opt.IndexOn() && building==null && DateTime.UtcNow-refreshed>TimeSpan.FromMinutes(5))RefreshIndex(true);
        expanded = false;
        status = "";
        back.Clear();
        binding = null;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ApplyMonitor(area);
        SetPage(root, "search apps", "", 0);
        Location=PanelArt.Position(area,Size,scale);
        if (!Visible)
            Show();
        Native.SetForegroundWindow(Handle);
        Activate();
        input.Focus();
        if (history)History();
        else RefreshRunning();
    }
    bool typingQueued;
    void FocusSearch()
    {
        if(IsDisposed || Disposing || !IsHandleCreated || input.IsDisposed || input.Focused)return;
        if(!LauncherInput.CanFocus(Visible,Enabled && input.CanFocus,binding!=null,
                                  Native.GetForegroundWindow()==Handle))return;
        int start=input.SelectionStart,length=input.SelectionLength;
        input.Focus();
        if(input.Focused)input.Select(start,length);
    }
    void ResumeTyping()
    {
        if(Disposing || IsDisposed || !IsHandleCreated || !Visible || binding!=null)return;
        FocusSearch();
        // Run once after WinForms finishes the mouse/key event and queued UI rebuilds.
        if(typingQueued)return;
        typingQueued=true;
        BeginInvoke(new Action(delegate{typingQueued=false;FocusSearch();}));
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Left)ResumeTyping();
    }
    void SetPage(List<Entry> entries, string title, string query, int row)
    {
        bool preserve=LauncherInput.PreserveCaret(page,title,input.Text,query);
        source = entries;
        page = title;
        if(!preserve){
            loading=true;
            try{
                input.Text=query;
                input.Select(input.TextLength,0);
            }finally{loading=false;}
        }
        Filter();
        SelectRow(row);
        ResumeTyping();
    }
    void Push(List<Entry> entries, string title)
    {
        var before = source;
        var name = page;
        var q = input.Text;
        var i = selected;
        back.Push(() => SetPage(name==AliasPage ? AliasRows() : name==SmartPage ? SmartRows() : name == LinkPage ? LinkRows() : name == UpdatesPage ? UpdateRows() : name == FeaturesPage ? FeatureRows() : name == GuidePage ? GuideRows() : name == ExtensionsPage ? ExtensionRows() : name == CalendarPage ? CalendarRows() : name == "Spotify" ? MusicRows() : name == "Obsidian" ? VaultRows() : before, name, q, i));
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
        System.Threading.Interlocked.Increment(ref vaultGeneration);
        StopQuery();ClosePreview();
        if(input.TextLength==0 && source!=root)Cue = page;
        string q = input.Text.Trim();
        if(source==root)q=opt.ExpandAlias(q);
        dictionaryOpen = false;
        if (source == root && BeginDictionary(q)) return;
        bool wasCollapsed=art.VisibleRows==0;
        bool collapsed=source==root && opt.Compact && input.TextLength==0 && !expanded;
        if(!collapsed && source==root)EnsureUsage();
        shown = collapsed ? new List<Entry>() : page==PrefixPage ? PrefixRows(input.Text) : page==GuidePage ? Keybinds.Filter(source,q) : Search.Rank(source, q, source == root && (opt.Ranking || opt.HourRanking) ? usage : noUsage, opt);
        if (source == root)
        {
            shown.RemoveAll(e=>!opt.VisibleInSearch(e,q));
            foreach(var hit in shown)hit.Pinned=opt.Pins.Contains(hit.Id);
            if(opt.Pins.Count>0)shown=shown.OrderBy(e=>e.Pinned?opt.Pins.IndexOf(e.Id):int.MaxValue).ToList();
            Special(q);
            if(q.Length>0 && opt.Aliases.Count>0 && !q.StartsWith(opt.Prefix,StringComparison.Ordinal)){
                int index=shown.FindIndex(e=>opt.Aliases.ContainsKey(e.Id) &&
                    Options.Names(opt.Aliases[e.Id]).Contains(q,StringComparer.OrdinalIgnoreCase));
                if(index>0){var hit=shown[index];shown.RemoveAt(index);shown.Insert(0,hit);}
            }
        }
        if (page == "search symbols")
            AddCodepoint(q);
        if (source == root && input.TextLength != 0)
            expanded = false;
        ResizePanel();
        if(wasCollapsed && art.VisibleRows>0) {
            input.Invalidate();
            input.Update();
            BeginInvoke(new Action(RefreshRunning));
        }
        UpdatePulse();
        if (art.VisibleRows == 0)
        {
            shown.Clear();
            Cue = opt.Minimal && !opt.AIEnabled ? "search apps" : "search apps    ↓     Tab  chat";
        }
        else if(input.TextLength==0)Cue=page;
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
            if (source==root && root.Contains(e) && (opt.Ranking || (opt.HourRanking && e.Kind=="Application")))
            {
                EnsureUsage();
                Hit h;
                if (!usage.TryGetValue(e.Id, out h) || h == null)
                    usage[e.Id] = h = new Hit();
                long now = DateTime.UtcNow.Ticks;
                h.Record(now,DateTime.Now.Hour,opt.Ranking,opt.HourRanking && e.Kind=="Application");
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
        finally { ResumeTyping(); }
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
        bool route;
        string aliasId=AliasId(e,out route);
        if(aliasId!=null)list.Add(new Entry("Edit aliases",delegate{GoBack();EditAliases(aliasId,route,route?opt.Display(aliasId):e.Name);},"◇","Ctrl+Shift+A"));
        if(CanPin(e))list.Add(new Entry(opt.Pins.Contains(e.Id)?"Unpin result":"Pin result",delegate{GoBack();TogglePin(e);},"★","Ctrl+P"));
        if(CanPreview(e)){
            var previousRows=shown;
            list.Add(new Entry("Inline preview",delegate{
                GoBack();StopQuery();shown=previousRows;SelectRow(shown.IndexOf(e));Preview(e);
            },"◉","Ctrl+I"));
        }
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
        if(dictionaryOpen && DictionaryKey(k)) return true;
        if (binding != null)
        {
            if (c == Keys.Escape)
            {
                binding = null;
                Notice("");
                ResumeTyping();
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
            ResumeTyping();
            return true;
        }
        if(previewItem!=null){
            if(k==Keys.Escape || k==(Keys.Control|Keys.I)){ClosePreview();SelectRow(selected);return true;}
            if(k==Keys.Enter){var item=previewItem;ClosePreview();Execute(item);return true;}
            if(k==Keys.Up || k==Keys.Down || k==Keys.PageUp || k==Keys.PageDown)return true;
            if((k&Keys.Control)!=0)ClosePreview();
        }
        switch (k)
        {
        case Keys.Control|Keys.P:
            if(CanPin(Current)){TogglePin(Current);return true;}
            break;
        case Keys.Control|Keys.I:
            if(CanPreview(Current)){Preview(Current);return true;}
            break;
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
            Ask(ChatText.Draft(opt.ParseCommand(opt.ExpandAlias(input.Text)) ?? input.Text), false);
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
        case Keys.Control | Keys.Shift | Keys.A:
            bool route;
            string aliasId=AliasId(Current,out route);
            if(aliasId==null)ShowAliases();
            else EditAliases(aliasId,route,route?opt.Display(aliasId):Current.Name);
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
        if(dictionaryOpen){MoveSense(-Math.Sign(e.Delta));return;}
        if(previewItem==null)SelectRow(selected - Math.Sign(e.Delta) * 3);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(dictionaryOpen){input.Focus();return;}
        if(previewItem!=null){ClosePreview();SelectRow(selected);return;}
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
    // One outstanding shell lookup. Re-read the visible rows after each await
    // so rapidly changing queries cannot accumulate work or paint stale bitmaps.
    bool loadingIcon;
    async void LoadVisibleIcons()
    {
        if(loadingIcon)return;
        loadingIcon=true;
        try{
            while(!IsDisposed && !Disposing && Visible && art!=null && art.Pack=="Native"){
                var owner=art;
                string path=shown.Skip(offset).Take(owner.VisibleRows)
                    .Where(x=>!x.Indexed && x.Path!=null && owner.MissingIcon(x.Path))
                    .Select(x=>x.Path).FirstOrDefault();
                if(path==null)break;
                Bitmap image=null;
                try{image=await Task.Run(()=>owner.IconLoader(path));}catch(Exception){}
                if(IsDisposed || Disposing || !Visible || owner!=art){
                    if(image!=null)image.Dispose();
                    continue;
                }
                owner.StoreIcon(path,image);
                Invalidate();
            }
        }finally{loadingIcon=false;}
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (art == null || scale <= 0)
            return;

        art.DeferIcons=true;
        art.Draw(e.Graphics, shown, selected, offset,
                 previewItem!=null?"Esc  close preview    Enter  open":status != "" ? status : page==GuidePage ? (Current!=null && Current.GuideCopy?"Enter  copy label":"Ctrl+Shift+A  aliases   Ctrl+D  hide/show") : (page == "search apps" ? "" : page == "themes   /   choose a palette" ? "Enter  apply     Esc  back" : page),
                 Current != null && (root.Contains(Current) || Current.GuideTarget!=null) && binding == null);
        LoadVisibleIcons();
        if(dictionaryOpen) PaintDictionary(e.Graphics);
        else if(previewItem!=null)PaintPreview(e.Graphics);
        if (!painted)
        {
            painted = true;
            Startup.Trace("Panel painted");
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        StopAppWatch();
        ReleaseKeys();
        StopQuery();if(building!=null)building.Cancel();ClosePreview();
        ReleaseYasb();
        StopPlayingBar();
        if (musicCancel != null) musicCancel.Cancel();
        if (calendarJob != null) calendarJob.Cancel();
        Native.RemoveClipboardFormatListener(Handle);
        if (clipboardRetry != null) clipboardRetry.Dispose();
        StopPomo();
        if(confirmation!=null)confirmation.Close();
        if(activeReminder!=null)activeReminder.Close();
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
