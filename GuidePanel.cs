using System;
using System.Collections.Generic;
using System.Linq;

partial class Launcher
{
    const string GuidePage="keybinds   /   search commands and shortcuts";
    void ShowKeybinds(){Push(GuideRows(),GuidePage);}
    void ToggleListing()
    {
        var current=Current;
        if(current==null || current.GuideId==null)return;
        string id=current.GuideId;
        if(id=="keybinds"||id=="raybear:settings"){Notice("Always available");return;}
        var old=opt.Hidden.ToList();
        if(!opt.Hidden.Remove(id))opt.Hidden.Add(id);
        if(!Save(config,opt)){opt.Hidden=old;return;}
        if(opt.Sounds)NotificationSound.Toggle(!opt.Hidden.Contains(id));
        SetPage(GuideRows(),GuidePage,input.Text,selected);
    }
    List<Entry> GuideRows()
    {
        var rows=Keybinds.Build(root,opt,shortcut,bound.ContainsKey(2)).Select(item=>{
            string text=item.Example==""?item.Command:item.Example;
            string tags=item.Group+" "+item.Key+" "+item.Command+" "+(item.Target==null?"":item.Target.Tags)+
                (item.IsShortcut?" shortcut hotkey":" command");
            string id=item.Group=="Quicklinks" || item.IsShortcut || item.Group=="Your apps" || item.Id=="https://example.com" || item.Id=="15%*750" || item.Id=="(75+25)*1.18"?null:item.Id;
            bool hidden=id!=null && opt.Hidden.Contains(id);
            string group=item.Group=="Web"?"Web searches":item.Group=="Appearance"?"Appearance commands":
                item.Group=="Tools" && item.Target==null && item.Id!="!caffeine"?"Calculator":item.Group;
            bool off=!item.IsShortcut && (!opt.On(group) || (group=="Pomodoro" && !opt.Pomodoro) || (group=="Calendar" && !CalendarOn) ||
                (group=="Obsidian" && !VaultOn) || (group=="Spotify" && !MusicOn) ||
                (group=="Clipboard" && opt.Minimal && !opt.History) || (group=="AI" && opt.Minimal && !opt.AIEnabled));
            return new Entry((hidden?"Hidden · ":off?"Off · ":"")+item.Label,delegate {
                if(item.IsShortcut){Copy(text,false);return;}
                if(hidden){Notice("Ctrl+D restores this command");return;}
                if(off){
                    if(group=="Calendar"||group=="Obsidian"||group=="Spotify")Extensions();
                    else if(group=="AI")ConfigureAI();
                    else if(group=="Clipboard")Settings();
                    else Features();
                    return;
                }
                CommandDraft(text);
                int index=shown.IndexOf(item.Target);
                if(index>=0 && item.Example=="")SelectRow(index);
                if(text.StartsWith(item.Command+" ",StringComparison.Ordinal))
                    input.Select(item.Command.Length+1,text.Length-item.Command.Length-1);
            },item.IsShortcut?"\uE765":"\uE756",item.Group,tags)
                {Data=text,GuideId=id,GuideTarget=off?null:item.Target,Key=item.Key,GuideCopy=item.IsShortcut};
        }).ToList();
        rows.Insert(0,new Entry("Manage aliases   ·   apps and commands",ShowAliases,"◇","Raybear","shortcuts"));
        return rows;
    }
}
