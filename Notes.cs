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
    void VaultDialog(Action action){
        bool old=stayOpen;stayOpen=true;
        try{action();}finally{stayOpen=old;ResumeTyping();}
    }
    List<Entry> VaultRows()
    {
        var list=new List<Entry>();
        if(!opt.ExtensionsEnabled)list.Add(new Entry("All extensions are off · go back to enable",GoBack,"←"));
        list.Add(new Entry("Choose or paste vault path",()=>VaultDialog(delegate{
            string path=VaultPicker.Choose(this,opt.ObsidianVault);
            if(path!=null)VaultSettings(path,true);
        }),Bridge.Logo));
        string dir=opt.ObsidianVault;
        if(!String.IsNullOrEmpty(dir)){
            if(opt.ExtensionsEnabled)list.Add(new Entry((VaultOn?"Disable · ":"Enable · ")+dir,
                ()=>VaultSettings(dir,!opt.ObsidianEnabled),Bridge.Logo));
            if(VaultOn){
                string state=Bridge.State(dir);
                list.Add(new Entry("Install or repair Hestia bridge",()=>InstallBridge(dir),Bridge.Logo,"Setup"));
                list.Add(new Entry("Test connection · "+state,()=>BridgeAction(dir,"ping"),Bridge.Logo));
                foreach(string s in Hestia.Commands){
                    string command=opt.Prefix+s+" ";
                    list.Add(new Entry(command,()=>CommandDraft(command),Bridge.Logo,"Notes"));
                }
            }
            list.Add(new Entry("Remove vault connection · keep all notes",()=>VaultSettings("",false),"×"));
        }
        return list;
    }
    void InstallBridge(string dir){
        VaultDialog(delegate{
            if(!VaultOn || dir!=opt.ObsidianVault)return;
            if(MessageBox.Show(this,"Install Raybear Hestia in "+dir+"?\n\nThis writes main.js and manifest.json under .obsidian/plugins/raybear-hestia. Existing changed files are backed up in local Raybear settings.",
                "Raybear Hestia",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            Bridge.Install(dir);
            MessageBox.Show(this,"Restart Obsidian, then enable Raybear Hestia in Settings → Community plugins. Return here and select Test connection.",
                "Bridge installed");
            SetPage(VaultRows(),"Obsidian","",0);
        });
    }
    bool bridgeBusy;
    async void BridgeAction(string dir,string action){
        if(bridgeBusy || !VaultOn || opt.ObsidianVault!=dir)return;
        bridgeBusy=true;
        string file=null;
        try{
            var state=Bridge.State(dir);
            if(!state.StartsWith("Enabled")){
                if(page!="Obsidian")VaultMenu();
                Notice(state+" · Settings → Extensions → Obsidian");return;
            }
            string ticket=Guid.NewGuid().ToString("N");
            file=Path.Combine(home,"bridge-"+ticket+".reply");
            string uri=Bridge.UriFor(dir,action,ticket);
            Start(uri);
            for(int i=0;i<80 && !IsDisposed;i++){
                await Task.Delay(200);
                if(IsDisposed || !VaultOn || dir!=opt.ObsidianVault)return;
                if(!File.Exists(file))continue;
                string result;
                try{result=File.ReadAllText(file);}catch(IOException){continue;}
                if(result=="")continue;
                if(result=="ok")return;
                if(result=="git")Notice("Enable Git in this Obsidian vault");
                else if(result=="publisher")Notice("Enable JEFFNET Publisher in this vault");
                else if(result.StartsWith("pong:"))Notice("Hestia connected · "+result.Substring(5));
                else Notice("Bridge could not complete the request · check Obsidian");
                return;
            }
            if(!IsDisposed)Notice("No bridge reply · restart Obsidian and enable Raybear Hestia");
        }catch(Exception ex){if(!IsDisposed)Notice("Obsidian connection failed · "+ex.Message);}
        finally{bridgeBusy=false;try{if(file!=null && File.Exists(file))File.Delete(file);}catch(Exception){}}
    }
    int vaultGeneration;
    bool VaultQuery(string q)
    {
        if(q==null || !q.StartsWith("!"))return false;
        string[] split=q.Substring(1).Split(new[]{' ','\t'},2);
        string kind=split[0].ToLowerInvariant();
        if(!Hestia.Commands.Contains(kind))return false;
        shown.Clear();
        string dir=opt.ObsidianVault;
        if(!VaultOn){shown.Add(new Entry("Obsidian · choose or enable a vault",VaultMenu,Bridge.Logo));return true;}
        string arg=split.Length>1?split[1].Trim():"";
        if(new[]{"notes","find","recent","random","inbox","drafts"}.Contains(kind)){
            shown.Add(new Entry("Searching local notes…",()=>input.Focus(),Bridge.Logo));
            FindNotes(dir,kind,arg,shown);
        }else if(kind=="sync" || kind=="publish" || kind=="daily" || kind=="obsidian"){
            string label=kind=="publish"?"Open JEFFNET dashboard":kind=="sync"?"Review Obsidian Git sync":
                kind=="daily"?"Open daily note":"Open vault";
            shown.Add(new Entry(label+" · "+Path.GetFileName(dir),delegate{
                if(!VaultOn || dir!=opt.ObsidianVault)return;
                Hestia.RequireVault(dir);
                if(kind=="obsidian" || kind=="daily")Start(Bridge.UriFor(dir,kind,""));
                else BridgeAction(dir,kind);
            },Bridge.Logo,"Obsidian"));
        }else if((kind=="note" || kind=="blog") && arg==""){
            shown.Add(new Entry(opt.Prefix+kind+" Title | optional text",()=>CommandDraft(opt.Prefix+kind+" "),Bridge.Logo));
        }else{
            string caption=kind=="clip"?"Save clipboard text to Inbox":kind=="blog"?"Create blog draft":
                kind=="note"?"Create note":"Save "+kind+" link as a draft";
            shown.Add(new Entry(caption+" · "+arg.Split('|')[0],delegate{
                if(!VaultOn || dir!=opt.ObsidianVault)return;
                bool read=kind=="clip" || ((kind=="theatron" || kind=="bibliotheca") &&
                    !arg.Contains("|") && !Uri.IsWellFormedUriString(arg,UriKind.Absolute));
                string path=Hestia.Capture(dir,kind,arg,read?Clipboard.GetText():"");
                input.Clear();
                OpenVaultNote(path);
            },Bridge.Logo,"Obsidian"));
        }
        return true;
    }
    void OpenVaultNote(string path)
    {
        try{Start("obsidian://open?path="+Uri.EscapeDataString(path));}
        catch(Exception){Notice("Could not open Obsidian · check "+path);}
    }
    async void FindNotes(string dir,string kind,string arg,List<Entry> pending)
    {
        int generation=vaultGeneration;
        Func<bool> cancelled=()=>System.Threading.Volatile.Read(ref vaultGeneration)!=generation;
        try{
            await Task.Delay(100);
            if(cancelled() || IsDisposed || !Visible || shown!=pending)return;
            var paths=await Task.Run(()=>Hestia.Lookup(dir,kind,arg,cancelled));
            if(cancelled() || IsDisposed || !Visible || shown!=pending || !VaultOn || dir!=opt.ObsidianVault)return;
            shown=paths.Select(path=>new Entry(path.Substring(dir.Length).TrimStart('\\','/'),delegate {
                if(VaultOn && dir==opt.ObsidianVault && File.Exists(path))OpenVaultNote(path);else Notice("Note moved or unavailable · search again");
            },Bridge.Logo,"Note")).ToList();
            if(shown.Count==0)shown.Add(new Entry("No matching notes",()=>input.Focus(),"←"));
            ResizePanel();offset=0;SelectRow(0);
        }catch(Exception){
            if(!IsDisposed && shown==pending && !cancelled()){
                shown[0]=new Entry("Vault unavailable · check settings",VaultMenu);
                Invalidate();
            }
        }
    }
}
