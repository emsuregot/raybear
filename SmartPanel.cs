using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using CancellationTokenSource=System.Threading.CancellationTokenSource;

partial class Launcher
{
    const string SmartPage="smart search   /   Enter changes   ·   Esc back";
    SearchIndex localIndex=new SearchIndex();
    CancellationTokenSource building,queryJob;
    DateTime refreshed;
    string indexStatus="No sources enabled";
    void SmartMenu(){Push(SmartRows(),SmartPage);}
    void SmartChange(Action change,bool rebuild)
    {
        string old=json.Serialize(opt);
        change();
        if(!Save(config,opt)){opt=json.Deserialize<Options>(old);return;}
        if(rebuild)RefreshIndex();
        if(page==SmartPage)SetPage(SmartRows(),SmartPage,input.Text,selected);
    }
    List<Entry> SmartRows(){
        var rows=new List<Entry>();
        Action<string,bool,Action,bool> toggle=(label,on,change,rebuild)=>rows.Add(
            new Entry(label,()=>SmartChange(change,rebuild),"◉",on?"On":"Off"));
        toggle("Adaptive ranking",opt.Ranking,()=>opt.Ranking=!opt.Ranking,false);
        toggle("Learn apps by hour",opt.HourRanking,()=>opt.HourRanking=!opt.HourRanking,false);
        toggle("File and folder index",opt.IndexFiles,()=>opt.IndexFiles=!opt.IndexFiles,true);
        toggle("Search inside text and Markdown · in:",opt.IndexText,()=>opt.IndexText=!opt.IndexText,true);
        toggle("Recent documents · recent:",opt.RecentDocs,()=>opt.RecentDocs=!opt.RecentDocs,true);
        toggle("Inline previews · Ctrl+I",opt.InlinePreview,()=>opt.InlinePreview=!opt.InlinePreview,false);
        foreach(string name in Options.BrowserNames){
            string browser=name;
            toggle(name+" bookmarks · bm:",opt.Browsers.Contains(browser),delegate{
                if(!opt.Browsers.Remove(browser))opt.Browsers.Add(browser);
            },true);
        }
        rows.Add(new Entry("Refresh index · "+indexStatus,()=>SmartChange(delegate{},true),"↻"));
        foreach(string warning in localIndex.Warnings.Distinct())rows.Add(new Entry(warning,()=>RefreshIndex(),"!","Retry"));
        rows.Add(new Entry(opt.SearchFolders.Count==0?"Choose folders · currently Desktop, Documents, Downloads":"Add search folder",ChooseSearchFolder,"＋"));
        foreach(string f in opt.SearchFolders){
            string folder=f;
            rows.Add(new Entry("Remove · "+folder,()=>SmartChange(delegate{
                opt.SearchFolders.Remove(folder);
                if(opt.SearchFolders.Count==0)opt.IndexFiles=opt.IndexText=false;
            },true),"−","Folder"));
        }
        rows.Add(new Entry("Reset ranking history",delegate{usage.Clear();Save(stats,usage);Notice("Ranking history cleared",false);},"↻"));
        if(opt.Pins.Count>0)rows.Add(new Entry("Clear "+opt.Pins.Count+" pinned results",()=>SmartChange(()=>opt.Pins.Clear(),false),"×"));
        return rows;
    }
    void ChooseSearchFolder(){
        bool old=stayOpen;stayOpen=true;
        try{
            using(var dlg=new FolderBrowserDialog{Description="Choose a local folder. The first selection replaces the three defaults.",ShowNewFolderButton=false}){
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                string folder=dlg.SelectedPath;
                if(!SearchIndex.LocalFile(folder)){Notice("Choose an available local folder");return;}
                if(!opt.SearchFolders.Contains(folder,StringComparer.OrdinalIgnoreCase))
                    SmartChange(()=>opt.SearchFolders.Add(folder),true);
            }
        }finally{stayOpen=old;ResumeTyping();}
    }
    async void RefreshIndex(bool keepCurrent=false){
        if(building!=null)building.Cancel();
        if(!dictionaryOpen && queryJob!=null)queryJob.Cancel();
        if(!keepCurrent || !opt.IndexOn())localIndex=new SearchIndex();
        if(!opt.IndexOn()){indexStatus="No sources enabled";return;}
        var snapshot=new Options{IndexFiles=opt.IndexFiles,IndexText=opt.IndexText,RecentDocs=opt.RecentDocs,
            SearchFolders=opt.SearchFolders.ToList(),Browsers=opt.Browsers.ToList()};
        var job=building=new CancellationTokenSource();
        indexStatus="Indexing…";
        try{
            var index=await Task.Run(()=>SearchIndex.Build(snapshot,job.Token),job.Token);
            if(job.IsCancellationRequested || IsDisposed || Disposing)return;
            localIndex=index;refreshed=DateTime.UtcNow;
            indexStatus=index.Items.Count+" entries";
            if(Visible && page==SmartPage)SetPage(SmartRows(),SmartPage,input.Text,selected);
            else if(Visible && source==root && input.TextLength>0 && previewItem==null)Filter();
        }catch(OperationCanceledException){}
        catch(Exception ex){indexStatus="Could not refresh";Startup.Trace(ex.GetType().Name);}
        finally{if(building==job)building=null;job.Dispose();}
    }
    void StopQuery(){if(queryJob!=null)queryJob.Cancel();}
    async void FindLocal(string query){
        if(!opt.IndexOn())return;
        string scope="",q=query;
        int colon=query.IndexOf(':');
        if(colon>=0){
            string name=query.Substring(0,colon).ToLowerInvariant();
            if(!new[]{"bm","recent","in","file","folder"}.Contains(name))return;
            if((name=="in" && !opt.IndexText) || (name=="recent" && !opt.RecentDocs) ||
                (name=="bm" && opt.Browsers.Count==0) || ((name=="file" || name=="folder") && !opt.IndexFiles))return;
            scope=name;q=query.Substring(colon+1).Trim();shown.Clear();
        }else if(q.Length<2 || q.StartsWith(opt.Prefix) || q.StartsWith("!") || q=="settings" || q=="keybinds")return;
        if(scope=="in" && q.Length<2){shown.Add(new Entry("Type at least two characters after in:",()=>ResumeTyping(),"⌕","Text"));return;}
        var job=queryJob=new CancellationTokenSource();
        var index=localIndex;
        var results=shown;
        try{
            await Task.Delay(90,job.Token);
            var matches=await Task.Run(()=>index.Find(q,scope,job.Token),job.Token);
            if(job.IsCancellationRequested || IsDisposed || !Visible || results!=shown || source!=root || previewItem!=null)return;
            var old=Current;
            var entries=matches.Select(item=>{
                var hit=item;
                bool web=hit.Kind=="Bookmark";
                string name=hit.Name;
                if(scope=="in" && hit.Body!=null){
                    int pos=hit.Body.IndexOf(q,StringComparison.OrdinalIgnoreCase);
                    int start=Math.Max(0,pos-18);
                    name+="  ·  "+hit.Body.Substring(start,Math.Min(90,hit.Body.Length-start)).Replace('\n',' ').Replace('\r',' ').Trim();
                    if(name.Length>110)name=name.Substring(0,110)+"…";
                }
                string target=hit.Target;
                return new Entry(name,()=>Start(target),web?"↗":"□",hit.Kind){
                    Path=web?null:hit.Target,Data=hit.Target,Indexed=true};
            }).ToList();
            int at=shown.FindIndex(x=>x.Kind=="Web" || x.Kind=="Search");
            if(at<0)at=shown.Count;
            if(scope=="")at=Math.Min(at,Math.Max(4,shown.TakeWhile(x=>opt.Pins.Contains(x.Id)).Count()));
            shown.InsertRange(at,entries);
            if(scope!="" && shown.Count==0)shown.Add(new Entry(building!=null?"Indexing…":"No matches · open Smart search",SmartMenu,"⌕","Settings"));
            ResizePanel();
            if(old!=null && selected>0)SelectRow(shown.IndexOf(old));else SelectRow(0);
        }catch(OperationCanceledException){}
        catch(Exception ex){Startup.Trace(ex.GetType().Name);}
        finally{if(queryJob==job)queryJob=null;job.Dispose();}
    }
    bool CanPin(Entry e){return e!=null && root.Contains(e) && (e.Kind=="Application" || e.Kind=="Command");}
    void TogglePin(Entry e){
        if(!CanPin(e))return;
        bool pin=!opt.Pins.Remove(e.Id);
        if(pin)opt.Pins.Insert(0,e.Id);
        if(!Save(config,opt)){if(pin)opt.Pins.Remove(e.Id);else opt.Pins.Add(e.Id);return;}
        Filter();
        if(shown.Contains(e))SelectRow(shown.IndexOf(e));
        Notice(pin?"Pinned · "+e.Name:"Unpinned · "+e.Name,false);
    }

    Entry previewItem;
    Bitmap previewImage;
    string previewText;
    int previewVersion;
    void ClosePreview(){
        if(previewItem==null)return;
        previewItem=null;previewVersion++;
        if(previewImage!=null)previewImage.Dispose();
        previewImage=null;previewText=null;
        if(!Disposing && !IsDisposed){ResizePanel();Invalidate();}
    }
    bool CanPreview(Entry e){
        return opt.InlinePreview && e!=null && e.Path!=null && (e.Kind=="File" || e.Kind=="Recent" || e.Kind=="Folder");
    }
    async void Preview(Entry e){
        if(previewItem!=null){ClosePreview();return;}
        if(!CanPreview(e))return;
        previewItem=e;previewText="Loading…";int version=++previewVersion;
        ResizePanel();Invalidate();
        Bitmap thumb=null;
        try{
            string text=await Task.Run(delegate{
                string path=e.Path;
                if(!SearchIndex.LocalFile(path))return "File unavailable";
                if(Directory.Exists(path))return String.Join(Environment.NewLine,Directory.EnumerateFileSystemEntries(path).Take(12).Select(Path.GetFileName));
                var info=new FileInfo(path);
                if(SearchIndex.IsText(path))return SearchIndex.ReadText(path,4096);
                if(new[]{".jpg",".jpeg",".png",".bmp",".gif"}.Contains(info.Extension.ToLowerInvariant()) && info.Length<=12*1024*1024){
                    using(var image=Image.FromFile(path)){
                        if((long)image.Width*image.Height<=16000000){
                            double factor=Math.Min(1,Math.Min(960.0/image.Width,520.0/image.Height));
                            thumb=new Bitmap(image,Math.Max(1,(int)(image.Width*factor)),Math.Max(1,(int)(image.Height*factor)));
                            return "";
                        }
                    }
                }
                return info.Length.ToString("N0")+" bytes"+Environment.NewLine+info.LastWriteTime.ToString("g");
            });
            if(!IsDisposed && version==previewVersion){previewImage=thumb;thumb=null;previewText=text;Invalidate();}
        }catch(Exception){if(version==previewVersion && !IsDisposed){previewText="Preview unavailable";Invalidate();}}
        finally{if(thumb!=null)thumb.Dispose();}
    }
    void PaintPreview(Graphics g){
        var r=new Rectangle(Px(14),Px(50),Width-Px(28),Px(34*art.VisibleRows));
        using(var brush=new SolidBrush(Theme.Current.Background))g.FillRectangle(brush,r);
        art.Text(g,Path.GetFileName(previewItem.Path),art.Normal,art.Accent,24,52,700,33);
        art.Text(g,previewItem.Path,art.Small,art.Muted,24,85,700,24);
        r=new Rectangle(Px(24),Px(119),Width-Px(48),Px(34*art.VisibleRows-79));
        if(previewImage!=null){
            double zoom=Math.Min(1,Math.Min((double)r.Width/previewImage.Width,(double)r.Height/previewImage.Height));
            int w=(int)(previewImage.Width*zoom),h=(int)(previewImage.Height*zoom);
            g.DrawImage(previewImage,r.X+(r.Width-w)/2,r.Y+(r.Height-h)/2,w,h);
        }else TextRenderer.DrawText(g,previewText,art.Small,r,art.Ink,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
    }
}
