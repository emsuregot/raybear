using System;
using System.Linq;
using System.IO;
using System.Drawing;
internal static class BridgeChecks {
    internal static void Run(Action<bool,string> check){
        var dir=Path.Combine(Path.GetTempPath(),"Vault # & ü "+Guid.NewGuid().ToString("N"));
        var config=Path.Combine(dir,".obsidian");
        var plugin=Path.Combine(config,"plugins",Bridge.Id);
        Directory.CreateDirectory(config);
        try{
            check(Bridge.Root("\""+dir+"\"")==dir,"paste quoted vault path");
            bool blocked=false;
            try{Bridge.Root(config);}catch(IOException){blocked=true;}
            check(blocked,"reject the configuration folder");
            check(Bridge.State(dir)=="Install bridge","missing bridge detected");
            Bridge.Install(dir);
            check(Bridge.State(dir).StartsWith("Enable "),"disabled bridge detected");
            var enabled=Path.Combine(config,"community-plugins.json");
            File.WriteAllText(enabled,"[\"obsidian-git\",\"raybear-hestia\"]");
            Bridge.Install(dir);
            check(Bridge.State(dir).StartsWith("Enabled"),"installed bridge detected");
            var js=Path.Combine(plugin,"main.js");
            File.WriteAllText(js,File.ReadAllText(js).Replace("\r\n","\n").Replace("\n","\r\n"));
            check(Bridge.State(dir).StartsWith("Enabled"),"Windows line endings accepted");
            File.WriteAllText(js,"old");
            check(Bridge.State(dir)=="Update bridge","old bridge detected");
            Bridge.Install(dir);
            check(Bridge.State(dir).StartsWith("Enabled") && File.ReadAllText(enabled).Contains("obsidian-git"),"repair preserves plugin settings");
            foreach(var kind in new[]{"publish","sync","ping"}){
                string uri=Bridge.UriFor(dir,kind,"1234");
                check(uri.StartsWith("obsidian://raybear-hestia?") && uri.Contains("&op="+kind+"&root="+Uri.EscapeDataString(dir)+"&ticket=1234"),"bridge route "+kind);
            }
            foreach(var name in new[]{"obsidian","daily"})check(Bridge.UriFor(dir,name,"").StartsWith("obsidian://"+(name=="daily"?"daily":"open")+"?vault="),"open "+name);
            var note=Hestia.Capture(dir,"note","Text | hello","");
            check(Hestia.Lookup(dir,"notes","Tex",()=>false).Single()==note,"note and notes");
            check(Hestia.Lookup(dir,"recent","",()=>false).Single()==note,"recent note");
            using(var stream=typeof(Bridge).Assembly.GetManifestResourceStream("obsidian.png"))
            using(var logo=new Bitmap(stream))check(logo.Width==128 && logo.Height==128,"Obsidian logo embedded");
            foreach(string pack in new[]{"Native","Tiles","Mono"})
            using(var panel=new PanelArt("DejaVu Sans Mono"))
            using(var b=new Bitmap(750,474))
            using(var g=Graphics.FromImage(b)){
                panel.Pack=pack;panel.VisibleRows=1;
                panel.Draw(g,new System.Collections.Generic.List<Entry>{new Entry("Obsidian",null,Bridge.Logo)},0,0,"",true);
                Color c=b.GetPixel(25,67);
                check(c.B>c.G+20,"Obsidian logo visible "+pack);
            }
        }finally{Directory.Delete(dir,true);}
    }
}
