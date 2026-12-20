using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    bool VaultOn {get{return opt.ExtensionsEnabled && opt.ObsidianEnabled && !String.IsNullOrEmpty(opt.ObsidianVault);}}
    void VaultMenu() { Push(VaultRows(),"Obsidian"); }
    void VaultSettings(string dir,bool enabled)
    {
        string old=opt.ObsidianVault;bool on=opt.ObsidianEnabled;
        opt.ObsidianVault=dir;opt.ObsidianEnabled=enabled;
        if(!Save(config,opt)){opt.ObsidianVault=old;opt.ObsidianEnabled=on;}
        SetPage(VaultRows(),"Obsidian","",0);
    }
    List<Entry> VaultRows()
    {
        var list=new List<Entry>();
        if(!opt.ExtensionsEnabled)list.Add(new Entry("All extensions are off · go back to enable",GoBack,"←"));
        if(!String.IsNullOrEmpty(opt.ObsidianVault))
        {
            if(opt.ExtensionsEnabled)list.Add(new Entry((VaultOn?"Disable · ":"Enable · ")+opt.ObsidianVault,
                ()=>VaultSettings(opt.ObsidianVault,!opt.ObsidianEnabled)));
            if(VaultOn)foreach(string s in new[]{"!note ","!notes ","!daily"})
            {
                string command=opt.Display(s);list.Add(new Entry(command,()=>CommandDraft(command),"\uE8A5","Notes"));
            }
            list.Add(new Entry("Remove vault connection · keep all notes",()=>VaultSettings("",false),"×"));
        }
        list.Add(new Entry("Choose Obsidian vault folder",delegate{
            bool old=stayOpen;stayOpen=true;
            try{
                using(var dialog=new FolderBrowserDialog {Description="Select the vault root containing .obsidian",ShowNewFolderButton=false}){
                    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    if(!Directory.Exists(Path.Combine(dialog.SelectedPath,".obsidian"))){
                        Notice("Choose the vault root containing .obsidian");return;
                    }
                    VaultSettings(dialog.SelectedPath,true);
                }
            }finally{stayOpen=old;}
        },"\uE8B7"));
        return list;
    }
    bool VaultQuery(string q)
    {
        var split=q.Split(new[]{' '},2);string cmd=split[0].ToLowerInvariant();
        if(!new[]{"!note","!notes","!daily"}.Contains(cmd))return false;
        shown.Clear();
        string dir=opt.ObsidianVault;
        if(!VaultOn){shown.Add(new Entry("Obsidian · choose or enable a vault",VaultMenu));return true;}
        string arg=split.Length>1?split[1].Trim():"";
        if(cmd=="!daily" && arg!="")shown.Add(new Entry("Use "+opt.Prefix+"daily without extra text",()=>input.Focus()));
        else if(cmd=="!daily")
            shown.Add(new Entry("Open today’s daily note · "+Path.GetFileName(dir),delegate{
                if(VaultOn && dir==opt.ObsidianVault)Start("obsidian://daily?vault="+Uri.EscapeDataString(Path.GetFileName(dir)));
            },"\uE787","Obsidian"));
        else if(cmd=="!notes")
            shown.Add(new Entry("Search note titles · "+(arg==""?"all notes":arg),()=>FindNotes(dir,arg),"\uE8A5","Obsidian"));
        else if(arg=="")shown.Add(new Entry(opt.Display("!note Title | optional text"),()=>CommandDraft(opt.Display("!note "))));
        else
        {
            var parts=arg.Split(new[]{'|'},2);
            shown.Add(new Entry("Create "+parts[0].Trim()+" · "+Path.GetFileName(dir),delegate {
                if(!VaultOn || dir!=opt.ObsidianVault)return;
                Vault.Create(dir,parts[0],parts.Length==2?parts[1].Trim():"");
                input.Clear();Hide();Notice("Markdown note saved");
            },"+","Obsidian"));
        }
        return true;
    }
    async void FindNotes(string dir,string arg)
    {
        if(!VaultOn || dir!=opt.ObsidianVault)return;
        var pending=new List<Entry>{new Entry("Searching notes…",GoBack)};
        Push(pending,"Obsidian");
        try {
            var paths=await Task.Run(()=>Vault.Find(dir,arg));
            if(IsDisposed || source!=pending || !VaultOn || dir!=opt.ObsidianVault)return;
            var rows=paths.Select(path=>new Entry(path.Substring(dir.Length).TrimStart('\\','/'),delegate {
                if(VaultOn && dir==opt.ObsidianVault)Start("obsidian://open?path="+Uri.EscapeDataString(path));
            },"\uE8A5","Note")).ToList();
            if(rows.Count==0)rows.Add(new Entry("No matching notes",GoBack,"←"));
            SetPage(rows,"Obsidian · notes",input.Text,0);
        }catch(Exception){if(!IsDisposed && source==pending)SetPage(new List<Entry>{new Entry("Vault unavailable",GoBack)},"Obsidian","",0);}
    }
}
