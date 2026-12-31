using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Launcher
{
    const string LinkPage="quicklinks";
    void LinkMenu(){Push(LinkRows(),LinkPage);}
    void SyncLinks(){
        root.RemoveAll(e=>e.Kind=="Quicklink");
        if(opt.QuicklinksEnabled)foreach(var link in opt.Quicklinks){
            var item=link;
            root.Add(new Entry(opt.Prefix+item.Name,()=>OpenLink(item,""),item.Icon,"Quicklink",item.Name+" "+new Uri(item.Url).Host)
                {CommandId=item.Id,Data=item.Url});
        }
    }
    void OpenLink(Quicklink link,string term){
        if(!opt.QuicklinksEnabled||!opt.Quicklinks.Contains(link))return;
        string address=term==""?Quicklink.Address(link.Url,null):Quicklink.Address(link.Search,term);
        if(address==null){Notice("Add a search URL in Quicklinks");return;}
        Start(address);
    }
    bool LinkQuery(string q){
        if(!opt.QuicklinksEnabled||!q.StartsWith(opt.Prefix,StringComparison.Ordinal))return false;
        var parts=q.Substring(opt.Prefix.Length).Split(new[]{' ','\t'},2);
        string term=parts.Length==1?"":parts[1].Trim();
        if(parts[0].Equals("add",StringComparison.OrdinalIgnoreCase)){
            shown.Clear();
            var pair=term.Split(new[]{' ','\t'},2);
            var item=Quicklink.From(pair[0],pair.Length>1?pair[1].Trim():"");
            shown.Add(new Entry(item.Error()==null?"Save "+opt.Prefix+item.Name+"  ·  "+item.Url:opt.Prefix+"add blog https://example.com",
                delegate{if(item.Error()!=null)EditLink(null,item);else CommitLink(null,item);},"+","Quicklink"));
            return true;
        }
        var link=opt.Quicklinks.FirstOrDefault(x=>x.Name.Equals(parts[0],StringComparison.OrdinalIgnoreCase));
        if(link==null)return false;
        shown.Clear();
        if(term=="")shown.Add(root.First(e=>e.Kind=="Quicklink"&&e.Id==link.Id));
        else if(Quicklink.Address(link.Search,term)==null)shown.Add(new Entry("Edit search URL for "+link.Name,()=>EditLink(link,link),link.Icon,"Edit"));
        else shown.Add(new Entry(link.Name+"  ·  "+term,()=>OpenLink(link,term),link.Icon,"Quicklink"){Data=Quicklink.Address(link.Search,term)});
        return true;
    }
    List<Entry> LinkRows(){
        var rows=new List<Entry>{new Entry("Quicklinks",delegate{
            opt.QuicklinksEnabled=!opt.QuicklinksEnabled;
            if(!Save(config,opt))opt.QuicklinksEnabled=!opt.QuicklinksEnabled;
            SyncLinks();BindKeys();SetPage(LinkRows(),LinkPage,"",0);
        },"↗",opt.QuicklinksEnabled?"On":"Off")};
        if(opt.QuicklinksEnabled)rows.Add(new Entry("Add Quicklink",()=>EditLink(null,new Quicklink()),"+","New"));
        foreach(var link in opt.Quicklinks.OrderBy(l=>l.Name)){
            var item=link;
            rows.Add(new Entry(opt.Prefix+item.Name+"  ·  "+new Uri(item.Url).Host,delegate{
                Push(new List<Entry>{
                    new Entry("Edit",()=>EditLink(item,item)),
                    new Entry("Delete "+opt.Prefix+item.Name,()=>Push(new List<Entry>{
                        new Entry("Cancel",GoBack),new Entry("Confirm delete",()=>CommitLink(item,null))},"delete quicklink"))
                },"manage "+item.Name);
            },item.Icon,"Manage"));
        }
        return rows;
    }
    bool CommitLink(Quicklink before,Quicklink after){
        if(after!=null){
            if(opt.RouteFor(after.Name)!=null){Notice("Name used by a command alias");return false;}
            if(after.Error()!=null){Notice(after.Error());return false;}
            if(opt.Quicklinks.Any(x=>x!=before&&x.Id==after.Id)){Notice("Name already used · edit in Quicklinks");return false;}
        }
        var saved=json.Serialize(opt);
        if(before!=null){
            opt.Quicklinks.Remove(before);
            foreach(var map in new[]{opt.Shortcuts,opt.Aliases}){
                string v;if(map.TryGetValue(before.Id,out v)){
                    map.Remove(before.Id);if(after!=null)map[after.Id]=v;
                }
            }
        }
        if(after!=null)opt.Quicklinks.Add(after);
        if(!Save(config,opt)){opt=json.Deserialize<Options>(saved);SyncLinks();BindKeys();return false;}
        SyncLinks();BindKeys();Open(false);LinkMenu();
        Notice(after==null?"Quicklink removed":"Saved "+opt.Prefix+after.Name);
        return true;
    }
    void EditLink(Quicklink old,Quicklink seed){
        Quicklink pending=null;bool prior=stayOpen;stayOpen=true;
        try{
            using(var f=new BearForm("Quicklinks",570,415,Icon)){
                f.LabelAt(old==null?"New Quicklink":"Edit Quicklink",22,10,520,40,true);
                f.LabelAt("Command without "+opt.Prefix,22,62,380,24);
                f.LabelAt("Icon",445,62,90,24);
                var name=f.Field(22,90,400,32,false);name.Text=seed.Name;
                var icon=f.Field(445,90,102,32,false);icon.Text=seed.Icon;
                f.LabelAt("Website URL",22,134,520,24);
                var url=f.Field(22,162,525,32,false);url.Text=seed.Url;
                f.LabelAt("Optional search URL with {query}",22,208,520,24);
                var search=f.Field(22,236,525,32,false);search.Text=seed.Search;
                var info=f.LabelAt("Example   https://www.youtube.com/results?search_query={query}",22,272,525,58);
                f.ButtonAt("Cancel",286,348,120,()=>f.Close());
                f.AcceptButton=f.ButtonAt("Save",425,348,122,delegate{
                    var link=new Quicklink{Name=name.Text.Trim(),Url=url.Text.Trim(),Search=search.Text.Trim(),Icon=icon.Text.Trim()};
                    string err=opt.RouteFor(link.Name)!=null?"Name used by a command alias":link.Error();
                    if(err!=null){info.Text=err;return;}
                    if(opt.Quicklinks.Any(x=>x!=old&&x.Id==link.Id)){info.Text="This name is taken.";return;}
                    pending=link;f.Close();
                },true);
                f.ShowDialog(this);
            }
        }finally{stayOpen=prior;input.Focus();}
        if(pending!=null)CommitLink(old,pending);
    }
}
