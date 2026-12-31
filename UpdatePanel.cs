using System;
using System.Text;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Launcher
{
    const string UpdatesPage="updates";
    readonly Timer updateTimer=new Timer{Interval=12*60*60*1000};
    bool checking;
    string updateState="Check for updates";
    static string stage {get{return Path.Combine(home,"pending.update");}}
    static string metadata {get{return stage+".json";}}
    static Release Staged(out byte[] data){
        data=null;
        if(!Release.Configured||!File.Exists(stage)||!File.Exists(metadata))return null;
        if(new FileInfo(metadata).Length>8192||new FileInfo(stage).Length>33554432)return null;
        var r=Release.Verify(File.ReadAllText(metadata));
        if(r==null)return null;
        data=File.ReadAllBytes(stage);
        return Release.Digest(data)==r.hash?r:null;
    }
    // A verified update is installed only after the current application has closed.
    internal static bool ApplyPending(string exe,bool restart,bool silent){
        if(!Release.Configured || !Path.GetFileName(exe).Equals("raybear.exe",StringComparison.OrdinalIgnoreCase))return false;
        string temp=exe+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            byte[] data;var r=Staged(out data);
            if(r==null)return false;
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))output.Write(data,0,data.Length);
            File.Replace(temp,exe,exe+".previous");
            try{
                if(restart){
                    using(var child=Process.Start(exe,"--restart"+(silent?" --hidden":""))){
                        if(child==null || (child.WaitForExit(10000) && child.ExitCode!=0))
                            throw new IOException("Updated launcher exited during startup.");
                    }
                }
            }catch{
                File.Replace(exe+".previous",exe,null);
                File.Delete(metadata);File.Delete(stage);
                throw;
            }
            try{File.Delete(metadata);File.Delete(stage);}catch(IOException){}
            return true;
        }catch(Exception ex){Startup.Trace("Update deferred "+ex.GetType().Name);return false;}
        finally{try{File.Delete(temp);}catch{}}
    }
    bool ready,manualInstall,restarting;
    internal void FinishUpdate(){
        if(!Release.Configured||!(manualInstall||opt.AutoUpdates)||!File.Exists(metadata)||!File.Exists(stage))return;
        string exe=Application.ExecutablePath;
        if(!Path.GetFileName(exe).Equals("raybear.exe",StringComparison.OrdinalIgnoreCase))return;
        try{
            string helper=exe+".update.exe";
            File.Copy(exe,helper,true);
            using(var current=Process.GetCurrentProcess())
                Process.Start(new ProcessStartInfo(helper,"--finish "+current.Id+(restarting?" --restart":"")){UseShellExecute=false});
        }catch(Exception ex){
            Startup.Trace("Update folder is not writable "+ex.GetType().Name);
            if(restarting)Process.Start(exe,"--restart");
        }
    }
    internal static int FinishHelper(string[] args){
        if(!Release.Configured||!Path.GetFileName(Application.ExecutablePath).Equals("raybear.exe.update.exe",StringComparison.OrdinalIgnoreCase))return 1;
        int pid;
        if(args.Length<2||!Int32.TryParse(args[1],out pid))return 1;
        try{using(var process=Process.GetProcessById(pid)){if(!process.WaitForExit(15000))return 1;}}catch(ArgumentException){}
        var target=Path.Combine(Application.StartupPath,"raybear.exe");
        bool restart=Array.IndexOf(args,"--restart")>=0;
        if(!ApplyPending(target,restart,false)&&restart){
            MessageBox.Show("Update could not be installed. Keep Raybear in a writable folder and try again.","Raybear");
            Process.Start(target,"--restart");
        }
        return 0;
    }
    void InitUpdates(){
        if(!Release.Configured)return;
        if(Path.GetFileName(Application.ExecutablePath).Equals("raybear.exe",StringComparison.OrdinalIgnoreCase)){
            try{File.Delete(Application.ExecutablePath+".update.exe");}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        try{
            if(File.Exists(Path.Combine(Application.StartupPath,"Uninstall.exe"))){
                using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Raybear",true))
                    if(key!=null && string.Equals(key.GetValue("InstallLocation") as string,Application.StartupPath,StringComparison.OrdinalIgnoreCase))
                        key.SetValue("DisplayVersion",ReleaseInfo.Version);
            }
        }catch(Exception){Startup.Trace("Could not refresh installed version");}
        updateTimer.Tick+=delegate{if(opt.AutoUpdates)CheckUpdate(false);};
        updateTimer.Enabled=opt.AutoUpdates;
        if(opt.AutoUpdates)CheckUpdate(false);
    }
    void Updates(){Push(UpdateRows(),UpdatesPage);}
    List<Entry> UpdateRows(){
        var rows=new List<Entry>();
        if(!Release.Configured){
            rows.Add(new Entry("Publisher setup required · see PUBLISH.md",GoBack,"↗","Preview"));
        }else{
            rows.Add(new Entry("Automatic updates",delegate{
                opt.AutoUpdates=!opt.AutoUpdates;
                if(!Save(config,opt))opt.AutoUpdates=!opt.AutoUpdates;
                updateTimer.Enabled=opt.AutoUpdates;
                if(opt.AutoUpdates)CheckUpdate(false);
                else {manualInstall=false;ready=false;updateState="Check for updates";}
                RefreshUpdates();
            },"↻",opt.AutoUpdates?"On":"Off"));
            rows.Add(new Entry(updateState,()=>CheckUpdate(true),"↻",checking?"Checking":"Check"));
            if(ready)rows.Add(new Entry("Restart and install · closes open chat",delegate{
                if(chat!=null && chat.Busy){Notice("Wait for the current response");return;}
                manualInstall=true;Restart();
            },"↻","Install"));
            rows.Add(new Entry("Release notes",()=>Start("https://github.com/"+ReleaseInfo.Repository+"/releases/latest"),"↗","GitHub"));
        }
        rows.Add(new Entry("Raybear "+ReleaseInfo.Version,GoBack,"●","Installed"));
        return rows;
    }
    void RefreshUpdates(){if(page==UpdatesPage)SetPage(UpdateRows(),UpdatesPage,input.Text,selected);}
    async void CheckUpdate(bool manual){
        if(!Release.Configured||checking)return;
        checking=true;updateState="Checking GitHub…";RefreshUpdates();
        try{
            string version=await Task.Run(()=>{
                string manifest=Encoding.UTF8.GetString(Release.Fetch("latest/download/raybear-update.json",8192));
                var release=Release.Verify(manifest);
                if(release==null)return null;
                byte[] existing;
                try{var pending=Staged(out existing);if(pending!=null && new Version(pending.version)>=new Version(release.version))return pending.version;}
                catch(Exception){Startup.Trace("Replacing incomplete download");}
                byte[] file=Release.Fetch("download/v"+release.version+"/raybear.exe",33554432);
                if(Release.Digest(file)!=release.hash)throw new InvalidDataException("Update checksum mismatch");
                File.WriteAllBytes(stage,file);File.WriteAllText(metadata,manifest);
                return release.version;
            });
            if(IsDisposed||Disposing||(!manual&&!opt.AutoUpdates))return;
            bool notify=!ready;
            ready=version!=null;
            updateState=ready?"Ready · "+version+" · restart to install":"Up to date · check again";
            if(ready && !manual && notify)tray.ShowBalloonTip(3500,"Raybear "+version,"Ready to install on restart. Open Settings → Updates.",ToolTipIcon.Info);
        }catch(Exception ex){Startup.Trace("Update check "+ex.GetType().Name);updateState="Update unavailable · retry";}
        finally{checking=false;if(!IsDisposed&&!Disposing)RefreshUpdates();}
    }
}
