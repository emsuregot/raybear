using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    const string BarPage="desktop bar   /   Enter changes   ·   Esc back";
    const string WidgetsPage="widgets   /   Enter toggles   ·   Ctrl+↑↓ moves right-side items";
    void BarMenu(){Push(BarRows(),BarPage);}
    void BarSave(Action change,bool widgets=false)
    {
        if(switchingBar)return;
        string old=json.Serialize(opt);
        change();
        if(!Save(config,opt)){opt=json.Deserialize<Options>(old);return;}
        if(!opt.DesktopBar)events.Clear();
        QueueBarReload();
        BindKeys();
        if(page==BarPage || page==WidgetsPage)SetPage(widgets?WidgetRows():BarRows(),widgets?WidgetsPage:BarPage,input.Text,selected);
        else Hide();
    }
    void SetBar(bool enabled){
        if(page!=BarPage)Hide();
        SwitchProvider(enabled,!enabled && opt.YasbEnabled);
    }
    void EditBar()
    {
        if(!File.Exists(barFile))File.WriteAllText(barFile,Theme.Presets[Theme.DefaultName]);
        Start("notepad.exe","\""+barFile+"\"");
    }
    List<Entry> WidgetRows()
    {
        return new[]{"Home","Search","Tasks","Window title","Clock"}.Concat(opt.BarOrder).Select(name=>new Entry(name,()=>BarSave(delegate{
            if(!opt.BarHidden.Remove(name))opt.BarHidden.Add(name);
        },true),"◉",opt.HasWidget(name)?"On":"Off")).ToList();
    }
    void BarThemes()
    {
        Theme.Seed(themeDir);
        var rows=new List<Entry>();
        rows.Add(new Entry("Follow launcher",()=>BarSave(()=>opt.BarSync=true),"◉",opt.BarSync?"Active":""));
        rows.Add(new Entry("Use custom bar.css",()=>BarSave(delegate{opt.BarSync=false;opt.BarTheme="";}),"◉",
            !opt.BarSync && String.IsNullOrEmpty(opt.BarTheme)?"Active":""));
        foreach(var path in Directory.GetFiles(themeDir,"*.css").OrderBy(f=>f)){
            string name=Path.GetFileName(path);
            try {
                var swatch=Theme.Parse(Theme.Read(themeDir,name));
                rows.Add(new Entry(Path.GetFileNameWithoutExtension(name),
                    ()=>BarSave(delegate{opt.BarSync=false;opt.BarTheme=name;}),"●",
                    !opt.BarSync && opt.BarTheme==name?"Active":"Theme"){Swatch=swatch});
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        }
        rows.Add(new Entry("Open themes folder",()=>Start(themeDir),"↗"));
        Push(rows,"desktop bar   /   themes");
    }
    List<Entry> BarRows()
    {
        var rows=new List<Entry>();
        Action<string,bool,Action> row=(text,value,change)=>rows.Add(new Entry(text,()=>BarSave(change),"◉",value?"On":"Off"));
        rows.Add(new Entry("Enable desktop bar",()=>SetBar(!opt.DesktopBar),"◉",opt.DesktopBar?"On":"Off"));
        rows.Add(new Entry("YASB · start / stop",()=>SwitchProvider(false,!opt.YasbEnabled),"◉",opt.YasbEnabled?"On":"Off"));
        rows.Add(new Entry("Choose yasbc.exe",ChooseYasb,"↗",String.IsNullOrEmpty(opt.YasbController)?"Auto":"Saved"));
        row("Low CPU mode",opt.LowCpu,()=>opt.LowCpu=!opt.LowCpu);
        if(opt.LowCpu)rows.Add(new Entry("Visualizer and scrolling paused",()=>BarSave(()=>opt.LowCpu=false),"◷","Resume"));
        else rows.Add(new Entry("Audio visualizer",()=>BarSave(opt.CycleVisualizer),"♫",opt.VisualizerMode()));
        if(opt.YasbEnabled){
            rows.Add(new Entry("Add Raybear button to YASB",()=>ConfigureYasb(false),"＋","Choose YAML"));
            rows.Add(new Entry("Copy widget YAML",delegate{
                Clipboard.SetText(YasbConfig.Block(Application.ExecutablePath,Environment.NewLine));
                Notice("Paste under widgets and add raybear_link to the left list",false);
            },"▣"));
        }
        rows.Add(new Entry("Remove Raybear button from YASB",()=>ConfigureYasb(true),"−","Choose YAML"));
        row("Show full window title",opt.BarFullTitle,()=>opt.BarFullTitle=!opt.BarFullTitle);
        row("YASB media style",opt.BarYasbMedia,()=>opt.BarYasbMedia=!opt.BarYasbMedia);
        if(opt.BarYasbMedia){
            if(!opt.LowCpu)row("Scroll long media labels",opt.BarYasbScroll,()=>opt.BarYasbScroll=!opt.BarYasbScroll);
        }else{
            rows.Add(new Entry("Media label",()=>BarSave(opt.NextMediaMode),"♫",Options.MediaModes[opt.BarMediaMode]));
            if(!opt.LowCpu)row("Scroll long media labels",opt.BarMediaScroll,()=>opt.BarMediaScroll=!opt.BarMediaScroll);
            row("Tint media background",opt.BarMediaTint,()=>opt.BarMediaTint=!opt.BarMediaTint);
        }
        rows.Add(new Entry("Launch at sign-in · Raybear settings",delegate{Open(false);Settings();},"↗"));
        rows.Add(new Entry("Assign bar shortcuts",delegate{ShowKeybinds(); input.Text="bar:"; input.SelectionStart=input.TextLength;},"⌨"));
        rows.Add(new Entry("Widgets",()=>Push(WidgetRows(),WidgetsPage),"▦"));
        rows.Add(new Entry("Max open windows · "+opt.BarTaskLimit,()=>BarSave(()=>opt.BarTaskLimit=opt.BarTaskLimit>=24?4:opt.BarTaskLimit+4),"▦"));
        rows.Add(new Entry("Task icon size · "+opt.BarIconSize+" px",()=>BarSave(()=>opt.BarIconSize=opt.BarIconSize>=24?12:opt.BarIconSize+1),"◉"));
        row("All displays",opt.BarAllScreens,()=>opt.BarAllScreens=!opt.BarAllScreens);
        rows.Add(new Entry("Bar theme",BarThemes,"●",opt.BarSync?"Launcher":String.IsNullOrEmpty(opt.BarTheme)?"bar.css":Path.GetFileNameWithoutExtension(opt.BarTheme)));
        rows.Add(new Entry("Flush · square corners",()=>BarSave(()=>opt.Preset(false)),"▬"));
        rows.Add(new Entry("Floating · rounded corners",()=>BarSave(()=>opt.Preset(true)),"▭"));
        rows.Add(new Entry("Top margin · "+opt.BarTop+" px",()=>BarSave(()=>opt.BarTop=opt.BarTop>=24?0:opt.BarTop+2),"↕"));
        rows.Add(new Entry("Side margins · "+opt.BarSides+" px",()=>BarSave(()=>opt.BarSides=opt.BarSides>=64?0:opt.BarSides+2),"↔"));
        rows.Add(new Entry("Toggle animation · "+(opt.BarMotion==0?"Off":opt.BarMotion+" ms"),
            ()=>BarSave(()=>opt.BarMotion=opt.BarMotion==0?120:opt.BarMotion==120?180:opt.BarMotion==180?260:0),"◷"));
        row("Animate widget clicks",opt.BarClicks,()=>opt.BarClicks=!opt.BarClicks);
        row("Rounded widget highlights",opt.BarPills,()=>opt.BarPills=!opt.BarPills);
        row("Sync launcher theme",opt.BarSync,()=>opt.BarSync=!opt.BarSync);
        row("Use launcher transparency and backdrop",opt.BarEffects,()=>opt.BarEffects=!opt.BarEffects);
        row("Default mic shortcuts · Alt+M / Ctrl+Alt+M",opt.BarMicKeys,()=>opt.BarMicKeys=!opt.BarMicKeys);
        row("Clock seconds",opt.BarSeconds,()=>opt.BarSeconds=!opt.BarSeconds);
        rows.Add(new Entry("Height · "+opt.BarHeight+" px",()=>BarSave(()=>opt.BarHeight=opt.BarHeight>=52?28:opt.BarHeight+2),"↕"));
        rows.Add(new Entry("Corner radius · "+opt.BarRadius,()=>BarSave(()=>opt.BarRadius=opt.BarRadius>=16?0:opt.BarRadius+2),"◌"));
        rows.Add(new Entry("Widget gap · "+opt.BarGap,()=>BarSave(()=>opt.BarGap=opt.BarGap>=12?0:opt.BarGap+2),"↔"));
        rows.Add(new Entry("Edit bar.css · select in Bar theme",EditBar,"✎"));
        rows.Add(new Entry("Reload bar",QueueBarReload,"↻"));
        rows.Add(new Entry("Restore bar layout",()=>BarSave(delegate{
            opt.BarAllScreens=opt.BarSync=true;opt.BarEffects=opt.BarSeconds=false;
            opt.Spectrum=false;
            opt.BarYasbMedia=opt.BarYasbScroll=true;opt.BarFullTitle=false;
            opt.BarMediaMode=0;opt.BarMediaScroll=opt.BarMediaTint=false;
            opt.BarOrder=new List<string>(Options.RightWidgets);opt.BarTaskLimit=8;opt.BarIconSize=17;
            opt.Preset(false);opt.BarPills=true;opt.BarMotion=180;opt.BarTheme="";opt.BarHeight=34;opt.BarGap=4;opt.BarHidden=new Options().BarHidden;
        }),"↺"));
        return rows;
    }
    void AudioAction(bool inputDevice,int? volume)
    {
        try {
            string label=BarAudio.Change(inputDevice,volume);
            adjustingAudio=true;
            try {barAudio.Dispose();RefreshBar();} finally {adjustingAudio=false;}
            BarEvent(label);
        }catch(Exception){Notice("Audio endpoint unavailable · check Windows sound settings");}
    }
    async void Brightness(int n)
    {
        try {
            bool applied=await Task.Run(delegate{
                bool found=false;
                using(var search=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessMethods"))
                using(var matches=search.Get())foreach(ManagementObject monitor in matches)using(monitor){
                    if(Convert.ToUInt32(monitor.InvokeMethod("WmiSetBrightness",new object[]{(uint)1,(byte)n}))==0)found=true;
                }
                return found;
            });
            if(!IsDisposed)BarEvent(applied?"Brightness · "+n+"%":"Brightness unsupported");
        }catch(Exception){if(!IsDisposed)BarEvent("Brightness unsupported");}
    }
    void BarHistory()
    {
        var rows=events.Reverse().Select(x=>new Entry(x,GoBack,"·","Recent")).ToList();
        if(rows.Count==0)rows.Add(new Entry("No recent bar events",GoBack));
        else rows.Add(new Entry("Clear history",delegate{events.Clear();GoBack();}));
        Push(rows,"recent bar events   /   memory only");
    }
    void MoreMusic()
    {
        var rows=new List<Entry>();
        if(opt.On("Media")){
            rows.Add(new Entry(song==""?"Play or pause":song,()=>NativeMedia(Keys.MediaPlayPause),"♫","Play / pause"));
            rows.Add(new Entry("Next track",()=>NativeMedia(Keys.MediaNextTrack),"▶"));
            rows.Add(new Entry("Previous track",()=>NativeMedia(Keys.MediaPreviousTrack),"◀"));
        }
        if(MusicOn)rows.Add(new Entry("Search Spotify",()=>CommandDraft(opt.Prefix+"play "),"♫"));
        if(rows.Count==0)rows.Add(new Entry("Enable Media in Features",Features));
        Push(rows,"media controls");
    }
    void BarPower()
    {
        if(!opt.On("System")){Features();return;}
        Push(new[]{"lock","sleep","restart","shutdown"}.Select(x=>new Entry(x,()=>Power(x),"◯","System")).ToList(),"power");
    }
    void MoreControls()
    {
        var rows=new List<Entry>{
            new Entry("Workspaces",Workspaces,"▦"),
            new Entry("Switch windows",Switcher,"▦"),
            new Entry("Desktop bar",BarMenu,"▤"),
            new Entry("Windows quick settings",()=>Later(()=>Native.Chord(Keys.LWin,Keys.A),false),"☷"),
            new Entry("Microphone · toggle",()=>AudioAction(true,null),"●"),
            new Entry("Speakers · toggle",()=>AudioAction(false,null),"◀"),
            new Entry("Volume",()=>CommandDraft(opt.Prefix+"volume "),"◀"),
            new Entry("Brightness",()=>CommandDraft(opt.Prefix+"brightness "),"☀"),
            new Entry("Sound devices",()=>Start("ms-settings:sound"),"◀"),
            new Entry("Wi-Fi",()=>Start("ms-settings:network-wifi"),"↗"),
            new Entry("Bluetooth",()=>Start("ms-settings:bluetooth"),"↗"),
            new Entry("Wallpaper",()=>Start("ms-settings:personalization-background"),"▧"),
            new Entry("Recent notifications",BarHistory,"◷"),
            new Entry("Media",BarMusic,"♫"),
            new Entry("Updates",Updates,"↻"),
            new Entry("Raybear settings",Settings,"⚙")
        };
        if(opt.QuicklinksEnabled)rows.Add(new Entry("Quicklinks",LinkMenu));
        if(opt.Pomodoro)rows.Add(new Entry("Pomodoro",()=>CommandDraft(opt.Prefix+"pomo")));
        if(opt.On("Tools"))rows.Add(new Entry("Caffeine · "+CaffeineStatus(),()=>ChangeCaffeine(!awake,0)));
        if(opt.History)rows.Add(new Entry("Clipboard",History));
        if(CalendarOn)rows.Add(new Entry("Today",()=>CommandDraft(opt.Prefix+"today")));
        if(VaultOn)rows.Add(new Entry("Obsidian note",()=>CommandDraft(opt.Prefix+"note ")));
        if(opt.AIEnabled)rows.Add(new Entry("AI chat",()=>Ask("",false)));
        if(opt.On("System"))rows.Add(new Entry("Power",BarPower));
        Push(rows,"control center");
    }
    void BarClick(string id,bool middle)
    {
        try {
            if(id=="Control"){ControlsMenu();return;}
            if(id=="Media" || id=="Visualizer"){
                if(middle && opt.On("Media"))Transport("TryTogglePlayPauseAsync");else BarMusic();
                return;
            }
            if(drop!=null)drop.Close();
            if(id.StartsWith("task/")){
                var w=tasks.FirstOrDefault(x=>"task/"+x.Handle.ToInt64()==id);
                if(w!=null)ToggleTask(w);return;
            }
            switch(id){
                case "Home":case "Search":Open(false);return;
                case "Volume":AudioAction(false,null);return;
                case "Microphone":AudioAction(true,null);return;
                case "Caffeine":if(opt.On("Tools"))ChangeCaffeine(!awake,0);return;
                case "Pomodoro":if(middle && pomo.Active)TogglePomo();else CommandDraft(opt.Prefix+"pomo");return;
                case "Notes":CommandDraft(opt.Prefix+"note ");return;
                case "Calendar":
                    Open(false);
                    if(CalendarOn && calendarJob==null)ReadAgenda(DateTime.Today,1,"",false,"Today");
                    else CalendarMenu();
                    return;
                case "Clipboard":Open(true);return;
                case "AI":Ask("",false);return;
                case "Wallpaper":Start("ms-settings:personalization-background");return;
                case "Battery":Start("ms-settings:batterysaver");return;
            }
            Open(false);
            switch(id){
                case "settings":BarMenu();break;
                case "Window title":Switcher();break;
                case "Clock":if(ready && barMessage.StartsWith("Update ready"))Updates();else BarHistory();break;
                case "Power":BarPower();break;
                case "Updates":Updates();break;
                default:ControlsMenu();break;
            }
        }catch(Exception ex){Notice(ex.Message);}
    }
    bool BarQuery(string cmd)
    {
        if(!cmd.StartsWith("!"))return false;
        var parts=cmd.Substring(1).Split(new[]{' ','\t'},2);
        string verb=parts[0].ToLowerInvariant(),arg=parts.Length==1?"":parts[1].Trim().ToLowerInvariant();
        if(!Options.BarVerbs.Contains(verb) || (!opt.DesktopBar && verb!="bar"))return false;
        shown.Clear();
        Action<string,Action> add=(title,action)=>shown.Add(new Entry(title,action,"▤","Desktop bar"));
        switch(verb){
            case "bar":
                if(arg=="show")add("Show desktop bar",()=>SetBar(true));
                else if(arg=="hide")add("Hide desktop bar",()=>SetBar(false));
                else if(arg=="edit")add("Edit bar.css",EditBar);
                else if(arg=="reload")add("Reload desktop bar",QueueBarReload);
                else {add("Desktop bar settings",BarMenu);add(opt.DesktopBar?"Hide desktop bar":"Show desktop bar",()=>SetBar(!opt.DesktopBar));}
                break;
            case "control":add("Control center",ControlsMenu);break;
            case "mic":add("Toggle microphone",delegate{Hide();AudioAction(true,null);});break;
            case "music":add("Media controls",BarMusic);break;
            case "notifications":add("Recent bar notifications",BarHistory);break;
            case "workspace":WorkspaceCommand(arg);break;
            default:
                int n;
                if(!Options.Percentage(arg,out n))add("Enter a value from 0 to 100",()=>CommandDraft(opt.Prefix+verb+" "));
                else add(verb+" · "+n+"%",delegate{Hide();if(verb=="brightness")Brightness(n);else AudioAction(false,n);});
                break;
        }
        return true;
    }
}
