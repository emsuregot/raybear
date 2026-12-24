using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public partial class Options
{
    public bool HourRanking,IndexFiles,IndexText,RecentDocs,InlinePreview;
    public bool BarClicks=true;
    public List<string> Pins=new List<string>(),Browsers=new List<string>(),SearchFolders=new List<string>();
    public static readonly string[] BrowserNames={"Firefox","Zen","Chrome","Edge"};
    public bool IndexOn(){return IndexFiles || IndexText || RecentDocs || Browsers.Count!=0;}
    public void NormalizeSearch(){
        Pins=(Pins??new List<string>()).Where(s=>!String.IsNullOrEmpty(s)).Distinct().ToList();
        Browsers=(Browsers??new List<string>()).Where(BrowserNames.Contains).Distinct().ToList();
        SearchFolders=(SearchFolders??new List<string>()).Where(s=>!String.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
internal sealed class IndexedItem
{
    public string Name,Target,Kind,Body;
    public bool TextOnly;
    public int Score(string query,string scope){
        if(TextOnly && scope!="in")return -1;
        if(scope=="bm" && Kind!="Bookmark" || scope=="recent" && Kind!="Recent" ||
           scope=="folder" && Kind!="Folder" || scope=="file" && Kind!="File")return -1;
        if(scope=="in")return Body!=null && query.Length>0 && Body.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0?1:-1;
        if(query.Length==0)return 0;
        int i=Name.IndexOf(query,StringComparison.OrdinalIgnoreCase);
        if(i==0)return Name.Length==query.Length?6:5;
        if(i>0)return 4;
        if(Kind=="Bookmark" && Target.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return 3;
        return -1;
    }
}
internal sealed class SearchIndex
{
    public readonly List<IndexedItem> Items=new List<IndexedItem>();
    public readonly List<string> Warnings=new List<string>();
    Dictionary<string,IndexedItem> recent;
    HashSet<string> files;
    HashSet<string> links;
    int textLeft=8*1024*1024;
    static string Local(string s){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),s);}
    static string Roam(string s){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),s);}
    internal static bool IsText(string path){
        switch(Path.GetExtension(path).ToLowerInvariant()){
            case ".txt":case ".md":case ".markdown":return true;
            default:return false;
        }
    }
    internal static bool LocalFile(string path){
        if(String.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") || path.StartsWith("//"))return false;
        try{
            if(Path.DirectorySeparatorChar=='\\' && new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)return false;
            return (File.GetAttributes(path)&(FileAttributes.Offline|FileAttributes.ReparsePoint))==0;
        }catch{return false;}
    }
    public static string ReadText(string path,int count){
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(stream,Encoding.UTF8,true)){
            var chars=new char[count];
            return new string(chars,0,reader.ReadBlock(chars,0,count));
        }
    }
    void Walk(string root,Options opt,CancellationToken token){
        if(!LocalFile(root) || !Directory.Exists(root)){Warnings.Add("Skipped "+root);return;}
        var dirs=new Queue<string>();dirs.Enqueue(root);
        while(dirs.Count>0 && files.Count<25000){
            token.ThrowIfCancellationRequested();
            try{
                foreach(string path in Directory.EnumerateFileSystemEntries(dirs.Dequeue())){
                    token.ThrowIfCancellationRequested();
                    if(files.Count>=25000)break;
                    try{
                        var attr=File.GetAttributes(path);
                        if((attr&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0 || !files.Add(path))continue;
                        bool folder=(attr&FileAttributes.Directory)!=0;
                        if(folder)dirs.Enqueue(path);
                        var item=new IndexedItem{TextOnly=!opt.IndexFiles,Name=Path.GetFileName(path),Target=path,Kind=folder?"Folder":"File"};
                        if(!folder && opt.IndexText && IsText(path) && textLeft>0){
                            item.Body=ReadText(path,(int)Math.Min(new FileInfo(path).Length,Math.Min(65536,textLeft)));textLeft-=item.Body.Length;
                        }
                        IndexedItem existing;
                        if(recent.TryGetValue(path,out existing))existing.Body=item.Body;
                        else if(opt.IndexFiles || item.Body!=null)Items.Add(item);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    void Recent(CancellationToken token){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try{
            foreach(var path in Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Recent),"*.lnk")
                .OrderByDescending(File.GetLastWriteTimeUtc).Take(120)){
                token.ThrowIfCancellationRequested();
                dynamic link=null;
                try{
                    link=shell.CreateShortcut(path);
                    string target=link.TargetPath;
                    if(!LocalFile(target)||!File.Exists(target)||recent.ContainsKey(target))continue;
                    Items.Add(recent[target]=new IndexedItem{Name=Path.GetFileName(target),Kind="Recent",Target=target});
                }catch(Exception){}finally{if(link!=null)Marshal.ReleaseComObject(link);}
            }
        }finally{Marshal.ReleaseComObject(shell);}
    }
    internal void AddLink(string title,string url){
        Uri uri;
        if(links==null)links=new HashSet<string>(Items.Where(i=>i.Kind=="Bookmark").Select(i=>i.Target),StringComparer.Ordinal);
        if(links.Count>=10000 || String.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url,UriKind.Absolute,out uri) ||
           (uri.Scheme!="http" && uri.Scheme!="https") || uri.Host=="" || !String.IsNullOrEmpty(uri.UserInfo) || !links.Add(uri.AbsoluteUri))return;
        Items.Add(new IndexedItem{Target=uri.AbsoluteUri,Name=String.IsNullOrWhiteSpace(title)?uri.Host:title,Kind="Bookmark"});
    }
    internal void ChromeTree(object node,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var map=node as Dictionary<string,object>;
        if(map!=null){
            object name,url;
            if(map.TryGetValue("url",out url) && map.TryGetValue("name",out name))AddLink(name as string,url as string);
            else foreach(var v in map.Values)ChromeTree(v,token);
        }else if(!(node is string) && node is System.Collections.IEnumerable)foreach(var v in (System.Collections.IEnumerable)node)ChromeTree(v,token);
    }
    // Query bookmark rows only. The live browser database is opened read-only.
    const string Sql="winsqlite3.dll";
    [DllImport(Sql,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Sql,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int bytes,out IntPtr stmt,IntPtr tail);
    [DllImport(Sql,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Sql,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport(Sql,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Sql,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
    internal void Places(string path,CancellationToken token){
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try{
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0 ||
               sqlite3_prepare16_v2(db,"SELECT b.title,p.url FROM moz_bookmarks b JOIN moz_places p ON b.fk=p.id WHERE b.type=1 LIMIT 10000",-1,out stmt,IntPtr.Zero)!=0)
                throw new IOException("Bookmark database unavailable");
            int rc;
            while((rc=sqlite3_step(stmt))==100){
                token.ThrowIfCancellationRequested();
                AddLink(Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0)),Marshal.PtrToStringUni(sqlite3_column_text16(stmt,1)));
            }
            if(rc!=101)throw new IOException("Profile busy");
        }finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);if(db!=IntPtr.Zero)sqlite3_close(db);}
    }
    void Browser(string browser,CancellationToken token){
        bool chrome=browser=="Chrome" || browser=="Edge";
        string root=chrome?Local(browser=="Chrome"?@"Google\Chrome\User Data":@"Microsoft\Edge\User Data"):
            Roam(browser=="Firefox"?@"Mozilla\Firefox\Profiles":@"zen\Profiles");
        int found=0;
        if(Directory.Exists(root))foreach(string profile in Directory.GetDirectories(root)){
            token.ThrowIfCancellationRequested();
            string file=Path.Combine(profile,chrome?"Bookmarks":"places.sqlite");
            if(!File.Exists(file) || !LocalFile(file))continue;
            try{
                if(chrome){
                    if(new FileInfo(file).Length>16777216)throw new IOException();
                    var json=new JavaScriptSerializer{MaxJsonLength=16777216};
                    var tree=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
                    ChromeTree(tree["roots"],token);
                }else Places(file,token);
                found++;
            }catch(OperationCanceledException){throw;}catch(Exception){Warnings.Add(browser+" profile busy or unavailable");}
        }
        if(found==0)Warnings.Add(browser+" · no readable bookmarks");
    }
    internal static SearchIndex Build(Options opt,CancellationToken token){
        var result=new SearchIndex{
            recent=new Dictionary<string,IndexedItem>(StringComparer.OrdinalIgnoreCase),
            files=new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            links=new HashSet<string>(StringComparer.Ordinal)
        };
        if(opt.RecentDocs)try{result.Recent(token);}catch(OperationCanceledException){throw;}catch{result.Warnings.Add("Recent documents unavailable");}
        foreach(var name in opt.Browsers)try{result.Browser(name,token);}catch(OperationCanceledException){throw;}catch{result.Warnings.Add(name+" unavailable");}
        if(opt.IndexFiles || opt.IndexText){
            var roots=opt.SearchFolders.Count>0?opt.SearchFolders.ToArray():new[]{
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")};
            foreach(var path in roots)result.Walk(path,opt,token);
        }
        if(result.files.Count>=25000 || result.textLeft==0 || result.links.Count>=10000)result.Warnings.Add("Index limit reached");
        // Builders only need these lookup tables during traversal.
        result.files=null;
        result.recent=null;
        result.links=null;
        result.Items.TrimExcess();
        return result;
    }
    internal List<IndexedItem> Find(string q,string scope,CancellationToken token){
        var matches=new List<IndexedItem>[7];
        for(int i=0;i<7;i++)matches[i]=new List<IndexedItem>();
        foreach(var item in Items){
            token.ThrowIfCancellationRequested();
            int score=item.Score(q,scope);
            if(scope=="file" && item.Kind=="Recent")score=item.Score(q,"");
            if(score>=0 && matches[score].Count<60)matches[score].Add(item);
        }
        return matches.Reverse().SelectMany(x=>x).Take(60).ToList();
    }
}
