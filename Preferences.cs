using System;
using System.Linq;
using System.Collections.Generic;

public partial class Options
{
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
        if(Quicklinks==null)Quicklinks=new List<Quicklink>();
        Quicklinks=Quicklinks.Where(l=>l!=null&&l.Error()==null).GroupBy(l=>l.Id).Select(g=>g.First()).ToList();
        if(!Valid(Prefix))Prefix="!";if(Hidden==null)Hidden=new List<string>();if(Disabled==null)Disabled=new List<string>();}
    public string Display(string text){return text.StartsWith("!",StringComparison.Ordinal)?Prefix+text.Substring(1):text;}
    static readonly HashSet<string> verbs=new HashSet<string>(("add today tomorrow week agenda free todo note notes daily spotify song album playlist remind ai ask fix rewrite summarise summarize translate code email").Split(' '),StringComparer.OrdinalIgnoreCase);
    public string ParseCommand(string text)
    {
        if(text.StartsWith(Prefix,StringComparison.Ordinal)){
            string tail=text.Substring(Prefix.Length);
            if(verbs.Contains(tail.Split(new[]{' ','\t'},2)[0]))return "!"+tail;
        }
        if(Prefix!="!" && text.StartsWith("!",StringComparison.Ordinal))return null;
        return text;
    }
    public string Group(string name)
    {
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
        if(Minimal && Group(e.Id)=="Raybear")
            return query.Length>=3 && (e.Name.StartsWith(query,StringComparison.OrdinalIgnoreCase) ||
                (e.Name=="raybear:settings" && "settings".StartsWith(query,StringComparison.OrdinalIgnoreCase)) ||
                (e.Name=="raybear:extensions" && "extensions".StartsWith(query,StringComparison.OrdinalIgnoreCase)));
        return Available(e);
    }
}
