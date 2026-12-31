using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Reflection;

internal static class Bridge
{
    public const string Id="raybear-hestia";
    public const string Logo="obsidian-logo";
    public static string Root(string text){
        string path=Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
        if(!Path.IsPathRooted(path) || (Path.DirectorySeparatorChar=='\\' &&
            !System.Text.RegularExpressions.Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")))
            throw new IOException("Paste a full local vault path.");
        path=new DirectoryInfo(path).FullName;
        Hestia.RequireVault(path);
        return path;
    }
    static string Plugin(string dir,bool create){
        string path=Root(dir);
        foreach(string part in new[]{".obsidian","plugins",Id}){
            path=Path.Combine(path,part);
            if(!Directory.Exists(path)){
                if(!create)return null;
                if(part==".obsidian")throw new IOException("Vault unavailable.");
                Directory.CreateDirectory(path);
            }
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Linked plugin folders are unsupported.");
        }
        return path;
    }
    static readonly string[] files={"main.js","manifest.json"};
    static byte[] Data(string name){
        using(var s=typeof(Bridge).Assembly.GetManifestResourceStream(Id+"."+name))
        using(var m=new MemoryStream()){
            if(s==null)throw new IOException("Missing embedded bridge. Replace raybear.exe.");
            s.CopyTo(m);return m.ToArray();
        }
    }
    static bool Same(string path,string name){
        string actual=File.ReadAllText(path).Replace("\r\n","\n").TrimEnd('\n');
        string expected=System.Text.Encoding.UTF8.GetString(Data(name)).Replace("\r\n","\n").TrimEnd('\n');
        return actual==expected;
    }
    public static string State(string dir){
        try{
            var plugin=Plugin(dir,false);
            if(plugin==null || files.Any(n=>!File.Exists(Path.Combine(plugin,n))))return "Install bridge";
            if(files.Any(n=>!Same(Path.Combine(plugin,n),n)))return "Update bridge";
            var cfg=Path.Combine(dir,".obsidian","community-plugins.json");
            if(!File.Exists(cfg) || !(new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(cfg))??new string[0]).Contains(Id))
                return "Enable Raybear Hestia in Obsidian";
            return "Enabled · test connection";
        }catch(Exception){return "Check vault path or permissions";}
    }
    public static void Install(string dir){
        string dest=Plugin(dir,true);
        string backup=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "raybear","bridge-backups",Guid.NewGuid().ToString("N"));
        var written=new List<string>();
        try{
            foreach(string name in files){
                var bytes=Data(name);
                string target=Path.Combine(dest,name);
                if(File.Exists(target)){
                    if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked plugin file.");
                    if(File.ReadAllBytes(target).SequenceEqual(bytes))continue;
                    Directory.CreateDirectory(backup);
                    File.Copy(target,Path.Combine(backup,name));
                }
                string tmp=target+"."+Guid.NewGuid().ToString("N");
                try{
                    File.WriteAllBytes(tmp,bytes);
                    if(File.Exists(Path.Combine(backup,name)))File.Replace(tmp,target,null);
                    else File.Move(tmp,target);
                    written.Add(name);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
        }catch{
            foreach(var name in written){
                var old=Path.Combine(backup,name);var target=Path.Combine(dest,name);
                if(File.Exists(old))File.Copy(old,target,true);else File.Delete(target);
            }
            throw;
        }
    }
    static string VaultId(string dir){
        try{
            var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"obsidian","obsidian.json");
            var config=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
            foreach(var kv in (Dictionary<string,object>)config["vaults"]){
                var record=kv.Value as Dictionary<string,object>;
                if(record!=null && record.ContainsKey("path") &&
                   String.Equals(Path.GetFullPath((string)record["path"]),dir,StringComparison.OrdinalIgnoreCase))return kv.Key;
            }
        }catch(Exception){}
        return new DirectoryInfo(dir).Name;
    }
    public static string UriFor(string dir,string action,string ticket){
        dir=Root(dir);
        string vault=Uri.EscapeDataString(VaultId(dir));
        if(action=="daily" || action=="obsidian")return "obsidian://"+(action=="daily"?"daily":"open")+"?vault="+vault;
        if(action!="sync" && action!="publish" && action!="ping")throw new ArgumentException("Unknown bridge action");
        return "obsidian://"+Id+"?vault="+vault+"&op="+action+"&root="+Uri.EscapeDataString(dir)+"&ticket="+ticket;
    }
}
