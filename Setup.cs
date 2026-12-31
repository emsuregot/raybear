using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class Setup {
    // Setup changes only the update preference. Keep unknown fields from older builds.
    internal static void Preferences(string file,bool updates){
        var js=new JavaScriptSerializer();
        string text;
        if(File.Exists(file)){
            var raw=File.ReadAllText(file).Trim();
            if(!raw.StartsWith("{") || !raw.EndsWith("}"))throw new InvalidDataException();
            var values=js.Deserialize<Dictionary<string,object>>(raw);
            if(values==null)throw new InvalidDataException();
            values["AutoUpdates"]=updates;
            text=js.Serialize(values);
        }else{
            Options fresh=Options.Fresh();
            fresh.AutoUpdates=updates;
            text=js.Serialize(fresh);
        }
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,text);
            if(File.Exists(file))File.Replace(temp,file,file+".before-setup.bak");
            else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void RemoveLink(Environment.SpecialFolder location,string exe){
        var path=Path.Combine(Environment.GetFolderPath(location),"Raybear.lnk");
        if(!File.Exists(path))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        if(String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase))File.Delete(path);
    }
    internal static int Run(string[] args){
        var exe=Application.ExecutablePath;
        var home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"raybear");
        var file=Path.Combine(home,"settings.json");
        try{
            if(args[0]=="--setup-remove"){RemoveLink(Environment.SpecialFolder.Programs,exe);
                RemoveLink(Environment.SpecialFolder.DesktopDirectory,exe);
                SignIn.RemoveOwned(exe);return 0;}
            if(args[0]=="--setup-state"){
                if(!File.Exists(file))return 3;
                var existing=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(file));
                bool enabled=File.Exists(SignIn.Shortcut);
                try{enabled=SignIn.Apply(null,exe)!="Off";}catch{}
                return (enabled?1:0)+(existing.AutoUpdates?2:0);
            }
            if(args.Length!=5 || (args[1]!="0" && args[1]!="1") || (args[2]!="0" && args[2]!="1"))return 10;
            Directory.CreateDirectory(home);
            var old=Path.Combine(Path.GetDirectoryName(home),"RaymarchWin","settings.json");
            if(!File.Exists(file) && File.Exists(old))File.Copy(old,file);
            Preferences(file,args[2]=="1");
            if(args[3]=="0")RemoveLink(Environment.SpecialFolder.Programs,exe);
            if(args[4]=="0")RemoveLink(Environment.SpecialFolder.DesktopDirectory,exe);
            var mode="Off";
            try{mode=SignIn.Apply(null,exe);}catch{}
            SignIn.Apply(args[1]=="0"?"Off":mode.StartsWith("Fast")?"Fast":"Standard",exe);
            return 0;
        }catch(Exception e){Startup.Trace("Setup "+e.GetType().Name);return 10;}
    }
}
