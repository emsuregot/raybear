using System;
using System.Collections.Generic;
using System.Linq;

public partial class Options
{
    public bool BarMicKeys=true;
    public bool UseMicDefaults(){return DesktopBar && BarMicKeys && !Shortcuts.ContainsKey("bar:mic");}
    public bool DesktopBar, BarAllScreens=true, BarSync=true, BarEffects, BarSeconds;
    public Dictionary<string,List<string>> BarWorkspaces=new Dictionary<string,List<string>>();
    public int BarHeight=34, BarRadius=0, BarGap=4, BarTop=0, BarSides=0, BarMotion=180;
    public bool BarPills=true;
    public string YasbController="";
    public bool Spectrum,LowCpu;
    internal bool AnimateMedia(){return !LowCpu && (BarYasbMedia?BarYasbScroll:BarMediaScroll);}
    internal bool ShowMeter(){return !LowCpu && On("Media") && HasWidget("Visualizer");}
    internal int MediaDelay(bool present,bool playing,bool panel)
    {
        if(panel)return present?250:650;
        if(LowCpu)return !present?2000:playing?700:1000;
        return !present?850:playing?200:350;
    }
    internal int TaskPeriod(){return LowCpu?8:3;}
    internal int AppFallbackDelay(){return LowCpu?180000:30000;}
    public void SelectProvider(bool native,bool yasb)
    {
        YasbEnabled=yasb;
        DesktopBar=native && !yasb;
    }
    public bool BarYasbMedia=true, BarYasbScroll=true, BarFullTitle;
    public bool YasbEnabled,BarMediaScroll,BarMediaTint;
    public int BarMediaMode;
    public static readonly string[] MediaModes={"Cover only","Title","Title and artist"};
    public void NextMediaMode(){BarMediaMode=(BarMediaMode+1)%MediaModes.Length;}
    public int BarTaskLimit=8,BarIconSize=17;
    public static readonly string[] RightWidgets={"Wallpaper","AI","Calendar","Notes","Clipboard","Visualizer","Media",
        "Pomodoro","Caffeine","Microphone","Volume","Battery","Updates","Control","Power"};
    public List<string> BarOrder=new List<string>(RightWidgets);
    public bool MoveWidget(string name,int delta)
    {
        int at=BarOrder.IndexOf(name),to=at+delta;
        if(at<0 || to<0 || to>=BarOrder.Count)return false;
        BarOrder.RemoveAt(at);BarOrder.Insert(to,name);return true;
    }
    public string BarTheme="";
    public void Preset(bool floating)
    {
        BarRadius=floating?12:0;
        BarTop=floating?6:0;
        BarSides=floating?10:0;
    }
    public List<string> BarHidden=new List<string>{"Visualizer","Clipboard","Notes","AI","Calendar","Wallpaper","Updates"};
    public static readonly string[] BarWidgets={
        "Home","Control","Search","Tasks","Window title","Clock","Visualizer","Media","Pomodoro","Caffeine",
        "Clipboard","Notes","AI","Calendar","Microphone","Volume","Battery","Wallpaper","Updates","Power"};
    public void NormalizeBar()
    {
        BarWorkspaces=(BarWorkspaces??new Dictionary<string,List<string>>())
            .Where(kv=>!String.IsNullOrWhiteSpace(kv.Key)&&kv.Value!=null)
            .ToDictionary(kv=>kv.Key,kv=>kv.Value.Where(x=>!String.IsNullOrEmpty(x)).Distinct().Take(12).ToList());
        SelectProvider(DesktopBar,YasbEnabled);
        if(BarMediaMode<0 || BarMediaMode>=MediaModes.Length)BarMediaMode=0;
        BarOrder=(BarOrder??new List<string>()).Where(RightWidgets.Contains).Concat(RightWidgets).Distinct().ToList();
        BarTaskLimit=Math.Max(1,Math.Min(24,BarTaskLimit));
        BarIconSize=Math.Max(12,Math.Min(24,BarIconSize));
        BarTop=Math.Max(0,Math.Min(24,BarTop));
        BarSides=Math.Max(0,Math.Min(64,BarSides));
        BarMotion=Math.Max(0,Math.Min(400,BarMotion));
        BarHeight=Math.Max(28,Math.Min(52,BarHeight));
        BarRadius=Math.Max(0,Math.Min(16,BarRadius));
        BarGap=Math.Max(0,Math.Min(12,BarGap));
        BarHidden=(BarHidden??new List<string>()).Where(BarWidgets.Contains).Distinct().ToList();
    }
    public bool HasWidget(string name){return !BarHidden.Contains(name);}
    public static readonly string[] BarVerbs={"bar","control","mic","volume","brightness","notifications","music","workspace"};
    public static bool Percentage(string arg,out int value)
    {
        return int.TryParse(arg,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out value) && value>=0 && value<=100;
    }
}

internal static class BarLayout
{
    internal static System.Drawing.Rectangle Inset(System.Drawing.Rectangle area,int side,int top)
    {
        side=Math.Min(side,Math.Max(0,(area.Width-180)/2));
        return System.Drawing.Rectangle.FromLTRB(area.Left+side,area.Top+top,area.Right-side,area.Bottom);
    }
    internal static double FocusBlend(double elapsedMs)
    {
        return 1-Math.Pow(.68,Math.Max(0,elapsedMs)/16.0);
    }
    internal static double ClickStrength(long elapsed)
    {
        if(elapsed<0 || elapsed>=210)return 0;
        if(elapsed<45)return 1-Math.Pow(1-elapsed/45.0,3);
        return Math.Pow((210-elapsed)/165.0,2);
    }
    internal static double Reveal(double t,bool hiding)
    {
        t=Math.Max(0,Math.Min(1,t));
        return hiding?1-t*t:1-Math.Pow(1-t,3);
    }
    internal static int WindowCommand(bool minimized,bool foreground)
    {
        return minimized?0xF120:foreground?0xF020:0;
    }
    internal static System.Drawing.Rectangle FitCover(int width,int height,int size)
    {
        double scale=(double)size/Math.Max(width,height);
        int w=Math.Max(1,(int)Math.Round(width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
        return new System.Drawing.Rectangle((size-w)/2,(size-h)/2,w,h);
    }
    internal static int CoverSize(int height,int padding,int cap,int available,int reserve,bool artwork)
    {
        int size=Math.Min(cap,height-2*padding);
        return artwork && size>0 && available>=size+reserve?size:0;
    }
    internal static int ScrollStep(int offset,int travel,int step,ref int direction)
    {
        int next=Math.Max(0,Math.Min(travel,offset+direction*step));
        if(next==travel)direction=-1;
        else if(next==0)direction=1;
        return next;
    }
    internal static System.Drawing.Rectangle Overlay(System.Drawing.Rectangle art,int padding)
    {
        return System.Drawing.Rectangle.Inflate(art,padding,padding);
    }
    internal static int LoopStep(int offset,int step,int period)
    {
        return offset+step>=period?0:offset+step;
    }
    internal static string AppName(string process)
    {
        string name=(process??"").Trim();
        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
        switch(name.ToLowerInvariant()){
            case "":case "dwm":case "shellexperiencehost":return "Desktop";
            case "explorer":return "Explorer";
            case "code":return "VS Code";
            case "code - insiders":return "VS Code Insiders";
            case "msedge":return "Edge";
            case "chrome":return "Chrome";
            case "firefox":return "Firefox";
            case "zen":return "Zen";
            case "windowsterminal":case "openconsole":return "Terminal";
            case "powershell":case "pwsh":return "PowerShell";
            case "winword":return "Word";
            case "excel":return "Excel";
            case "powerpnt":return "PowerPoint";
            case "obs64":return "OBS";
            case "systemsettings":return "Settings";
            case "applicationframehost":return "Windows App";
            default:return Char.ToUpperInvariant(name[0])+name.Substring(1);
        }
    }
    internal static string MediaLabel(string title,string artist,bool shortLabel)
    {
        if(String.IsNullOrWhiteSpace(title))return "";
        return shortLabel || String.IsNullOrWhiteSpace(artist)?title:title+" - "+artist;
    }
    internal static System.Drawing.Point Popup(System.Drawing.Rectangle area,System.Drawing.Rectangle anchor,int w,int h,int gap)
    {
        return new System.Drawing.Point(Math.Max(area.Left,Math.Min(area.Right-w,anchor.Right-w)),
            Math.Max(area.Top,Math.Min(area.Bottom-h,anchor.Bottom+gap)));
    }
    // Reserve the midpoint first. Low priority widgets collapse into Control Center.
    internal static int ClockWidth(int width,int clock)
    {
        return width<clock+168 ? 0 : clock;
    }
    internal static int TakeRight(ref int right,int limit,int size,int gap)
    {
        if(right-size<limit)return -1;
        right-=size;
        int start=right;
        right-=gap;
        return start;
    }
}

internal static class YasbConfig
{
    const string Begin="  # Raybear widget begin";
    const string End="  # Raybear widget end";
    const string Slot="\"raybear_link\", ";
    public static string Block(string exe,string nl)
    {
        if(String.IsNullOrEmpty(exe) || exe.IndexOfAny(new[]{'\r','\n','"','%','&','|','<','>','^','{','}'})>=0)
            throw new FormatException("Choose a simple Raybear installation path");
        string command="exec \""+exe.Replace("'","''")+"\" --yasb-";
        return String.Join(nl,new[]{
            Begin,"  raybear_link:","    type: \"yasb.custom.CustomWidget\"","    options:",
            "      label: \"raybear\"","      class_name: \"raybear-widget\"","      callbacks:",
            "        on_left: '"+command+"open'","        on_middle: '"+command+"media'",
            "        on_right: '"+command+"control'",End,""});
    }
    // Modify only the single inline left list and the top-level widget mapping.
    public static string Change(string source,string exe,bool remove)
    {
        string nl=source.Contains("\r\n")?"\r\n":"\n";
        var lines=source.Split(new[]{nl},StringSplitOptions.None).ToList();
        int mapping=lines.IndexOf("widgets:");
        var targets=lines.Take(Math.Max(0,mapping)).Select((line,i)=>new {line,i})
            .Where(a=>a.line.StartsWith("      left: [") && a.line.TrimEnd().EndsWith("]")).ToArray();
        if(mapping<1 || lines.LastIndexOf("widgets:")!=mapping || targets.Length!=1 ||
            !lines.Take(mapping).Contains("    widgets:") || !lines.Take(mapping).Contains("bars:"))
            throw new FormatException("Unsupported layout. Use Copy widget YAML for manual setup.");
        int pos=targets[0].i;
        int at=lines[pos].IndexOf('[')+1;
        if(!remove){
            if(source.Contains("raybear_link") || source.Contains(Begin) || source.Contains(End))
                throw new FormatException("Raybear widget already present");
            if(lines[pos].Substring(at).TrimStart().StartsWith("]"))
                throw new FormatException("Use Copy widget YAML for an empty left list");
            lines[pos]=lines[pos].Insert(at,Slot);
            lines.Insert(mapping+1,Block(exe,nl).TrimEnd('\r','\n'));
        }else{
            int first=lines.IndexOf(Begin),last=lines.IndexOf(End);
            if(first!=mapping+1 || last!=first+10 || !lines[pos].Substring(at).StartsWith(Slot))
                throw new FormatException("Widget moved or edited. Remove it manually.");
            string installed=String.Join(nl,lines.GetRange(first,11))+nl;
            var m=System.Text.RegularExpressions.Regex.Match(lines[first+7],"exec \"([^\"]+)\" --yasb-open");
            if(!m.Success || installed!=Block(m.Groups[1].Value.Replace("''","'"),nl))
                throw new FormatException("Widget edited. Remove it manually.");
            lines.RemoveRange(first,11);
            lines[pos]=lines[pos].Remove(at,Slot.Length);
        }
        return String.Join(nl,lines.ToArray());
    }
}

public partial class Options
{
    public string VisualizerMode(){return !HasWidget("Visualizer")?"Off":Spectrum?"Spectrum":"Level";}
    public void CycleVisualizer()
    {
        if(!HasWidget("Visualizer")){BarHidden.Remove("Visualizer");Spectrum=true;}
        else if(Spectrum)Spectrum=false;
        else BarHidden.Add("Visualizer");
    }
}

// A Hann window and a radix-2 FFT on the latest mono playback samples.
internal sealed class BandAnalyzer
{
    const int N=1024;
    readonly double[] re=new double[N],im=new double[N],window=new double[N],samples=new double[N];
    readonly int[] bins=new int[N/2];
    int cursor;
    public BandAnalyzer(int rate)
    {
        for(int i=0;i<N;i++)window[i]=.5-.5*Math.Cos(2*Math.PI*i/(N-1));
        for(int i=1;i<N/2;i++){
            double f=(double)i*rate/N;
            int band=0;
            while(band<7 && f>=110*(1<<band))band++;
            bins[i]=band;
        }
    }
    public void Silence(int frames)
    {
        int remaining=Math.Min(frames,N);
        if(remaining>=N){Array.Clear(samples,0,N);cursor=0;return;}
        while(remaining-->0)Push(0);
    }
    public void Push(double value){samples[cursor]=value;cursor=(cursor+1)&(N-1);}
    public void Analyze(float[] levels)
    {
        for(int i=0,j=0;i<N;i++){
            re[j]=samples[(cursor+i)&(N-1)]*window[i];im[j]=0;
            int bit=N/2;
            while(bit!=0 && (j&bit)!=0){j^=bit;bit>>=1;}
            j|=bit;
        }
        for(int span=2;span<=N;span*=2){
            double cos=Math.Cos(-2*Math.PI/span),sin=Math.Sin(-2*Math.PI/span);
            for(int start=0;start<N;start+=span){
                double x=1,y=0;
                for(int a=start;a<start+span/2;a++){
                    int b=a+span/2;
                    double rx=x*re[b]-y*im[b],ry=x*im[b]+y*re[b];
                    re[b]=re[a]-rx;im[b]=im[a]-ry;
                    re[a]+=rx;im[a]+=ry;
                    double nx=x*cos-y*sin;y=x*sin+y*cos;x=nx;
                }
            }
        }
        Array.Clear(levels,0,levels.Length);
        for(int i=1;i<N/2;i++)levels[bins[i]]+=(float)(re[i]*re[i]+im[i]*im[i]);
        for(int i=0;i<8;i++)levels[i]=(float)Math.Min(1,Math.Sqrt(levels[i])*6/N);
    }
}
