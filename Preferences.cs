using System;
using System.Linq;
using System.Collections.Generic;

public partial class Options
{
    public bool Pomodoro=false;
    public bool NowPlaying=false;
    public string Prefix="!";
    public bool Minimal=false, Sounds=true, Ranking=true;
    public List<string> Hidden=new List<string>();
    public List<string> Disabled=new List<string>();
    public static readonly string[] Groups={"Web searches","Calculator","Reminders","Files","Windows","System","Media","Tools","Appearance commands"};
    public static Options Fresh()
    {
        return new Options {Minimal=true,Compact=true,Indicators=false,Images=false,ExtensionsEnabled=false,
            SpotifyEnabled=false,Sounds=false,Ranking=false,Disabled=Groups.ToList()};
    }
    public bool On(string group){return !Disabled.Contains(group);}
    public static bool Valid(string s)
    {
        return !String.IsNullOrWhiteSpace(s) && s.Length<=16 && !s.Any(c=>Char.IsWhiteSpace(c)||Char.IsControl(c));
    }
    public void Normalize(){
        NormalizeSearch();
        if(CommandAliases==null)CommandAliases=new Dictionary<string,string>();
        foreach(var map in new[]{Shortcuts,Aliases}){
            if(map==null)continue;
            foreach(var id in map.Keys.Where(x=>x.StartsWith("bar:")).ToList()){
                string next="sys:"+id.Substring(4);
                if((id=="bar:mic" || id=="bar:wallpaper") && !map.ContainsKey(next))map[next]=map[id];
                map.Remove(id);
            }
        }
        Pins.RemoveAll(x=>x.StartsWith("bar:"));
        if(Quicklinks==null)Quicklinks=new List<Quicklink>();
        Quicklinks=Quicklinks.Where(l=>l!=null&&l.Error()==null).GroupBy(l=>l.Id).Select(g=>g.First()).ToList();
        if(!Valid(Prefix))Prefix="!";if(Hidden==null)Hidden=new List<string>();if(Disabled==null)Disabled=new List<string>();}
    public string Display(string text){return text.StartsWith("!",StringComparison.Ordinal)?Prefix+text.Substring(1):text;}
    static readonly HashSet<string> verbs=new HashSet<string>(("add today tomorrow week agenda free todo note notes daily mic find blog clip inbox random obsidian sync theatron bibliotheca publish drafts recent spotify song album playlist remind ai ask fix rewrite summarise summarize translate code email").Split(' '),StringComparer.OrdinalIgnoreCase);
    public string ParseCommand(string text)
    {
        if(text.StartsWith(Prefix,StringComparison.Ordinal)){
            string tail=text.Substring(Prefix.Length);
            string verb=tail.Split(new[]{' ','\t'},2)[0];
            // Keep existing quicklinks with these names valid. LinkQuery runs first.
            if(verbs.Contains(verb) || verb.Equals("play",StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("pomo",StringComparison.OrdinalIgnoreCase) || verb.Equals("focus",StringComparison.OrdinalIgnoreCase) ||
               verb.Equals("caffeine",StringComparison.OrdinalIgnoreCase))return "!"+tail;
        }
        if(Prefix!="!" && text.StartsWith("!",StringComparison.Ordinal))return null;
        return text;
    }
    public string Group(string name)
    {
        if(name=="!caffeine")return "Tools";
        if(name=="!remind" || name=="reminders:list")return "Reminders";
        if(name.StartsWith("files:"))return "Files";
        if(name.StartsWith("media:"))return "Media";
        if(name.StartsWith("sys:"))return "System";
        if(name.StartsWith("appearance:"))return "Appearance commands";
        if(name.StartsWith("windows:")||name.StartsWith("apps:")||name.StartsWith("audio:")||name.StartsWith("wifi:")||name.StartsWith("bluetooth:"))return "Windows";
        if(name.Contains("  ·  "))return "Web searches";
        if(name.StartsWith("clipboard:"))return "Clipboard";
        if(name.StartsWith("ai:")||name=="!ai")return "AI";
        if(name==":spotify")return "Spotify";
        if(name.StartsWith("raybear:")||name=="keybinds")return "Raybear";
        return "Tools";
    }
    public bool HiddenQuery(string text)
    {
        var parsed=ParseCommand(text);
        string verb=(parsed??text).Split(new[]{' ','\t'},2)[0];
        return Hidden.Any(x=>x.Equals(verb,StringComparison.OrdinalIgnoreCase)||x.Equals(text,StringComparison.OrdinalIgnoreCase));
    }
    public bool Available(Entry e)
    {
        if(e.Kind!="Command")return true;
        string group=Group(e.Id);
        if(group=="Spotify")return ExtensionsEnabled && SpotifyEnabled;
        if(group=="Clipboard")return !Minimal||History;
        if(group=="AI")return !Minimal||AIEnabled;
        return On(group);
    }
    public bool VisibleInSearch(Entry e,string query)
    {
        if(e.Kind!="Command")return true;
        if(Hidden.Contains(e.CommandId==null?e.Name:e.CommandId.Split(new[]{"  ·  "},StringSplitOptions.None)[0]))return false;
        if(Minimal && Group(e.Id)=="Raybear" && !Pins.Contains(e.Id))
            return (Aliases.ContainsKey(e.Id) && Names(Aliases[e.Id]).Contains(query,StringComparer.OrdinalIgnoreCase)) || query.Length>=3 && (e.Name.StartsWith(query,StringComparison.OrdinalIgnoreCase) ||
                (e.Name=="raybear:settings" && "settings".StartsWith(query,StringComparison.OrdinalIgnoreCase)) ||
                (e.Name=="raybear:extensions" && "extensions".StartsWith(query,StringComparison.OrdinalIgnoreCase)));
        return Available(e);
    }
}

internal static class CaffeineSeconds
{
    internal static int Parse(string text)
    {
        if(String.IsNullOrEmpty(text) || text.Length<2 || text.Length>6)return 0;
        int n;
        if(!Int32.TryParse(text.Substring(0,text.Length-1),System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,out n))return 0;
        char unit=Char.ToLowerInvariant(text[text.Length-1]);
        int seconds=n*(unit=='h'?3600:unit=='m'?60:unit=='s'?1:0);
        return seconds>86400 ? 0 : seconds;
    }
}

internal sealed class PomoClock
{
    public bool Active, Resting, Paused, Finished, Automatic;
    int focusSeconds;
    public int Rounds, Duration, ShortBreak, LongBreak;
    long deadline, frozen;
    public long Remaining(long now) { return Math.Max(0,Paused?frozen:deadline-now); }
    public int Seconds(long now) { return (int)((Remaining(now)+999)/1000); }
    public void Start(long now,int focus,int rest,int longer,bool auto=false)
    {
        if(auto || Automatic)Rounds=0;
        Automatic=auto;
        focusSeconds=focus;
        Active=true;
        Finished=Paused=Resting=false;
        Duration=focus;
        ShortBreak=rest;
        LongBreak=longer;
        deadline=now+1000L*focus;
    }
    public void Toggle(long now)
    {
        if(!Active || Remaining(now)==0)return;
        if(Paused)deadline=now+frozen;
        else frozen=Remaining(now);
        Paused=!Paused;
    }
    // Keep phase boundaries tied to the original schedule. A delayed UI tick
    // reports only the newest phase, without replaying a series of sounds.
    public int Tick(long now)
    {
        if(!Active || Paused || now<deadline)return 0;
        int change=0;
        while(Active && now>=deadline) {
            if(!Resting) {
                Rounds++;
                Resting=true;
                Duration=Rounds%4==0?LongBreak:ShortBreak;
                change=1;
            } else if(Automatic && Rounds<4) {
                Resting=false;
                Duration=focusSeconds;
                change=3;
            } else {
                Resting=Active=false;
                Finished=true;
                return change==1?1:2;
            }
            deadline+=1000L*Duration;
        }
        return change;
    }
    public static int[] Parse(string arg)
    {
        bool auto;
        return Parse(arg,out auto);
    }
    public static int[] Parse(string arg,out bool auto)
    {
        arg=arg.Trim();
        auto=arg=="auto" || arg.StartsWith("auto ",StringComparison.Ordinal) || arg.StartsWith("auto\t",StringComparison.Ordinal);
        if(auto)arg=arg.Substring(4).Trim();
        int[] values={1500,300,900};
        var parts=arg.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length>3)return null;
        for(int i=0;i<parts.Length;i++) {
            int n=CaffeineSeconds.Parse(parts[i]);
            if(n==0 || n>14400)return null;
            values[i]=n;
        }
        return values;
    }
}

// Visibility has a separate lifetime from the focus/break clock.
internal sealed class PomoPeek
{
    internal const int Lifetime=4800; // reserve time for the exit animation
    long until;
    internal void Open(long now) { until=now+Lifetime; }
    internal void Clear() { until=0; }
    internal bool Visible(long now) { return now<until; }
}

// Keep the last successfully saved UI states. The order matches the meaning
// of each switch, including the inverted "Show inactive commands" setting.
internal sealed class ToggleStates
{
    readonly bool[] switches;
    internal ToggleStates(Options o)
    {
        switches=new[] { o.Sounds, o.Pomodoro, o.NowPlaying, o.Ranking, !o.Minimal,
            o.History, o.Images, o.Compact, o.Indicators, o.Transparent, o.AIEnabled,
            o.ExtensionsEnabled, o.ObsidianEnabled, o.SpotifyEnabled, o.SpotifyBackground, o.QuicklinksEnabled,
            o.HourRanking,o.IndexFiles,o.IndexText,o.InlinePreview,o.RecentDocs,o.LowCpu,o.AutoUpdates,o.YasbEnabled }.Concat(Options.BrowserNames.Select(o.Browsers.Contains)).Concat(Options.Groups.Select(o.On)).ToArray();
    }
    internal bool? CueSince(ToggleStates previous)
    {
        if(previous==null)return null;
        if(previous.switches[0]!=switches[0])return switches[0];
        if(!switches[0])return null;
        for(int i=1;i<switches.Length;i++)
            if(previous.switches[i]!=switches[i])return switches[i];
        return null;
    }
}
