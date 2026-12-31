using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;

partial class Launcher
{
    void Start(string file, string args = "")
    {
        Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
        Hide();
    }
    void Later(Action action, bool restore)
    {
        delay.Stop();
        delay.Dispose();
        delay = new Timer { Interval = 210 };
        var target = previous;
        Hide();
        if (restore && target != IntPtr.Zero)
            Native.SetForegroundWindow(target);
        delay.Tick += delegate
        {
            delay.Stop();
            try
            {
                if (!restore || target != IntPtr.Zero && Native.GetForegroundWindow() == target)
                    action();
                else
                    Notice("Focus changed · paste manually");
            }
            catch (Exception ex)
            {
                Notice(ex.Message);
            }
        };
        delay.Start();
    }
    void Copy(string text, bool paste)
    {
        try
        {
            Clipboard.SetText(text);
            if (paste)
                Later(() => Native.Chord(Keys.ControlKey, Keys.V), true);
            else
                Hide();
        }
        catch (Exception ex)
        {
            Notice(ex.Message);
        }
    }
    void History()
    {
        if (!opt.History)
        {
            Push(new List<Entry> { new Entry("Enable clipboard history · text and images",
                                             () => ToggleHistory(), "＋"),
                                   new Entry("Open Windows clipboard",
                                             () => Later(() => Native.Chord(Keys.LWin, Keys.V), true), "↗") },
                 "history off · may capture sensitive text");
            return;
        }
        var list = clips
                       .Select(c => new Entry(c.Png == null ? Regex.Replace(c.Text, @"\s+", " ")
                                                            : c.Text + " · " + c.Time.ToString("HH:mm:ss"),
                                              () => RestoreClip(c, true), c.Png == null ? "⧉" : "\uE91B",
                                              c.Png == null ? "Text" : "Image") { Clip = c, Data = c.Text })
                       .ToList();
        if (list.Count == 0)
            list.Add(new Entry("Copy text or an image to see it here", GoBack, "←", "Empty"));
        Push(list, "clipboard history");
    }
    void ToggleHistory()
    {
        opt.History = !opt.History;
        if(!Save(config,opt)){opt.History=!opt.History;return;}
        ClearClips();
        SyncClipboard();BindKeys();
        if (opt.History) QueueClipboard();
        Open(false);
        Notice(opt.History ? "History on · RAM only" : "History cleared and off",false);
    }
    Entry FileItem(string file, string kind)
    {
        return new Entry(kind == "File" && !file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                             ? Path.GetFileName(file)
                             : Path.GetFileNameWithoutExtension(file),
                         () => Start(file), "□", kind) { Path = file };
    }
    static IEnumerable<string> Files(string folder, int depth)
    {
        if (!Directory.Exists(folder))
            yield break;
        string[] files, dirs;
        try
        {
            files = Directory.GetFiles(folder);
            dirs = depth > 0 ? Directory.GetDirectories(folder) : new string[0];
        }
        catch
        {
            yield break;
        }
        foreach (string f in files)
            yield return f;
        foreach (string d in dirs)
        {
            try
            {
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0)
                    continue;
            }
            catch
            {
                continue;
            }
            foreach (string f in Files(d, depth - 1))
                yield return f;
        }
    }
    AppWatch appWatch;
    readonly Timer appFallback=new Timer{Interval=60000};
    readonly Stopwatch catalogAge=new Stopwatch();
    Dictionary<string,string> previousStore;
    string[] catalogKeys;
    void StartAppWatch()
    {
        appWatch=new AppWatch(delegate{
            try{
                if(!IsDisposed && !Disposing && IsHandleCreated)
                    BeginInvoke(new Action(delegate{if(appWatch!=null)Scan();}));
            }catch(InvalidOperationException){}
        });
        appWatch.Start();
        appFallback.Tick+=delegate{CheckAppAge();};
        VisibleChanged+=delegate{if(appWatch!=null)appFallback.Enabled=Visible;};
        appFallback.Enabled=Visible;
    }
    void StopAppWatch()
    {
        var old=appWatch;appWatch=null;
        appFallback.Dispose();
        if(old!=null)old.Dispose();
    }
    void CheckAppAge()
    {
        if(appWatch!=null && !scanBusy && catalogAge.ElapsedMilliseconds>=opt.AppFallbackDelay())Scan();
    }
    bool scanBusy,scanPending;
    async void Scan()
    {
        if(scanBusy){scanPending=true;return;}
        if(IsDisposed || Disposing)return;
        scanBusy=true;catalogAge.Restart();
        try{await ScanApps();}
        catch(Exception ex){Startup.Trace("Application scan: "+ex.GetType().Name);}
        finally{
            scanBusy=false;
            if(scanPending && !IsDisposed && !Disposing){scanPending=false;Scan();}
        }
    }
    async Task ScanApps()
    {
        var index=await Task.Run(delegate {
            var raw=AppWatch.Roots
                      .SelectMany(folder=>Files(Environment.GetFolderPath(folder),AppWatch.Recursive(folder)?6:0))
                      .Where(AppWatch.Launchable)
                      .OrderBy(f => Path.GetFileName(f))
                      .ToList();
            var items=Catalog.Unique(raw).Select(f=>FileItem(f,"Application")).ToList();
            foreach(var app in items){
                app.Name=Catalog.Label(app.Name);
                app.WarmSearch();
            }
            var lookup=items.ToDictionary(e=>e.Name,StringComparer.OrdinalIgnoreCase);
            var duplicates=raw.Select(path=>new {path,destination=lookup[Catalog.Label(Path.GetFileNameWithoutExtension(path))].Path})
                .Where(pair=>pair.destination!=pair.path).ToList();
            return new {items,duplicates};
        });
        if(IsDisposed || Disposing)return;
        // Publish desktop entries promptly on first launch. Later updates keep the
        // current catalog visible until both sources are ready.
        bool initial=catalogKeys==null;
        if(initial){PublishApps(index.items.ToList(),null);Startup.Trace("Desktop apps ready");}
        var store=await Task.Run(()=>StoreApps(true));
        if(IsDisposed || Disposing)return;
        if(store==null)store=previousStore??new Dictionary<string,string>();
        else previousStore=store;
        var keys=index.items.Select(e=>e.Path).Concat(store.OrderBy(pair=>pair.Key,StringComparer.Ordinal).Select(pair=>pair.Key+"\0"+pair.Value)).ToArray();
        bool unchanged=!initial && catalogKeys.SequenceEqual(keys);
        spotifyPackage=FindSpotify(store);
        var apps=index.items;
        if(index.duplicates.Count>0)EnsureUsage();
        foreach(var pair in index.duplicates)
        {
            string path=pair.path,destination=pair.destination;
            foreach (var map in new[] { opt.Shortcuts, opt.Aliases })
                if (map.ContainsKey(path) && !map.ContainsKey(destination))
                {
                    map[destination] = map[path];
                    map.Remove(path);
                }
            if(opt.Pins.Remove(path) && !opt.Pins.Contains(destination))opt.Pins.Add(destination);
            if (usage.ContainsKey(path) && !usage.ContainsKey(destination))
                usage[destination] = usage[path];
        }
        if(unchanged)return;
        art.TrimIcons(0);
        PublishApps(apps,store);
        catalogKeys=keys;
        if(initial)Startup.Trace("Store apps ready");
    }
    void PublishApps(List<Entry> apps,Dictionary<string,string> store)
    {
        root.RemoveAll(x=>x.Kind=="Application");
        // Keep frequently used desktop apps visible even before a usage profile exists.
        int slot = 1;
        foreach (var pattern in new[] { "Firefox", "Zen", "Spotify", "Visual Studio Code", "Discord",
                                        "Obsidian", "Raycast", "Notepad" })
        {
            var item =
                apps.FirstOrDefault(e => e.Name.StartsWith(pattern, StringComparison.OrdinalIgnoreCase));
            if (item != null)
            {
                root.Insert(slot, item);
                slot += 2;
                apps.Remove(item);
            }
        }
        root.AddRange(apps);
        if(store!=null){
            var names = new HashSet<string>(root.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var item in store)
                if (names.Add(Catalog.Label(item.Key)))
                {
                    string target = "shell:AppsFolder" + (char)92 + item.Value;
                    root.Add(new Entry(Catalog.Label(item.Key), () => Start("explorer.exe", target), "\uECAA",
                                       "Application") { Data = target });
                }
        }
        if(opt.Shortcuts.Count>0 || page==GuidePage)BindKeys();
        if(Visible && page==AliasPage){source=AliasRows();Filter();}
        if (Visible)
            RefreshRunning();
        if(Visible && source==root && previewItem==null && binding==null){
            var old=Current;
            Filter();
            if(old!=null && old.Kind=="Application"){
                int row=shown.FindIndex(e=>e.Kind=="Application" && e.Id==old.Id);
                if(row>=0)SelectRow(row);
            }else if(old!=null && shown.Contains(old))SelectRow(shown.IndexOf(old));
        }
    }
    // AppsFolder includes packaged apps even when the Start Menu has no .lnk.
    static Dictionary<string, string> StoreApps(bool reportFailure=false)
    {
        var result = new Dictionary<string, string>();
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            foreach (dynamic item in folder.Items())
            {
                string id = item.Path, name = item.Name;
                if (!string.IsNullOrWhiteSpace(name) && id != null &&
                    Regex.IsMatch(id, @"^[a-zA-Z0-9_.-]+![a-zA-Z0-9_.-]+$"))
                    result[name] = id;
            }
        }
        catch (Exception ex)
        {
            if(reportFailure)return null;
            Debug.WriteLine(ex.Message);
        }
        return result;
    }
    void Recent(string folder, string title)
    {
        var items = Files(folder, 0)
                        .Where(f => !f.EndsWith(".ini"))
                        .OrderByDescending(File.GetLastWriteTimeUtc)
                        .Take(400)
                        .Select(f => FileItem(f, "File"))
                        .ToList();
        items.Insert(0, new Entry("Open folder", () => Start(folder), "↗"));
        Push(items, title);
    }
    async void SearchFiles()
    {
        var items = new List<Entry>();
        Push(items, "indexing files…");
        var names = await Task.Run(
            () => new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                          Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                          Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                       "Downloads") }
                      .SelectMany(folder =>
                                      Files(folder, 4)
                                          .Where(f => !f.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
                                          .Take(3000))
                      .Distinct(StringComparer.OrdinalIgnoreCase)
                      .ToList());
        if (IsDisposed || source != items)
            return;
        items.AddRange(names.Select(f => FileItem(f, "File")));
        page = "search files";
        Filter();
    }
    void Build()
    {

        Add("screenshot:area", "\uE7C8",
            () => Later(() => Native.Chord(Keys.LWin, Keys.ShiftKey, Keys.S), false), "snip capture");
        Add("clipboard:history", "\uE77F", History, "paste");
        Add("Pick Color", "\uEF3C", Pick, "eyedropper");
        Add("symbols:emoji", "\uE76E", Symbols, "unicode");
        Extras();
        LoadExtensions();
        AICommands();
        SyncLinks();
        Add("raybear:quicklinks","↗",LinkMenu,"manage shortcuts websites");
        Add("raybear:updates","↻",Updates,"check automatic updates");
        Add("keybinds", "\uE765", ShowKeybinds, "keyboard shortcuts commands help");
        Add("sys:mic","●",delegate{ToggleMic();},"mute microphone");
        Add("sys:wallpaper","▧",()=>Start("ms-settings:personalization-background"),"background");
        Add("raybear:settings", "\uE713", Settings, "preferences");
        Add("windows:switch", "\uE7F4", Switcher, "window switching alt tab");
        Add("windows:procs", "\uE9D9", Processes, "processes task manager");
        Add("files:downloads", "\uE896",
            () => Recent(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                "downloads"));
        Add("files:search", "\uE721", SearchFiles, "documents desktop downloads");
        Add("files:recent", "\uE8B7",
            () => Recent(Environment.GetFolderPath(Environment.SpecialFolder.Recent), "recent files"));
        Add("media:play_pause", "\uE768", () => NativeMedia(Keys.MediaPlayPause), "spotify music");
        Add("media:next", "\uE893", () => NativeMedia(Keys.MediaNextTrack), "spotify skip");
        Add("media:previous", "\uE892", () => NativeMedia(Keys.MediaPreviousTrack), "spotify back");
        Add("windows:ports", "\uE774", Ports, "network tcp listeners");
        Add("caffeine:toggle", "\uE945", () => ChangeCaffeine(!awake,0), "sleep awake");
        Add("transcribe:dictate", "\uE720", () => Later(() => Native.Chord(Keys.LWin, Keys.H), true),
            "voice typing");
        Add("symbols:windows", "\uE76E", () => Later(() => Native.Chord(Keys.LWin, Keys.OemPeriod), true),
            "emoji picker");
        Add("clipboard:toggle", "\uE77F", ToggleHistory);
        Add("clipboard:clear", "\uE894",
            () =>
            {
                ClearClips();
                Notice("History cleared");
            });
        Add("Color History", "\uE790",
            () => Push(colors.Select(c => new Entry(c, () => Copy(c, false), "●", "HEX")).ToList(),
                       "color history"));
        foreach (var pair in new Dictionary<string, string> { { "bluetooth:devices", "bluetooth" },
                                                              { "wifi:join", "network-wifi" },
                                                              { "audio:output", "sound" },
                                                              { "windows:display", "display" },
                                                              { "apps:uninstall", "appsfeatures" },
                                                              { "windows:settings", "home" },
                                                              { "windows:startup", "startupapps" },
                                                              { "windows:battery", "batterysaver" },
                                                              { "windows:updates", "windowsupdate" } })
            Add(pair.Key, "\uE713", () => Start("ms-settings:" + (pair.Value == "home" ? "" : pair.Value)));
        Add("windows:explorer", "\uE8B7", () => Start("explorer.exe"), "files");
        Add("windows:task manager", "\uE9D9", () => Start("taskmgr.exe"));
        Add("raybear:refresh", "\uE72C",
            () =>
            {
                Scan();
                Notice("Refreshing apps");
            });
        Add("raybear:quit", "\uE7E8", () => Close(), "exit");
        Add(":spotify", "♫",
            () =>
            {
                input.Text = ":spotify ";
                input.SelectionStart = input.TextLength;
            },
            "music search");
        foreach (var link in opt.Links.Where(
                     l => BearCloud.Command(l.Key) == null &&
                          !l.Key.Equals(":spotify", StringComparison.OrdinalIgnoreCase)))
            Add(link.Key + "  ·  " + link.Value.Split('/').ElementAtOrDefault(2), "\uE774",
                () =>
                {
                    input.Text = link.Key + " ";
                    input.SelectionStart = input.TextLength;
                },
                "web search");
    }
    void Add(string title, string glyph, Action run, string tags = "")
    {
        root.Add(new Entry(opt.Display(title), run, glyph, "Command", tags){CommandId=title});
    }
    void NativeMedia(Keys k)
    {
        Hide();
        PlayWithBar(false,()=>Native.Chord(k));
    }
    void Special(string q)
    {
        if(q.Equals("aliases",StringComparison.OrdinalIgnoreCase)){
            shown.Clear();shown.Add(new Entry("Manage aliases",ShowAliases,"◇"));return;
        }
        if (q.Equals("keybinds",StringComparison.OrdinalIgnoreCase))
        {
            shown.Clear();
            shown.Add(root.First(e=>e.Name=="keybinds" && e.Kind=="Command"));
            return;
        }
        if(q.Equals("settings",StringComparison.OrdinalIgnoreCase)||q.Equals("raybear:settings",StringComparison.OrdinalIgnoreCase)){
            shown.Clear();shown.Add(root.First(e=>e.Id=="raybear:settings" && e.Kind=="Command"));return;
        }
        string cmd=opt.ParseCommand(q);
        // Never send vault searches or draft text to a matching web quicklink.
        if(VaultOn && !opt.HiddenQuery(q) && VaultQuery(cmd))return;
        if(LinkQuery(q))return;
        if(opt.HiddenQuery(q))return;
        if(cmd==null && q.StartsWith("!"))return;
        if(cmd!=null){
            if((!opt.Minimal || CalendarOn) && (ScheduleQuery(cmd)||CalendarQuery(cmd)))return;
            if(!VaultOn && VaultQuery(cmd))return;
            if((!opt.Minimal || MusicOn) && MusicQuery(cmd))return;
            if((!opt.Minimal || opt.AIEnabled) && AIQuery(cmd))return;
            if(cmd=="!mic" && opt.On("System")){shown.Clear();shown.Add(new Entry("Toggle microphone",ToggleMic));return;}
            if(opt.Pomodoro && PomoQuery(cmd))return;
            if(opt.On("Tools") && CaffeineQuery(cmd))return;
            if(opt.On("Reminders") && ReminderQuery(cmd))return;
        }

        if (q == "" || (cmd!=null && cmd.StartsWith("!") && cmd!=q) ||
            (opt.Minimal && q.StartsWith("!")))return;
        var music = Regex.Match(q, @"^(?:play|:spotify|spotify)\s+(.+)$", RegexOptions.IgnoreCase);
        if (MusicOn && music.Success)
        {
            var term = music.Groups[1].Value.Trim();
            shown.Clear();
            shown.Add(new Entry("Spotify · " + term, () => Spotify(term), "♫",
                                "Search") { Data = Catalog.SpotifyUri(term) });
            return;
        }
        if (MusicOn && (q.Equals("spotify", StringComparison.OrdinalIgnoreCase) ||
            q.Equals(":spotify", StringComparison.OrdinalIgnoreCase)))
        {
            shown.RemoveAll(e => e.Name == ":spotify");
            var app = root.FirstOrDefault(
                e => e.Kind == "Application" &&
                     (e.Name.Equals("Spotify", StringComparison.OrdinalIgnoreCase) ||
                      e.Name.Equals("Spotify Music", StringComparison.OrdinalIgnoreCase)));
            if (app != null)
            {
                shown.Remove(app);
                shown.Insert(0, app);
            }
            else
                shown.Insert(0, new Entry("Spotify", () => Spotify(""), "♫", "Open"));
            return;
        }
        if(opt.On("Web searches")) foreach (var link in opt.Links)
        {
            if (link.Key.Equals(":spotify",StringComparison.OrdinalIgnoreCase) || !q.StartsWith(link.Key + " ", StringComparison.OrdinalIgnoreCase))
                continue;
            string term = q.Substring(link.Key.Length + 1).Trim();
            var url = Search.Link(link.Value, term);
            shown.Clear();
            if (url != null)
                shown.Add(new Entry(link.Key + "  " + term, () => Start(url), "↗", "Web") { Data = url });
            return;
        }
        var answer = opt.On("Calculator") ? Calculation.Try(q) : null;
        if (answer != null)
            shown.Insert(0,
                         new Entry("= " + answer, () => Copy(answer, false), "∑", "Copy") { Data = answer });
        if (opt.On("Web searches") && Regex.IsMatch(q, @"^(https?://|[\w-]+(\.[\w-]+)*\.[a-zA-Z]{2,}(/|$))", RegexOptions.IgnoreCase))
        {
            var url = Search.Link(q.Contains("://") ? q : "https://" + q, "");
            if (url != null)
                shown.Insert(0, new Entry(url, () => Start(url), "↗", "Website"));
        }
        if (opt.On("Web searches") && !opt.Hidden.Contains(":g") && opt.Links.ContainsKey(":g"))
        {
            string url = Search.Link(opt.Links[":g"], q);
            if (url != null)
                shown.Add(new Entry("Search Google for " + q, () => Start(url), "↗", "Web"));
        }
        if(q.Length>0)FindLocal(q);
    }
    void Processes()
    {
        var items = new List<Entry>();
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                try
                {
                    string pid = p.Id.ToString();
                    items.Add(new Entry(p.ProcessName + "  ·  " + pid, () => Copy(pid, false), "▥",
                                        (p.WorkingSet64 / 1048576) + " MB") { Data = pid });
                }
                catch
                {
                }
            }
        Push(items.OrderBy(e => e.Name).ToList(), "processes · enter copies PID");
    }
    void Ports()
    {
        Push(IPGlobalProperties.GetIPGlobalProperties()
                 .GetActiveTcpListeners()
                 .OrderBy(a => a.Port)
                 .Select(a => new Entry(a.ToString(), () => Copy(a.ToString(), false), "◎", "TCP"))
                 .ToList(),
             "tcp listeners");
    }
    void Settings()
    {
        Push(
            new List<Entry> {
                new Entry("Command prefix  ·  "+opt.Prefix,PrefixMenu,"⌨","Settings","change prefix"),
                new Entry("Low CPU · "+(opt.LowCpu?"on":"off"),delegate{opt.LowCpu=!opt.LowCpu;if(!Save(config,opt))opt.LowCpu=!opt.LowCpu;GoBack();Settings();}),
                new Entry("YASB integration",YasbMenu,"▤","Settings"),
                new Entry("Quicklinks",LinkMenu,"↗","Settings","websites links"),
                new Entry("Updates",Updates,"↻","Settings","automatic updates"),
                new Entry("Smart search",SmartMenu,"⌕","Settings","bookmarks pins previews files recent ranking"),
                new Entry("Features",Features,"⚙","Settings","customise search commands sounds calculator web tools"),
                new Entry("AI · " + opt.EngineName() + " · " + (opt.AIEnabled ? "on" : "off"), ConfigureAI,
                          "\uE8BD"),
                new Entry("Compact mode · " + (opt.Compact ? "on" : "off"), Compact, "\uE740"),
                new Entry("Extensions", Extensions, "\uE74C"),
                new Entry("Aliases", ShowAliases, "◇", "Settings", "commands apps shortcuts"),
                new Entry("Keybinds", ShowKeybinds, "\uE765"),
                new Entry("Themes", PickTheme, "\uE790"),
                new Entry("Transparency and wallpaper blur", AppearanceSettings, "\uE790"),
                new Entry("About raybear", () => Start("https://notes.jeffnet.blog/raybear"), "\uE946"),
                new Entry("Icon pack · " + opt.IconPack, Packs, "\uE790"),
                new Entry("Running indicators · " + (opt.Indicators ? "on" : "off"), Indicators, "\uE9D9"),
                new Entry("Edit settings.json", Edit, "⚙"),
                new Entry("Launch at sign-in",SignInMenu,"↗","Settings","fast startup logon boot"),
                new Entry("Clipboard history · " + (opt.History ? "on" : "off"), ToggleHistory, "⧉"),
                new Entry("Image capture · " + (opt.Images ? "on" : "off"),
                          () =>
                          {
                              GoBack();
                              root.First(t => t.Name == "clipboard:images").Run();
                              Settings();
                          },
                          "\uE91B"),
                new Entry("Reset usage ranking",
                          () =>
                          {
                              usage.Clear();
                              Save(stats, usage);
                              GoBack();
                          },
                          "↺"),
                new Entry("Open data folder", () => Start(home), "▣"),
                new Entry("Restart after editing", Restart, "↻")
            },
            "settings · " + shortcut);
    }
    void Symbols()
    {
        string data =
            "😀 grinning happy|😂 tears joy laugh|🤣 rolling laugh|🥹 holding tears|😭 crying|😊 " +
            "smiling|😍 heart eyes|🥰 love|😎 sunglasses|🤔 thinking|🫡 salute|💀 skull|🔥 fire|❤️ red " +
            "heart|🖤 black heart|💜 purple heart|🤍 white heart|✨ sparkles|⭐ star|👍 thumbs up|👎 " +
            "thumbs down|🙏 pray|👏 clap|👀 eyes|✅ check|❌ cross|🎵 music|🚀 rocket|🎉 party|💻 " +
            "laptop|📌 pin|☕ coffee|🌙 moon|🌧 rain|⚡ lightning|🫶 hands heart|→ right arrow|← left " +
            "arrow|↑ up arrow|↓ down arrow|↔ both arrow|⇧ shift|⌘ command|⌥ option|© copyright|® " +
            "registered|™ trademark|₹ rupee|€ euro|£ pound|π pi|θ theta|λ lambda|Δ delta|Ω omega|α alpha|β " +
            "beta|∫ integral|√ square root|∞ infinity|≈ approximate|≠ not equal|≤ less equal|≥ greater " +
            "equal|± plus minus|× multiply|÷ divide|° degree|² squared|³ cubed|— em dash|– en dash|… " +
            "ellipsis|• bullet|✓ check mark";
        Push(data.Split('|')
                 .Select(x =>
                         {
                             string v = x.Split(' ')[0];
                             return new Entry(x.Substring(v.Length + 1), () => Copy(v, true), v,
                                              "Symbol") { Data = v };
                         })
                 .ToList(),
             "search symbols");
    }
    void AddCodepoint(string q)
    {
        if (!Regex.IsMatch(q, @"^[uU]\+[0-9a-fA-F]{2,6}$"))
            return;
        int n = Convert.ToInt32(q.Substring(2), 16);
        if (n < 32 || n > 0x10ffff || n >= 0xd800 && n <= 0xdfff)
            return;
        string v = char.ConvertFromUtf32(n);
        shown.Insert(0, new Entry(q, () => Copy(v, true), v, "Unicode") { Data = v });
    }
    List<string> colors = new List<string>();
    void Pick()
    {
        Later(
            () =>
            {
                var area = SystemInformation.VirtualScreen;
                var bmp = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                var overlay = new Form { FormBorderStyle = FormBorderStyle.None,
                                         StartPosition = FormStartPosition.Manual,
                                         Bounds = area,
                                         BackgroundImage = bmp,
                                         Cursor = Cursors.Cross,
                                         TopMost = true,
                                         ShowInTaskbar = false };
                overlay.MouseDown += (s, e) =>
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        string hex = "#" + (bmp.GetPixel(e.X, e.Y).ToArgb() & 0xffffff).ToString("X6");
                        colors.Remove(hex);
                        colors.Insert(0, hex);
                        Copy(hex, false);
                    }
                    overlay.Close();
                };
                overlay.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Escape)
                        overlay.Close();
                };
                overlay.FormClosed += delegate
                {
                    bmp.Dispose();
                };
                overlay.Show();
                overlay.Activate();
            },
            false);
    }
}
