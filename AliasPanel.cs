using System;
using System.Collections.Generic;
using System.Linq;

partial class Launcher
{
    const string AliasPage="aliases   /   find an app or command";
    void ShowAliases(){Push(AliasRows(),AliasPage);}
    string AliasId(Entry e,out bool route)
    {
        route=false;
        if(e==null)return null;
        if(page==GuidePage){
            if(opt.IsRoute(e.GuideId)){route=true;return e.GuideId;}
            e=e.GuideTarget;
        }else if(source!=root)return null;
        else {
            string query=opt.ExpandAlias(input.Text.Trim());
            string verb=(opt.ParseCommand(query)??query).Split(new[]{' ','\t'},2)[0];
            if(opt.IsRoute(verb) && (verb[0]!='!' || query.StartsWith(opt.Prefix,StringComparison.Ordinal))){
                route=true;return verb.ToLowerInvariant();
            }
        }
        if(e==null || !root.Contains(e))return null;
        if(e.Kind=="Command"){
            string key=e.Id.Split(new[]{"  ·  "},StringSplitOptions.None)[0];
            if(opt.IsRoute(key)){route=true;return key;}
            return e.Id;
        }
        return e.Kind=="Application"?e.Id:null;
    }
    List<Entry> AliasRows()
    {
        var rows=new List<Entry>();
        var seen=new HashSet<string>();
        Action<string,bool,string,string> add=(id,route,title,group)=>{
            if(!seen.Add((route?"r":"a")+id))return;
            var value=opt.AliasText(id,route);
            string label=String.Join(", ",Options.Names(value).Select(n=>(route?opt.Prefix:"")+n));
            rows.Add(new Entry(title+(label==""?"":"  ·  "+label),()=>EditAliases(id,route,title),
                route?"↳":"◇",group,group+" "+value){Pinned=value!=""});
        };
        foreach(var item in Keybinds.Build(root,opt,shortcut,bound.ContainsKey(2)))
            if(!item.IsShortcut && item.Group!="Quicklinks" && opt.IsRoute(item.Id))
                add(item.Id,true,item.Command+"  ·  "+item.Group,item.Group);
        foreach(var e in root.Where(x=>x.Kind=="Application" || x.Kind=="Command")){
            if(e.Kind=="Command" && opt.IsRoute(e.Id.Split(new[]{"  ·  "},StringSplitOptions.None)[0]))continue;
            add(e.Id,false,e.Name,e.Kind);
        }
        foreach(var id in opt.Aliases.Keys)add(id,false,id,"Saved");
        foreach(var id in opt.CommandAliases.Keys)add(id,true,opt.Display(id),"Saved");
        return rows.OrderByDescending(e=>e.Pinned).ThenBy(e=>e.Name).ToList();
    }
    void EditAliases(string id,bool route,string title)
    {
        bool saved=false;
        VaultDialog(delegate{
            using(var f=new BearForm("Aliases",560,264,Icon)){
                f.LabelAt(title,22,10,516,44,true);
                f.LabelAt(route?"Command aliases without "+opt.Prefix+"   ·   separate with commas":
                    "Search aliases   ·   separate with commas",22,60,516,26);
                var field=f.Field(22,94,516,34,false);
                field.Text=opt.AliasText(id,route);
                var hint=f.LabelAt(route?"Example   f, lookup   →   "+opt.Prefix+"f physics":
                    "Example   notes, hestia, write",22,132,516,58);
                f.ButtonAt("Clear",22,201,100,delegate{field.Clear();field.Focus();});
                f.ButtonAt("Cancel",286,201,118,()=>f.Close());
                f.AcceptButton=f.ButtonAt("Save",420,201,118,delegate{
                    var old=route?opt.CommandAliases:opt.Aliases;
                    var copy=new Dictionary<string,string>(old);
                    string error=opt.UpdateAliases(id,route,field.Text,root);
                    if(error!=null){hint.Text=error;return;}
                    if(!Save(config,opt)){
                        if(route)opt.CommandAliases=copy;else opt.Aliases=copy;
                        hint.Text="Could not save settings. Try again.";return;
                    }
                    saved=true;f.Close();
                },true);
                f.Shown+=delegate{field.Focus();field.SelectAll();};
                f.ShowDialog(this);
            }
        });
        if(!saved)return;
        if(page==AliasPage)SetPage(AliasRows(),AliasPage,input.Text,0);
        else if(page==GuidePage)SetPage(GuideRows(),GuidePage,input.Text,selected);
        else Filter();
        Notice("Aliases saved");
    }
}
