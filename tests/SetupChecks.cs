using System;
using System.IO;
using System.Web.Script.Serialization;
class SetupChecks {
    static void Check(bool ok){if(!ok)throw new Exception("Setup check failed");}
    static void Main(){
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try{
            string file=Path.Combine(dir.FullName,"settings.json");
            Setup.Preferences(file,true);
            var js=new JavaScriptSerializer();
            var o=js.Deserialize<Options>(File.ReadAllText(file));
            Check(o.AutoUpdates && o.Launcher=="Alt+Space" && !o.ExtensionsEnabled && !o.AIEnabled);
            string prior="{\"ObsidianVault\":\"My Vault\",\"UnknownSetting\":123,\"Launcher\":\"Alt+T\",\"AutoUpdates\":true}";
            File.WriteAllText(file,prior);
            Setup.Preferences(file,false);
            var data=File.ReadAllText(file);
            o=js.Deserialize<Options>(data);
            Check(!o.AutoUpdates && o.ObsidianVault=="My Vault" && o.Launcher=="Alt+T" && data.Contains("UnknownSetting"));
            Check(File.ReadAllText(file+".before-setup.bak")==prior);
            Setup.Preferences(file,true);
            Check(js.Deserialize<Options>(File.ReadAllText(file)).AutoUpdates);
            File.WriteAllText(file,"{");
            bool blocked=false;
            try{Setup.Preferences(file,false);}catch{blocked=true;}
            Check(blocked && File.ReadAllText(file)=="{");
            Console.WriteLine("Setup preferences passed");
        }finally{dir.Delete(true);}
    }
}
