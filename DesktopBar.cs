using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using CancellationTokenSource=System.Threading.CancellationTokenSource;

partial class Launcher
{
    readonly List<Strip> strips=new List<Strip>();
    readonly Timer barTick=new Timer{Interval=1000};
    readonly Timer peaks=new Timer{Interval=100};
    readonly BarAudio barAudio=new BarAudio();
    List<DesktopWindow> tasks=new List<DesktopWindow>();
    readonly Dictionary<string,Bitmap> taskImages=new Dictionary<string,Bitmap>();
    CancellationTokenSource barToken;
    int readers;
    readonly List<CancellationTokenSource> retired=new List<CancellationTokenSource>();
    void ReleaseReaders()
    {
        if(readers!=0)return;
        foreach(var old in retired)old.Dispose();
        retired.Clear();
    }
    string song="",songKey="",foreground="",barMessage="";
    Bitmap album;
    Color albumTone;
    static Color CoverTone(Bitmap cover)
    {
        int red=0,green=0,blue=0;
        for(int i=1;i<10;i+=2)for(int j=1;j<10;j+=2){
            var c=cover.GetPixel(i*cover.Width/10,j*cover.Height/10);
            red+=c.R;green+=c.G;blue+=c.B;
        }
        return Color.FromArgb(12+red/125,12+green/125,12+blue/125);
    }
    MediaReader.Track barTrack;
    IntPtr front;
    bool micMuted,muted,mediaReading,taskReading,barRestart;
    int micLevel=-1,volumeLevel=-1,beat;
    bool adjustingAudio;
    DateTime clearMessage;
    readonly float[] waveform=new float[8];
    readonly Queue<string> pendingBar=new Queue<string>();
    bool? charging;
    bool lowBattery;
    readonly Queue<string> events=new Queue<string>();
    string barFile { get {return Path.Combine(home,"bar.css");} }
    bool Widget(string name){return (opt.DesktopBar || retracting) && opt.HasWidget(name);}
    BarAudio.SpectrumWorker spectrum;
    DateTime retrySpectrum;
    void StopSpectrum()
    {
        if(spectrum!=null)spectrum.Stop();
        spectrum=null;
    }
    bool meterWasQuiet;
    void MeterTick(object sender,EventArgs e)
    {
        if(!opt.ShowMeter() || strips.All(b=>b.Full||!b.HasMeter)){
            StopSpectrum();peaks.Stop();return;
        }
        if(opt.Spectrum && spectrum!=null && spectrum.Failed){
            StopSpectrum();retrySpectrum=DateTime.UtcNow.AddSeconds(15);
        }
        if(opt.Spectrum && spectrum==null && DateTime.UtcNow>=retrySpectrum)spectrum=new BarAudio.SpectrumWorker();
        if(spectrum!=null){
            peaks.Interval=33;spectrum.Copy(waveform);
        }else{
            peaks.Interval=65;
            Array.Copy(waveform,1,waveform,0,waveform.Length-1);
            waveform[waveform.Length-1]=barAudio.Peak();
        }
        bool quiet=true;
        for(int i=0;i<waveform.Length;i++){
            if(waveform[i]<.0001f)waveform[i]=0;
            else quiet=false;
        }
        if(!quiet || !meterWasQuiet)foreach(var b in strips)if(!b.Full)b.RedrawMeter();
        meterWasQuiet=quiet;
    }
    void InitBar()
    {
        motionTick.Tick+=MotionFrame;
        barTick.Tick+=delegate{RefreshBar();if(beat%2==0)CheckDelayedYasb();};
        peaks.Tick+=MeterTick;
        mediaTick.Tick+=delegate{if(!mediaReading)RequestMedia();};
        if(!Environment.GetCommandLineArgs().Contains("--no-bar") && (opt.DesktopBar || opt.YasbEnabled))
            SwitchProvider(opt.DesktopBar,opt.YasbEnabled,true);
    }
    readonly Timer motionTick=new Timer{Interval=15};
    readonly Stopwatch motionWatch=new Stopwatch();
    bool retracting;
    void AnimateToggle()
    {
        motionTick.Stop();
        if(drop!=null)drop.Close();
        if(opt.BarMotion==0 || !SystemInformation.IsMenuAnimationEnabled){
            ReloadBar();return;
        }
        if(opt.DesktopBar)ReloadBar(true);
        if(strips.Count==0){StopBar();return;}
        retracting=!opt.DesktopBar;
        motionWatch.Restart();
        motionTick.Start();
    }
    void MotionFrame(object sender,EventArgs e)
    {
        double t=motionWatch.Elapsed.TotalMilliseconds/Math.Max(1.0,opt.BarMotion);
        foreach(var b in strips)b.Reveal(BarLayout.Reveal(t,retracting));
        if(t>=1){
            motionTick.Stop();
            if(retracting)StopBar();
        }
    }
    void StopBar()
    {
        motionTick.Stop();retracting=false;
        if(drop!=null)drop.Close();
        barTick.Stop();peaks.Stop();StopMedia();StopSpectrum();pendingBar.Clear();charging=null;lowBattery=false;
        if(barToken!=null){barToken.Cancel();retired.Add(barToken);barToken=null;ReleaseReaders();}
        foreach(var b in strips)b.Dispose();
        strips.Clear();
        foreach(var pic in taskImages.Values)if(pic!=null)pic.Dispose();
        taskImages.Clear();tasks.Clear();barAudio.Dispose();
        if(album!=null)album.Dispose();
        album=null;barTrack=null;song=songKey=foreground=barMessage="";
        Array.Clear(waveform,0,waveform.Length);
    }
    void QueueBarReload()
    {
        if(barRestart || IsDisposed || Disposing || !IsHandleCreated)return;
        barRestart=true;
        BeginInvoke(new Action(delegate{barRestart=false;if(!switchingBar&&!IsDisposed&&!Disposing)ReloadBar();}));
    }
    void ReloadBar(bool animate=false)
    {
        bool hadFocus=Visible && IsHandleCreated && Native.GetForegroundWindow()==Handle;
        try { RebuildBar(animate); }
        finally {
            if(hadFocus && Visible && !Disposing && !IsDisposed){
                // A newly created strip can transiently take activation on some desktops.
                IntPtr foreground=Native.GetForegroundWindow();
                if(strips.Any(b=>b.IsHandleCreated && b.Handle==foreground))Activate();
                ResumeTyping();
            }
        }
    }
    void RebuildBar(bool animate)
    {
        StopBar();
        if(!opt.DesktopBar)return;
        opt.NormalizeBar();
        try {
            Theme palette=Theme.Current;
            if(!opt.BarSync) {
                try {
                    if(String.IsNullOrEmpty(opt.BarTheme)){
                        if(!File.Exists(barFile))File.WriteAllText(barFile,Theme.Presets[Theme.DefaultName]);
                        palette=Theme.Parse(Theme.Read(home,"bar.css"));
                    }else palette=Theme.Parse(Theme.Read(themeDir,opt.BarTheme));
                }catch(Exception ex){Startup.Trace(ex.Message);Notice("Bar theme unavailable · using launcher theme");}
            }
            barToken=new CancellationTokenSource();
            foreach(var screen in Screen.AllScreens.Where(s=>opt.BarAllScreens||s.Primary)) {
                var b=new Strip(this,screen,palette);
                strips.Add(b);b.Install(animate);
            }
            beat=0;
            RefreshBar();barTick.Start();
            peaks.Enabled=opt.ShowMeter();
        } catch(Exception ex) {
            StopBar();
            Startup.Trace("Desktop bar: "+ex);
            Notice("Desktop bar unavailable · "+ex.Message);
        }
    }
    void BarEvent(string text)
    {
        if(!opt.DesktopBar)return;
        events.Enqueue(DateTime.Now.ToString("HH:mm")+"  "+text);
        while(events.Count>20)events.Dequeue();
        if(text.StartsWith("Volume") || text.StartsWith("Microphone") || text.StartsWith("Speakers") || barMessage==""){
            barMessage=text;clearMessage=DateTime.UtcNow.AddSeconds(3);
        } else {
            if(pendingBar.Count>=5)pendingBar.Dequeue();
            pendingBar.Enqueue(text);
        }
        foreach(var b in strips)b.Invalidate();
    }
    IntPtr namedWindow;
    uint namedPid;
    string namedApp;
    [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
    string ActiveApp(IntPtr window)
    {
        if(window==IntPtr.Zero || window==GetShellWindow())return "Desktop";
        uint pid;GetWindowThreadProcessId(window,out pid);
        if(namedWindow==window && namedPid==pid && namedApp!=null)return namedApp;
        try{
            string name;
            using(var process=Process.GetProcessById((int)pid))name=process.ProcessName;
            if(name.Equals("explorer",StringComparison.OrdinalIgnoreCase)){
                var caption=new StringBuilder(32);
                GetWindowText(window,caption,caption.Capacity);
                if(caption.ToString()=="Program Manager" || caption.Length==0)return "Desktop";
            }
            namedWindow=window;namedPid=pid;
            return namedApp=BarLayout.AppName(name);
        }catch(Exception){return "";}
    }
    int lastBattery=-1, lastMinute=-1;
    bool lastReady,lastBusy,lastAwake,lastPomo;
    void RefreshBar()
    {
        if(barToken==null)return;
        if(drop==null && strips.All(s=>s.Full)){mediaTick.Stop();peaks.Stop();StopSpectrum();return;}
        var oldFront=front;
        var oldTitle=foreground;
        var oldMessage=barMessage;
        int battery=-1;
        if(DateTime.UtcNow>=clearMessage) {
            barMessage=pendingBar.Count==0?"":pendingBar.Dequeue();
            if(barMessage!="")clearMessage=DateTime.UtcNow.AddSeconds(3);
        }
        if(Widget("Battery")){
            var power=SystemInformation.PowerStatus;
            if(power.BatteryLifePercent<=1 && power.BatteryChargeStatus!=BatteryChargeStatus.Unknown &&
               (power.BatteryChargeStatus&BatteryChargeStatus.NoSystemBattery)==0 && power.PowerLineStatus!=PowerLineStatus.Unknown){
                bool plug=power.PowerLineStatus==PowerLineStatus.Online;
                battery=(int)Math.Round(100*power.BatteryLifePercent)+(plug?101:0);
                if(charging.HasValue && charging.Value!=plug)BarEvent(plug?"Power connected":"On battery");
                charging=plug;
                bool low=!plug && power.BatteryLifePercent<=.2f;
                if(low && !lowBattery)BarEvent("Low battery · "+Math.Round(power.BatteryLifePercent*100)+"%");
                lowBattery=low;
            }
        }
        front=Native.GetForegroundWindow();
        if(Widget("Window title")) {
            if(opt.BarFullTitle){
                var title=new StringBuilder(256);
                GetWindowText(front,title,title.Capacity);
                foreground=title.ToString();
            }else foreground=ActiveApp(front);
        }
        if(beat%10==0)barAudio.Dispose();
        int oldMic=micLevel,oldVolume=volumeLevel;
        bool wasMuted=muted,wasMicMuted=micMuted;
        if(drop!=null || Widget("Microphone"))micLevel=barAudio.Read(true,out micMuted);
        if(drop!=null || Widget("Volume"))volumeLevel=barAudio.Read(false,out muted);
        if(beat>0 && !adjustingAudio) {
            if(Widget("Microphone") && oldMic>=0 && micLevel>=0 && wasMicMuted!=micMuted)
                BarEvent(micMuted?"Microphone · Muted":"Microphone · On");
            if(Widget("Volume") && oldVolume>=0 && volumeLevel>=0 && (oldVolume!=volumeLevel || wasMuted!=muted))
                BarEvent(muted?"Speakers · Muted":"Volume · "+volumeLevel+"%");
        }
        if((beat%opt.TaskPeriod()==0 || front!=oldFront) && Widget("Tasks") && !taskReading)ReadTasks();
        SyncMedia();
        if(!peaks.Enabled && opt.ShowMeter() && strips.Any(b=>!b.Full && b.HasMeter))
            peaks.Start();
        if(!opt.On("Media")){song=songKey="";barTrack=null;barReader=null;if(album!=null)album.Dispose();album=null;}
        if(drop!=null)drop.Invalidate();
        bool busy=chat!=null && chat.Busy;
        int minute=(int)((DateTime.Now.Ticks/TimeSpan.TicksPerMinute)%Int32.MaxValue);
        bool redraw=beat==0 || oldMessage!=barMessage || oldTitle!=foreground || front!=oldFront ||
            oldMic!=micLevel || oldVolume!=volumeLevel || wasMuted!=muted || wasMicMuted!=micMuted ||
            lastBattery!=battery || busy!=lastBusy || lastReady!=ready || lastAwake!=awake ||
            lastPomo!=pomo.Active || pomo.Active || (awake && caffeineUntil>0) ||
            opt.BarSeconds || lastMinute!=minute;
        lastReady=ready;lastBusy=busy;lastAwake=awake;lastPomo=pomo.Active;
        lastBattery=battery;lastMinute=minute;
        foreach(var b in strips)if(!b.Full && (redraw || b.ClockDetail))b.Invalidate();
        beat++;
    }
    async void ReadTasks()
    {
        taskReading=true;readers++;
        var job=barToken;
        int limit=opt.BarTaskLimit;
        int iconPixels=strips.Select(b=>b.TaskIconPixels).DefaultIfEmpty(32).Max();
        var order=tasks.Select(w=>w.Handle).ToList();
        var known=new HashSet<string>(taskImages.Keys);
        var icons=new Dictionary<string,Bitmap>();
        try {
            var list=await Task.Run(delegate {
                var windows=WindowsList().Take(limit).OrderBy(w=>{
                    int i=order.IndexOf(w.Handle);return i<0?int.MaxValue:i;
                }).ToList();
                foreach(var w in windows) {
                    if(job.IsCancellationRequested)break;
                    if(!known.Add(w.App))continue;
                    try {
                        using(var proc=Process.GetProcessById((int)w.Pid))
                            icons[w.App]=PanelArt.LoadIcon(proc.MainModule.FileName,iconPixels);
                    } catch(Exception){icons[w.App]=null;}
                }
                return windows;
            });
            if(job!=barToken)return;
            bool changed=tasks.Count!=list.Count || !tasks.Select(w=>w.Handle).SequenceEqual(list.Select(w=>w.Handle));
            tasks=list;
            foreach(var key in taskImages.Keys.Where(k=>!tasks.Any(w=>w.App==k)).ToArray()) {
                if(taskImages[key]!=null)taskImages[key].Dispose();
                taskImages.Remove(key);
            }
            foreach(var pair in icons)taskImages[pair.Key]=pair.Value;
            if(changed || icons.Count>0)foreach(var b in strips)b.Invalidate();
            icons.Clear();
        } catch(Exception e){Debug.WriteLine(e.Message);}
        finally {foreach(var pic in icons.Values)if(pic!=null)pic.Dispose();taskReading=false;readers--;ReleaseReaders();}
    }
    readonly Timer mediaTick=new Timer{Interval=200};
    MediaReader barReader;
    int playbackVersion;
    bool mediaPending;
    void StopMedia()
    {
        mediaTick.Stop();barReader=null;mediaPending=false;playbackVersion++;
    }
    bool NeedsMedia()
    {
        return barToken!=null && opt.On("Media") && (drop!=null ||
            (Widget("Media") && strips.Any(b=>!b.Full)));
    }
    void SyncMedia()
    {
        if(!NeedsMedia()){mediaTick.Stop();return;}
        if(mediaTick.Enabled)return;
        mediaTick.Interval=200;mediaTick.Start();RequestMedia();
    }
    void RequestMedia()
    {
        if(!NeedsMedia())return;
        if(mediaReading){mediaPending=true;return;}
        ReadMedia();
    }
    void RepaintMedia()
    {
        if(drop!=null)drop.Invalidate();
        foreach(var strip in strips)strip.Invalidate();
    }
    async void LoadBarArt(CancellationTokenSource job,MediaReader reader,MediaReader.Track track)
    {
        readers++;
        Bitmap next=null;
        try{
            next=await Task.Run(()=>reader.Artwork(track),job.Token);
            if(job!=barToken || track.Key!=songKey || !opt.On("Media") || next==null)return;
            if(album!=null)album.Dispose();
            album=next;next=null;albumTone=CoverTone(album);RepaintMedia();
        }catch(OperationCanceledException){}
        catch(Exception ex){Debug.WriteLine(ex.Message);}
        finally{track.Properties=null;if(next!=null)next.Dispose();readers--;ReleaseReaders();}
    }
    async void ReadMedia()
    {
        mediaReading=true;readers++;
        var job=barToken;
        int version=playbackVersion;
        var reader=barReader;
        bool needTimeline=drop!=null;
        try{
            var track=await Task.Run(delegate{
                if(reader==null)reader=new MediaReader(job.Token);
                return reader.Read(false,true,needTimeline);
            },job.Token);
            if(job!=barToken || !NeedsMedia() || version!=playbackVersion)return;
            barReader=reader;
            mediaTick.Interval=opt.MediaDelay(track!=null,track!=null && track.Playing,drop!=null);
            string key=track==null?"":track.Key;
            bool changed=key!=songKey;
            bool state=barTrack!=null && track!=null && barTrack.Playing!=track.Playing;
            barTrack=track;
            if(changed){
                if(album!=null)album.Dispose();
                album=null;songKey=key;
                song=track==null?"":BarLayout.MediaLabel(track.Title,track.Artist,false);
                if(track!=null)LoadBarArt(job,reader,track);
            }else if(track!=null)track.Properties=null;
            if(changed || state)RepaintMedia();
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(job==barToken){barReader=null;mediaTick.Interval=opt.LowCpu?4000:1500;}
            Debug.WriteLine(ex.Message);
        }finally{
            mediaReading=false;readers--;ReleaseReaders();
            if(mediaPending){mediaPending=false;RequestMedia();}
        }
    }
    sealed class Strip:Form
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct AppData {public uint size;public IntPtr hwnd;public uint callback,edge;public Rect rect;public IntPtr param;}
        [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint message,ref AppData data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int RegisterWindowMessage(string name);
        readonly int taskbarCreated=RegisterWindowMessage("TaskbarCreated");
        const int Callback=0x8000+401;
        readonly Launcher app;
        readonly Screen monitor;
        readonly Theme theme;
        readonly Font face,symbol;
        readonly float dpi;
        readonly ToolTip hint=new ToolTip{InitialDelay=350,ReshowDelay=100};
        readonly List<Tuple<Rectangle,string,string>> zones=new List<Tuple<Rectangle,string,string>>();
        public int TaskIconPixels {get{return P(app.opt.BarIconSize);}}
        int P(int n){return (int)Math.Round(n*dpi);}
        bool registered,positioning,closing,placed;
        public bool Full;
        Rectangle MeterBox;
        public bool HasMeter{get{return !MeterBox.IsEmpty;}}
        public void RedrawMeter(){if(!MeterBox.IsEmpty)Invalidate(MeterBox);}
        public bool ClockDetail {get{return hover=="Clock";}}
        string hover="";
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}
        }
        public Strip(Launcher owner,Screen screen,Theme theme)
        {
            clickTimer.Tick+=delegate{
                if(clickWatch.ElapsedMilliseconds>=210 || !Visible){clickTimer.Stop();pressed="";}
                Invalidate(pressArea);
            };
            scroll.Tick+=delegate{
                if(Full || !Visible || mediaBox.IsEmpty){scroll.Stop();return;}
                if(waitFrames>0){waitFrames--;return;}
                if(app.opt.BarYasbMedia){
                    offset=BarLayout.LoopStep(offset,Math.Max(1,P(1)),loopPixels);
                    if(offset==0)waitFrames=16;
                }else{
                    offset=BarLayout.ScrollStep(offset,travel,Math.Max(1,P(1)),ref direction);
                    if(offset==0 || offset==travel)waitFrames=30;
                }
                Invalidate(mediaBox);
            };
            app=owner;monitor=screen;this.theme=theme;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;StartPosition=FormStartPosition.Manual;
            BackColor=theme.Background;Text="Raybear Desktop Bar";
            dpi=Native.DisplayScale(screen.Bounds);
            face=ThemeFonts.Face(theme.EffectiveFont(app.opt.Font),P(12));
            symbol=new Font("Segoe MDL2 Assets",P(15),GraphicsUnit.Pixel);
        }
        AppData Data(){return new AppData{size=(uint)Marshal.SizeOf(typeof(AppData)),hwnd=Handle,callback=Callback,edge=1};}
        public void Install(bool animate)
        {
            var data=Data();
            registered=SHAppBarMessage(0,ref data)!=UIntPtr.Zero;
            if(!registered)throw new InvalidOperationException("Windows refused the top edge");
            Place();
            if(animate)Reveal(0);
            Show();
            if(app.opt.BarEffects)WindowAppearance.Apply(this,app.opt);
        }
        Rectangle reserved,lastReveal;
        public void Reveal(double progress)
        {
            int h=Math.Max(1,(int)Math.Round(Height*progress));
            int diameter=Math.Min(h,P(app.opt.BarRadius*2));
            var clip=new Rectangle(diameter,Height,Width,h);
            if(clip==lastReveal)return;
            lastReveal=clip;
            if(diameter>0){
                using(var path=PanelArt.Round(0,0,Width,h,diameter))Region=new Region(path);
            }else Region=h==Height?null:new Region(new Rectangle(0,0,Width,h));
        }
        void Place()
        {
            if(positioning||!registered||closing)return;
            positioning=true;
            try {
                var d=Data();var area=monitor.Bounds;
                int height=P(app.opt.BarHeight)+P(app.opt.BarTop);
                d.rect=new Rect{Left=area.Left,Right=area.Right,Top=area.Top,Bottom=area.Top+height};
                SHAppBarMessage(2,ref d);
                d.rect.Bottom=d.rect.Top+height;
                if(placed && reserved==Rectangle.FromLTRB(d.rect.Left,d.rect.Top,d.rect.Right,d.rect.Bottom))return;
                SHAppBarMessage(3,ref d);
                placed=true;
                reserved=Rectangle.FromLTRB(d.rect.Left,d.rect.Top,d.rect.Right,d.rect.Bottom);
                Bounds=BarLayout.Inset(reserved,P(app.opt.BarSides),P(app.opt.BarTop));
                Reveal(1);
            } finally {positioning=false;}
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            if(!closing && registered) {
                if(m.Msg==Callback) {
                    int id=m.WParam.ToInt32();
                    if(id==1 && !positioning)Place();
                    if(id==2){Full=m.LParam!=IntPtr.Zero;Visible=!Full;}
                } else if(m.Msg==taskbarCreated || m.Msg==0x7e ||
                          (m.Msg==0x02E0 && !positioning && (m.WParam.ToInt64()&65535)!=Math.Round(96*dpi)))app.QueueBarReload();
                else if(m.Msg==0x47 && !positioning){var d=Data();SHAppBarMessage(9,ref d);}
            }
            base.WndProc(ref m);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing&&!closing){
                closing=true;
                if(registered && IsHandleCreated){var d=Data();registered=false;SHAppBarMessage(1,ref d);}
                ClearCover();clickTimer.Dispose();scroll.Dispose();hint.Dispose();face.Dispose();symbol.Dispose();
            }
            base.Dispose(disposing);
        }
        string Hit(Point p)
        {
            var zone=zones.FirstOrDefault(z=>z.Item1.Contains(p));
            return zone==null?"":zone.Item2;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string id=Hit(e.Location);
            if(id==hover)return;
            hover=id;
            var z=zones.FirstOrDefault(h=>h.Item2==id);
            hint.SetToolTip(this,z==null?"":z.Item3);
            Cursor=z==null?Cursors.Default:Cursors.Hand;
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover="";Invalidate();}
        readonly Timer clickTimer=new Timer{Interval=15};
        readonly Stopwatch clickWatch=new Stopwatch();
        string pressed="";
        Rectangle pressArea;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(!app.opt.BarClicks || !SystemInformation.IsMenuAnimationEnabled)return;
            var hit=zones.FirstOrDefault(z=>z.Item1.Contains(e.Location));
            if(hit==null)return;
            if(!pressArea.IsEmpty)Invalidate(pressArea);
            pressed=hit.Item2;pressArea=hit.Item1;
            clickWatch.Restart();clickTimer.Start();Invalidate(pressArea);
        }
        void DrawPress(Graphics g)
        {
            if(pressed=="")return;
            var hit=zones.FirstOrDefault(z=>z.Item2==pressed);
            if(hit==null)return;
            double alpha=BarLayout.ClickStrength(clickWatch.ElapsedMilliseconds);
            if(alpha<=0)return;
            var r=hit.Item1;
            r.Inflate(-1-(int)(P(2)*alpha),-P(3)-(int)(P(2)*alpha));
            if(r.Width<2 || r.Height<2)return;
            using(var b=new SolidBrush(Color.FromArgb((int)(alpha*76),theme.Accent)))
            using(var path=PanelArt.Round(r.X,r.Y,r.Width,r.Height,app.opt.BarPills?Math.Min(r.Width,r.Height):1))g.FillPath(b,path);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            string id=Hit(e.Location);
            if(id=="Media" && e.Button==MouseButtons.Right){
                if(app.opt.BarYasbMedia){alternate=!alternate;last="";Invalidate();return;}
                int previous=app.opt.BarMediaMode;
                app.opt.NextMediaMode();
                if(!app.Save(app.config,app.opt))app.opt.BarMediaMode=previous;
                foreach(var b in app.strips)b.Invalidate();
                return;
            }
            if(id=="Microphone" && e.Button==MouseButtons.Middle){showInput=!showInput;Invalidate();return;}
            if(id=="Microphone" && e.Button==MouseButtons.Right){app.Start("ms-settings:sound");return;}
            if((id=="Control" || id=="Media") && e.Button==MouseButtons.Left){app.OpenDrop(id=="Media",WidgetAnchor(id));return;}
            if(e.Button==MouseButtons.Right)id="settings";
            if(id!="" && (e.Button==MouseButtons.Left||e.Button==MouseButtons.Middle||e.Button==MouseButtons.Right))
                app.BarClick(id,e.Button==MouseButtons.Middle);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if(Hit(e.Location)=="Volume" && app.volumeLevel>=0)
                app.AudioAction(false,Math.Max(0,Math.Min(100,app.volumeLevel+Math.Sign(e.Delta)*2)));
        }
        readonly Timer scroll=new Timer{Interval=50};
        bool showInput;
        int offset,travel,waitFrames,direction=1;
        string last="";
        Rectangle mediaBox;
        int mediaRight,mediaLimit,mediaGap;
        bool partialMedia;
        public Rectangle WidgetAnchor(string id)
        {
            var hit=zones.FirstOrDefault(z=>z.Item2==id);
            return hit==null?Bounds:RectangleToScreen(hit.Item1);
        }
        void Pill(Graphics g,Rectangle r)
        {
            r.Inflate(-1,-P(3));
            if(r.Width<2)return;
            if(!app.opt.BarPills){
                using(var paint=new SolidBrush(theme.Selection))g.FillRectangle(paint,r);
                return;
            }
            using(var bg=new SolidBrush(theme.Selection))
            using(var path=PanelArt.Round(r.X,r.Y,r.Width,r.Height,Math.Min(r.Width,r.Height)))g.FillPath(bg,path);
        }
        static void Feather(Graphics g,Rectangle box,int pixels,bool left,Color background)
        {
            if(pixels<2)return;
            var band=new Rectangle(left?box.Left:box.Right-pixels,box.Top,pixels,box.Height);
            Color clear=Color.FromArgb(0,background);
            using(var fade=new LinearGradientBrush(band,left?background:clear,left?clear:background,0f))
                g.FillRectangle(fade,band);
        }
        bool alternate;
        int loopPixels;
        Bitmap coverLayer,coverSource;
        Color coverEdge;
        void ClearCover()
        {
            if(coverLayer!=null)coverLayer.Dispose();
            coverLayer=coverSource=null;
        }
        void DrawCover(Graphics surface,Rectangle target,Color edge)
        {
            if(coverLayer==null || coverSource!=app.album || coverEdge!=edge || coverLayer.Size!=target.Size){
                ClearCover();
                coverLayer=new Bitmap(target.Width,target.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(coverLayer)){
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    PaintCover(g,new Rectangle(Point.Empty,target.Size),edge);
                }
                coverSource=app.album;coverEdge=edge;
            }
            surface.DrawImageUnscaled(coverLayer,target.Location);
        }
        void PaintCover(Graphics g,Rectangle r,Color edge)
        {
            if(app.opt.BarPills)
                using(var clip=PanelArt.Round(r.X,r.Y,r.Width,r.Height,Math.Min(r.Height,P(14))))
                    g.SetClip(clip,CombineMode.Intersect);
            var art=app.album;
            float h=art.Width*(float)r.Height/r.Width;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            // Clip both layers together and overdraw the shade to eliminate edge seams.
            g.SetClip(r,CombineMode.Intersect);
            var inset=Rectangle.Inflate(r,-P(1),-P(1));
            g.DrawImage(art,inset,0,(art.Height-h)/2,art.Width,h,GraphicsUnit.Pixel);
            var bleed=BarLayout.Overlay(r,P(3));
            using(var fade=new LinearGradientBrush(r,edge,edge,0f)){
                Color shade=Color.FromArgb(187,0,0,0);
                fade.InterpolationColors=new ColorBlend{
                    Positions=new[]{0f,.06f,.24f,.76f,.94f,1f},Colors=new[]{edge,edge,shade,shade,edge,edge}};
                g.FillRectangle(fade,bleed);
            }
            using(var ends=new LinearGradientBrush(r,edge,edge,90f)){
                var clear=Color.FromArgb(0,edge);
                ends.InterpolationColors=new ColorBlend{
                    Positions=new[]{0f,.09f,.32f,.68f,.91f,1f},Colors=new[]{edge,edge,clear,clear,edge,edge}};
                g.FillRectangle(ends,bleed);
            }
        }
        void YasbMedia(Graphics g,ref int right,int limit,int gap,MediaReader.Track track)
        {
            string text=BarLayout.MediaLabel(track.Title,track.Artist,alternate);
            const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
                TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsClipping;
            int length=TextRenderer.MeasureText(g,text,face,Size.Empty,flags).Width;
            int max=TextRenderer.MeasureText(g,"0000000000000000",face,Size.Empty,flags).Width;
            int width=Math.Min(right-limit,Math.Max(P(64),Math.Min(max,length)+P(20)));
            int x=BarLayout.TakeRight(ref right,limit,width,gap);
            mediaBox=Zone(g,x,width,"Media",app.song,false);
            var r=mediaBox;r.Inflate(-1,-P(3));
            Color edge=hover=="Media"?theme.Selection:theme.Background;
            if(app.album!=null && r.Width>0 && r.Height>0)DrawCover(g,r,edge);
            else ClearCover();
            var box=mediaBox;box.Inflate(-P(10),0);
            Color ink=app.album==null?theme.Text:Color.White;
            if(last!=text){offset=0;waitFrames=16;last=text;}
            if(!track.Playing){
                scroll.Stop();
                Draw(g,new Rectangle(x+P(5),0,P(18),Height),"\uE769",symbol,ink,true);
                box.X+=P(15);box.Width-=P(15);
                Draw(g,box,text,face,ink,false);return;
            }
            if(length<=box.Width || !app.opt.AnimateMedia()){
                scroll.Stop();offset=0;Draw(g,box,text,face,ink,true);return;
            }
            loopPixels=length+P(12);
            offset%=loopPixels;
            if(!Full && !scroll.Enabled)scroll.Start();
            var saved=g.Save();
            g.SetClip(box,CombineMode.Intersect);
            for(int i=0;i<2;i++)
                TextRenderer.DrawText(g,text,face,new Rectangle(box.X-offset+i*loopPixels,0,length+2,Height),ink,flags);
            g.Restore(saved);
            var band=Rectangle.Intersect(box,r);
            int pixels=Math.Min(P(9),band.Width/4);
            if(offset>0)Feather(g,band,pixels,true,edge);
            Feather(g,band,pixels,false,edge);
        }
        void PaintMedia(Graphics g,ref int right,int limit,int gap)
        {
            mediaBox=Rectangle.Empty;
            var t=app.barTrack;
            bool compact=!app.opt.BarYasbMedia && app.opt.BarMediaMode==0;
            if(t==null || !app.Widget("Media") || !app.opt.On("Media") || right-limit<P(compact?32:64)){
                scroll.Stop();ClearCover();last="";return;
            }
            if(app.opt.BarYasbMedia){YasbMedia(g,ref right,limit,gap,t);return;}
            string text=BarLayout.MediaLabel(t.Title,t.Artist,app.opt.BarMediaMode==1);
            const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
                TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsClipping;
            int length=TextRenderer.MeasureText(g,text,face,Size.Empty,flags).Width+P(2);
            int available=right-limit;
            int artSize=BarLayout.CoverSize(Height,P(5),P(30),available,P(compact?2:60),app.album!=null);
            int leading=artSize==0?P(12):P(5)+artSize+P(8);
            int trailing=P(12);
            int w=compact?Math.Min(available,Math.Max(P(32),artSize+P(10))):Math.Min(available,Math.Max(P(64),P(152)+leading+trailing));
            int x=BarLayout.TakeRight(ref right,limit,w,gap);
            mediaBox=Zone(g,x,w,"Media",app.song,false);
            var r=mediaBox;r.Inflate(-1,-P(3));
            Color bg=hover=="Media"?theme.Selection:(app.album==null || !app.opt.BarMediaTint)?theme.Background:app.albumTone;
            using(var brush=new SolidBrush(bg)){
                if(app.opt.BarPills){
                    using(var path=PanelArt.Round(r.X,r.Y,r.Width,r.Height,Math.Min(P(16),r.Height)))
                        g.FillPath(brush,path);
                }else g.FillRectangle(brush,r);
            }
            if(artSize>0){
                var artBox=new Rectangle(x+(compact?(w-artSize)/2:P(5)),(Height-artSize)/2,artSize,artSize);
                var state=g.Save();
                using(var path=PanelArt.Round(artBox.X,artBox.Y,artSize,artSize,Math.Min(P(8),artSize)))
                    g.SetClip(path,CombineMode.Intersect);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(app.album,artBox);
                g.Restore(state);
            }
            if(compact){
                scroll.Stop();last="";
                if(artSize==0)Draw(g,mediaBox,"\uE8D6",symbol,theme.Text,true);
                return;
            }
            var box=new Rectangle(x+leading,0,w-leading-trailing,Height);
            if(text!=last){offset=0;waitFrames=30;direction=1;last=text;}
            Color ink=app.album==null || hover=="Media" || !app.opt.BarMediaTint?theme.Text:Color.White;
            if(!t.Playing || !app.opt.AnimateMedia() || length<=box.Width){
                scroll.Stop();offset=0;Draw(g,box,text,face,ink,false);return;
            }
            travel=length-box.Width;
            offset=Math.Min(offset,travel);
            if(!scroll.Enabled && !Full)scroll.Start();
            var saved=g.Save();
            g.SetClip(box,CombineMode.Intersect);
            TextRenderer.DrawText(g,text,face,new Rectangle(box.X-offset,0,length+2,Height),ink,flags);
            var band=Rectangle.Intersect(box,r);
            int fade=Math.Min(P(14),box.Width/4);
            if(offset>0)Feather(g,band,fade,true,bg);
            if(offset<travel)Feather(g,band,fade,false,bg);
            g.Restore(saved);
        }
        Rectangle Zone(Graphics g,int x,int w,string id,string tip,bool selected)
        {
            var r=new Rectangle(x,0,w,Height);
            if(!partialMedia)zones.Add(Tuple.Create(r,id,tip));
            if(id==hover||selected)Pill(g,r);
            return r;
        }
        void Draw(Graphics g,Rectangle r,string text,Font font,Color c,bool centered)
        {
            if(r.Width<1)return;
            TextRenderer.DrawText(g,text,font,r,c,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|
                (centered?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        void DrawMeter(Graphics g)
        {
            using(var ink=new SolidBrush(theme.Accent))for(int i=0;i<8;i++){
                int h=P(2)+(int)(Math.Sqrt(app.waveform[i])*P(18));
                g.FillRectangle(ink,MeterBox.Left+P(2+i*4),(Height-h)/2,P(2),h);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            if(!MeterBox.IsEmpty && MeterBox.Contains(e.ClipRectangle)){
                if(hover=="Visualizer")Pill(g,MeterBox);
                DrawMeter(g);DrawPress(g);return;
            }
            // A marquee frame changes only the media tile. Keep the existing hit zones.
            if(scroll.Enabled && !mediaBox.IsEmpty && mediaBox.Contains(e.ClipRectangle)
                && app.barTrack!=null && app.barTrack.Playing && app.opt.AnimateMedia()){
                int edge=mediaRight;
                partialMedia=true;
                try{PaintMedia(g,ref edge,mediaLimit,mediaGap);DrawPress(g);}
                finally{partialMedia=false;}
                return;
            }
            zones.Clear();MeterBox=Rectangle.Empty;
            var opt=app.opt;
            int gap=P(opt.BarGap),pad=P(6),size=P(30);
            bool message=app.barMessage!="";
            bool detail=hover=="Clock" && !message;
            int clock=BarLayout.ClockWidth(Width,message||detail?P(238):app.Widget("Clock")?P(opt.BarSeconds?180:154):0);
            int leftLimit=(Width-clock)/2-pad,rightLimit=(Width+clock)/2+pad;
            if(clock>0) {
                string label=message?app.barMessage:detail?(app.pomo.Active?app.PomoText():DateTime.Now.ToString("ddd dd MMM yyyy  HH:mm:ss")):DateTime.Now.ToString(opt.BarSeconds?"ddd dd MMM  H:mm:ss":"ddd dd MMM  H:mm");
                Draw(g,Zone(g,(Width-clock)/2,clock,"Clock","Clock · notification history",message),label,face,message?theme.Accent:theme.Text,true);
            }
            int left=pad;
            if(app.Widget("Home")){
                var logo=Zone(g,left,size,"Home","Open Raybear",false);
                g.DrawIcon(app.Icon,new Rectangle(logo.X+P(5),(Height-P(20))/2,P(20),P(20)));
                left+=size+gap;
            }
            if(app.Widget("Search") && left+size<=leftLimit){
                Draw(g,Zone(g,left,size,"Search","Quick launch",false),"\uE721",symbol,theme.Text,true);
                left+=size+gap;
            }
            if(app.Widget("Tasks"))foreach(var win in app.tasks) {
                if(left+size>leftLimit-(app.Widget("Window title")?P(54):0))break;
                bool active=win.Handle==app.front;
                var r=Zone(g,left,size,"task/"+win.Handle.ToInt64(),opt.BarFullTitle?win.Title:BarLayout.AppName(win.App),active);
                int iconSize=P(opt.BarIconSize);
                Bitmap pic;
                if(app.taskImages.TryGetValue(win.App,out pic)&&pic!=null)
                    g.DrawImage(pic,left+(size-iconSize)/2,(Height-iconSize)/2,iconSize,iconSize);
                else Draw(g,r,win.App.Substring(0,1).ToUpperInvariant(),face,theme.Text,true);
                if(active)using(var ink=new SolidBrush(theme.Accent))g.FillRectangle(ink,left+P(10),Height-P(3),P(10),P(2));
                left+=size+gap;
            }
            if(app.Widget("Window title") && app.foreground!="" && leftLimit-left>P(44)){
                int measured=TextRenderer.MeasureText(g,app.foreground,face,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;
                int width=Math.Min(leftLimit-left,Math.Min(measured+P(18),opt.BarFullTitle?Width:P(160)));
                var labelBox=Zone(g,left,width,"Window title","Switch windows",false);
                labelBox.Inflate(-P(8),0);
                Draw(g,labelBox,app.foreground,face,theme.Text,false);
            }
            int right=Width-pad;
            Action<string,string,string,string,int,bool> item=(id,icon,label,tip,w,active)=>{
                if(!app.Widget(id))return;
                int width=P(w);
                int pos=BarLayout.TakeRight(ref right,rightLimit,width,gap);
                if(pos<0)return;
                Zone(g,pos,width,id,tip,active);
                Color color=active?theme.Accent:theme.Text;
                if(icon!="")Draw(g,new Rectangle(pos,0,size,Height),icon,symbol,color,true);
                if(label!="")Draw(g,new Rectangle(pos+size,0,width-size-P(2),Height),label,face,color,false);
            };
            // Allocate from the outside edge while settings show visual left-to-right order.
            for(int i=opt.BarOrder.Count-1;i>=0;i--){
                switch(opt.BarOrder[i]){
                case "Power":
                    if(opt.On("System") && right-rightLimit>=size*2+gap)item("Power","\uE7E8","","Power options",30,false);
                    break;
                case "Control":
                    item("Control","\uE9E9","","Control center · right-click for bar settings",30,false);
                    break;
                case "Updates":
                    if(app.ready)item("Updates","\uE896","","Install available update",30,true);
                    break;
                case "Battery":
                    var battery=SystemInformation.PowerStatus;
                    if(battery.BatteryChargeStatus!=BatteryChargeStatus.Unknown && (battery.BatteryChargeStatus&BatteryChargeStatus.NoSystemBattery)==0 && battery.BatteryLifePercent<=1)
                        item("Battery",battery.PowerLineStatus==PowerLineStatus.Online?"\uE83E":"\uE850",Math.Round(100*battery.BatteryLifePercent)+"%","Battery settings",68,battery.BatteryLifePercent<.2);
                    break;
                case "Volume":
                    item("Volume",app.muted?"\uE74F":"\uE767",app.volumeLevel<0?"":app.volumeLevel+"%","Mute · scroll for volume",app.volumeLevel<0?30:67,app.muted);
                    break;
                case "Microphone":
                    item("Microphone",app.micLevel<0?"\uE711":app.micMuted?"\uEC54":"\uE720",showInput && app.micLevel>=0?app.micLevel+"%":"","Toggle microphone · middle-click for level · right-click for devices",showInput?68:30,app.micMuted);
                    break;
                case "Caffeine":
                    if(opt.On("Tools"))item("Caffeine","\uE7F4","",app.CaffeineStatus(),30,app.awake);
                    break;
                case "Pomodoro":
                    if(opt.Pomodoro)item("Pomodoro",app.pomo.Paused?"\uE768":"\uE916",app.pomo.Active?PomoFormat(app.pomo.Seconds(app.pomoTime.ElapsedMilliseconds)):"",
                        "Pomodoro · click to manage, middle-click to pause",app.pomo.Active?84:30,app.pomo.Active);
                    break;
                case "Media":
                    mediaRight=right;mediaLimit=rightLimit;mediaGap=gap;
                    PaintMedia(g,ref right,rightLimit,gap);
                    break;
                case "Visualizer":
                    if(app.Widget("Visualizer") && opt.ShowMeter()){
                        int x=BarLayout.TakeRight(ref right,rightLimit,P(36),gap);
                        if(x>=0){
                            MeterBox=Zone(g,x,P(36),"Visualizer",app.spectrum!=null?"Playback spectrum":"Playback level",false);
                            DrawMeter(g);
                        }
                    }
                    break;
                case "Clipboard":
                    if(opt.History)item("Clipboard","\uE77F","","Clipboard history",30,false);
                    break;
                case "Notes":
                    if(app.VaultOn)item("Notes","\uE70B","","New Obsidian note",30,false);
                    break;
                case "Calendar":
                    if(app.CalendarOn)item("Calendar","\uE787","","Today's calendar",30,false);
                    break;
                case "AI":
                    if(opt.AIEnabled)item("AI","\uE8BD","","AI chat",30,app.chat!=null && app.chat.Busy);
                    break;
                case "Wallpaper":
                    item("Wallpaper","\uE91B","","Wallpaper settings",30,false);
                    break;
                }
            }
            DrawPress(g);
        }
    }
}
