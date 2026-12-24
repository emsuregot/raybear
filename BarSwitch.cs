using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Launcher
{
    bool switchingBar,checkingBar;
    readonly Stopwatch startupGuard=Stopwatch.StartNew();
    async void CheckDelayedYasb()
    {
        if(checkingBar || switchingBar || !opt.DesktopBar || startupGuard.Elapsed.TotalSeconds>45)return;
        checkingBar=true;
        var generation=barToken;
        try{
            bool running=await Task.Run(delegate{string folder;return YasbRunning(out folder);});
            if(!running || IsDisposed || Disposing || generation!=barToken || switchingBar || !opt.DesktopBar)return;
            // A late sign-in launch must not leave two appbars competing for space.
            StopBar();
            SwitchProvider(true,false,true);
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
        finally{checkingBar=false;}
    }
    static bool YasbRunning(out string folder)
    {
        folder=null;
        int session;
        using(var self=Process.GetCurrentProcess())session=self.SessionId;
        bool running=false;
        foreach(var process in Process.GetProcessesByName("yasb"))
        using(process){
            try{
                if(process.SessionId!=session || process.HasExited)continue;
                running=true;
                folder=Path.GetDirectoryName(process.MainModule.FileName);
            }catch(Exception e){Debug.WriteLine(e.Message);}
        }
        return running;
    }
    static string FindYasb(string cli,string folder,bool start)
    {
        var dirs=new List<string>();
        if(!String.IsNullOrEmpty(folder))dirs.Add(folder);
        if(!String.IsNullOrEmpty(cli) && Path.IsPathRooted(cli) &&
            String.Equals(Path.GetFileName(cli),"yasbc.exe",StringComparison.OrdinalIgnoreCase))
            dirs.Add(Path.GetDirectoryName(cli));
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")})
            if(!String.IsNullOrEmpty(root))dirs.Add(Path.Combine(root,"YASB"));
        foreach(var path in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
            string dir=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            if(dir.Length>3 && dir[1]==':' && dir[2]=='\\')dirs.Add(dir);
        }
        foreach(string dir in dirs){
            string file=Path.Combine(dir,"yasbc.exe");
            if(File.Exists(file))return file;
        }
        if(start)foreach(string dir in dirs){
            string file=Path.Combine(dir,"yasb.exe");
            if(File.Exists(file))return file;
        }
        throw new FileNotFoundException("Choose yasbc.exe in Desktop bar settings and retry.");
    }
    static string RunYasb(bool start,string cli)
    {
        string dir;
        bool running=YasbRunning(out dir);
        if(start==running){
            if(running && !String.IsNullOrEmpty(dir)){
                string local=Path.Combine(dir,"yasbc.exe");
                if(File.Exists(local))return local;
            }
            return cli;
        }
        string file=FindYasb(cli,dir,start);
        bool control=Path.GetFileName(file).Equals("yasbc.exe",StringComparison.OrdinalIgnoreCase);
        var info=new ProcessStartInfo(file,control?(start?"start":"stop"):""){
            WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false,CreateNoWindow=true
        };
        using(var child=Process.Start(info)){
            for(int n=0;n<70;n++){
                System.Threading.Thread.Sleep(100);
                if(YasbRunning(out dir)==start){
                    if(!start || n>=3)return control?file:cli;
                }
                if(control && child.HasExited && child.ExitCode!=0)break;
            }
        }
        throw new InvalidOperationException(start?"YASB did not start. Check yasbc.exe.":"YASB is still running. Check yasbc.exe.");
    }
    void ChooseYasb()
    {
        bool before=stayOpen;stayOpen=true;
        try{
            using(var picker=new OpenFileDialog{Title="Select the YASB controller",Filter="YASB controller|yasbc.exe"}){
                if(picker.ShowDialog(this)==DialogResult.OK &&
                    Path.GetFileName(picker.FileName).Equals("yasbc.exe",StringComparison.OrdinalIgnoreCase)){
                    opt.YasbController=picker.FileName;
                    if(Save(config,opt))Notice("YASB controller saved",false);
                }
            }
        }finally{stayOpen=before;}
    }
    async void SwitchProvider(bool native,bool yasb,bool startup=false)
    {
        if(switchingBar || Disposing || IsDisposed)return;
        switchingBar=true;
        bool wasNative=opt.DesktopBar,wasYasb=opt.YasbEnabled;
        string cli=opt.YasbController;
        try{
            if(yasb){
                StopBar();
                // Release only bar-specific hotkeys before the other bar registers them.
                opt.DesktopBar=false;BindKeys();opt.DesktopBar=wasNative;
            }
            if(native || yasb || wasYasb){
                if(!startup && Visible)Notice(yasb?"Starting YASB…":"Switching bars…",false);
                cli=await Task.Run(()=>RunYasb(yasb,cli));
                if(IsDisposed || Disposing)return;
            }
            opt.SelectProvider(native,yasb);
            opt.YasbController=cli;
            if(!startup && !Save(config,opt))throw new IOException("Could not save bar selection.");
            if(!native)events.Clear();
            if(wasYasb!=yasb)BindYasb();
            if(native && startup)ReloadBar();
            else if(native!=wasNative && !yasb)AnimateToggle();
            else if(!native)StopBar();
            if(!startup)status="";
        }catch(Exception ex){
            if(IsDisposed || Disposing)return;
            string folder;
            bool running=false;
            try{running=YasbRunning(out folder);}catch(Exception){running=true;}
            opt.SelectProvider(wasNative && !running,wasYasb && running);
            if(opt.DesktopBar)ReloadBar();else StopBar();
            BindYasb();
            Notice(ex.Message,false);
        }finally{
            switchingBar=false;
            if(!IsDisposed && !Disposing){
                BindKeys();
                if(Visible && page==BarPage)SetPage(BarRows(),BarPage,input.Text,selected);
            }
        }
    }
}
