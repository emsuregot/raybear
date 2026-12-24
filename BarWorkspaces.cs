using System;
using System.Collections.Generic;
using System.Linq;

partial class Launcher
{
    void Workspaces()
    {
        var rows=new List<Entry>{new Entry("Create an app group",()=>CommandDraft(opt.Prefix+"workspace add "),"＋"),
            new Entry("Switch windows",Switcher,"▤")};
        foreach(string name in opt.BarWorkspaces.Keys.OrderBy(n=>n)){
            string key=name;
            rows.Add(new Entry(key,()=>WorkspaceMenu(key),"▦","Workspace"));
        }
        Push(rows,"workspaces");
    }
    void WorkspaceMenu(string name)
    {
        var ids=opt.BarWorkspaces[name];
        var apps=ids.Select(id=>root.FirstOrDefault(e=>e.Kind=="Application" && e.Id==id)).ToList();
        var rows=new List<Entry>();
        if(apps.Any(a=>a!=null))rows.Add(new Entry("Open all · "+String.Join(", ",apps.Where(a=>a!=null).Select(a=>a.Name)),delegate{
            var errors=new List<string>();
            foreach(var app in apps.Where(a=>a!=null))try {LaunchApp(app,false);}catch(Exception){errors.Add(app.Name);}
            if(errors.Count!=0)Notice("Could not open "+String.Join(", ",errors));
        },"▶","Workspace"));
        if(ids.Count<12)rows.Add(new Entry("Add an application",delegate{
            var options=root.Where(e=>e.Kind=="Application"&&!ids.Contains(e.Id)).Select(e=>
                new Entry(e.Name,delegate{
                    ids.Add(e.Id);
                    if(!Save(config,opt)){ids.Remove(e.Id);return;}
                    GoBack();GoBack();WorkspaceMenu(name);
                },"＋","Add")).ToList();
            if(options.Count==0)options.Add(new Entry("No additional applications found",GoBack));
            Push(options,"choose app   /   "+name);
        },"＋"));
        for(int i=0;i<ids.Count;i++){
            int n=i;
            rows.Add(new Entry("Remove · "+(apps[n]==null?"Unavailable app":apps[n].Name),delegate{
                string id=ids[n];ids.RemoveAt(n);
                if(!Save(config,opt)){ids.Insert(n,id);return;}
                GoBack();WorkspaceMenu(name);
            },"×","Remove"));
        }
        rows.Add(new Entry("Delete this group",delegate{
            Push(new List<Entry>{new Entry("Cancel",GoBack),new Entry("Delete group · keep all apps",delegate{
                opt.BarWorkspaces.Remove(name);
                if(!Save(config,opt)){opt.BarWorkspaces[name]=ids;return;}
                Open(false);Workspaces();
            })},"confirm deletion");
        },"×"));
        Push(rows,"workspace   /   "+name);
    }
    void WorkspaceCommand(string arg)
    {
        if(arg.StartsWith("add ",StringComparison.Ordinal)) {
            string name=arg.Substring(4).Trim();
            if(name.Length>0 && name.Length<=32 && name!="add" && !name.StartsWith("add ") && !opt.BarWorkspaces.ContainsKey(name)){
                shown.Add(new Entry("Create workspace · "+name,delegate{
                    opt.BarWorkspaces.Add(name,new List<string>());
                    if(!Save(config,opt)){opt.BarWorkspaces.Remove(name);return;}
                    WorkspaceMenu(name);
                },"＋","Workspace"));return;
            }
        }
        if(opt.BarWorkspaces.ContainsKey(arg))shown.Add(new Entry("Manage or launch · "+arg,()=>WorkspaceMenu(arg),"▦","Workspace"));
        shown.Add(new Entry("Workspaces",Workspaces,"▦","Desktop bar"));
    }
}
