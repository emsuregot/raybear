using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Collections.Generic;
using System.Collections;
class Routes{
    static void Main(){
        var a=Assembly.LoadFrom("raybear.exe");
        var l=a.GetType("Launcher");
        var options=a.GetType("Options");
        var o=options.GetMethod("Fresh").Invoke(null,null);
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,".obsidian"));
        try{
            options.GetField("ExtensionsEnabled").SetValue(o,true);
            options.GetField("ObsidianEnabled").SetValue(o,true);
            options.GetField("ObsidianVault").SetValue(o,dir);
            var obj=FormatterServices.GetUninitializedObject(l);
            GC.SuppressFinalize(obj);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            l.GetField("opt",flags).SetValue(obj,o);
            var results=l.GetField("shown",flags);
            var rows=(IList)Activator.CreateInstance(results.FieldType);
            results.SetValue(obj,rows);
            var aliases=(Dictionary<string,string>)options.GetField("CommandAliases").GetValue(o);
            aliases["!find"]="f";aliases["!note"]="n";aliases["!sync"]="s";
            int generation=0;
            foreach(var prefix in new[]{".","!","rb:"}){
                options.GetField("Prefix").SetValue(o,prefix);
                foreach(var pair in new[]{"f physics:Searching","n Title | Body:Create note","s:Review Obsidian","note Title | Body:Create note","notes:Searching","find subject:Searching",
                    "blog Title:Create blog","daily:Open daily","clip:Save clipboard","inbox:Searching","random:Searching",
                    "obsidian:Open vault","sync:Review Obsidian","theatron:Save theatron","bibliotheca:Save bibliotheca",
                    "publish:Open JEFFNET","drafts:Searching","recent:Searching"}){
                    rows.Clear();
                    var p=pair.Split(':');
                    l.GetMethod("Special",flags).Invoke(obj,new object[]{options.GetMethod("ExpandAlias").Invoke(o,new object[]{prefix+p[0]})});
                    string label=rows.Count==0?"":(string)rows[0].GetType().GetField("Name").GetValue(rows[0]);
                    if(rows.Count!=1 || !label.StartsWith(p[1]))throw new Exception(pair+" got "+label);
                    l.GetField("vaultGeneration",flags).SetValue(obj,++generation);
                }
                Console.WriteLine("PASS 18 command routes with "+prefix);
            }
        }finally{Directory.Delete(dir,true);}
    }
}
