using System;
using System.Linq;
using System.Collections.Generic;

partial class Launcher
{
    const string PrefixPage="type a prefix   /   Enter saves   ·   Esc cancels";
    const string FeaturesPage="features   /   Enter toggles";
    void PrefixMenu(){Push(new List<Entry>(),PrefixPage);}
    List<Entry> PrefixRows(string value)
    {
        if(value.Length==0)return new[]{"!",".","/","#","@"}.Select(p=>PrefixRow(p)).ToList();
        if(!Options.Valid(value))return new List<Entry>{new Entry("Use 1–16 characters without spaces",()=>input.Focus(),"!", "Invalid")};
        return new List<Entry>{PrefixRow(value)};
    }
    Entry PrefixRow(string prefix)
    {
        return new Entry(prefix+"todo   ·   "+prefix+"note   ·   "+prefix+"remind",delegate{
            if(prefix==":" && opt.CommandAliases.Values.SelectMany(Options.Names).Any(x=>opt.IsRoute(":"+x))){
                Notice("This prefix conflicts with a web alias");return;
            }
            string old=opt.Prefix;
            opt.Prefix=prefix;
            if(!Save(config,opt)){opt.Prefix=old;return;}
            foreach(var e in root.Where(x=>x.CommandId!=null))e.Name=opt.Display(e.CommandId);
            SyncLinks();BindKeys();Open(false);Settings();
        },"⌨",opt.Prefix==prefix?"Current":"Apply");
    }
    void Features(){Push(FeatureRows(),FeaturesPage);}
    void SwitchFeature(Action change)
    {
        change();
        if(!Save(config,opt)){change();return;}
        if(!opt.NowPlaying || !opt.On("Media")) StopPlayingBar();
        if(!opt.Pomodoro && (pomo.Active || pomo.Finished))StopPomo();
        if(!opt.On("Tools") && awake) ChangeCaffeine(false,0);
        UpdatePulse();BindKeys();
        SetPage(FeatureRows(),FeaturesPage,input.Text,selected);
    }
    List<Entry> FeatureRows()
    {
        var list=new List<Entry>();
        Action<string,bool,Action> row=(label,on,change)=>list.Add(new Entry(label,()=>SwitchFeature(change),"\uE713",on?"On":"Off"));
        foreach(string group in Options.Groups){
            string name=group;
            row(name,opt.On(name),()=>{if(opt.On(name))opt.Disabled.Add(name);else opt.Disabled.Remove(name);});
        }
        row("Pomodoro",opt.Pomodoro,()=>opt.Pomodoro=!opt.Pomodoro);
        row("Now Playing bar",opt.NowPlaying,()=>opt.NowPlaying=!opt.NowPlaying);
        row("Notification sounds",opt.Sounds,()=>opt.Sounds=!opt.Sounds);
        row("Adaptive ranking",opt.Ranking,()=>opt.Ranking=!opt.Ranking);
        row("Show inactive commands and extra tray items",!opt.Minimal,()=>opt.Minimal=!opt.Minimal);
        return list;
    }
    void SyncClipboard()
    {
        Native.RemoveClipboardFormatListener(Handle);
        if(opt.History)Native.AddClipboardFormatListener(Handle);
    }
}
