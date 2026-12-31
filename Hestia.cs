using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

internal static class Hestia
{
    internal static readonly string[] Commands = {
        "note","notes","find","blog","daily","clip","inbox","random","obsidian",
        "sync","theatron","bibliotheca","publish","drafts","recent"
    };

    internal static void RequireVault(string root)
    {
        if(!Path.IsPathRooted(root) || !Directory.Exists(Path.Combine(root,".obsidian")))
            throw new IOException("Vault unavailable · check the Obsidian extension");
    }
    internal static string Folder(string root, string kind, bool create)
    {
        RequireVault(root);
        string path=root;
        string rel=kind=="blog"?"JEFFNET/Blogs":kind=="theatron"?"JEFFNET/Notes/Theatron":
            kind=="bibliotheca"?"JEFFNET/Notes/Bibliotheca":kind=="clip"||kind=="inbox"?"Inbox":"";
        if(rel!="")foreach(string part in rel.Split('/')){
            path=Path.Combine(path,part);
            if(!Directory.Exists(path)){
                if(!create)return null;
                Directory.CreateDirectory(path);
            }
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Linked folders are excluded");
        }
        return path;
    }
    internal static string Capture(string root,string kind,string arg,string clipboard)
    {
        string[] parts=arg.Split(new[]{'|'},2);
        string title=parts[0].Trim(),body=parts.Length==2?parts[1].Trim():"";
        string header="";
        if(kind=="clip"){
            if(String.IsNullOrWhiteSpace(clipboard))throw new ArgumentException("Copy text before capturing");
            if(title=="")title="Clip "+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            body=clipboard;
        }else if(kind=="blog"){
            header="---\ndraft: true\npublish: post\n---";
        }else if(kind=="theatron" || kind=="bibliotheca"){
            if(parts.Length==1 && Uri.IsWellFormedUriString(title,UriKind.Absolute)){body=title;title="";}
            if(body=="")body=(clipboard??"").Trim();
            Uri url;
            if(!Uri.TryCreate(body,UriKind.Absolute,out url) || (url.Scheme!="https" && url.Scheme!="http") ||
               url.UserInfo!="" || !url.IsWellFormedOriginalString())
                throw new ArgumentException("Use a web address or copy one to the clipboard");
            string host=url.Host.ToLowerInvariant();
            if(kind=="theatron" && !(host=="youtu.be" || host=="youtube.com" || host.EndsWith(".youtube.com")))
                throw new ArgumentException("Theatron needs a YouTube link");
            if(title=="")title=(kind=="theatron"?"Video ":"Article ")+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            header="---\ndraft: true\nsource: '"+url.AbsoluteUri.Replace("'","''")+"'\ntags: ["+
                (kind=="theatron"?"video, youtube":"article")+"]\n---";
            body="<"+url.AbsoluteUri+">";
        }else if(kind!="note")throw new ArgumentException("Unknown capture command");
        return Vault.Create(Folder(root,kind,true),title,body,header);
    }
    static readonly Regex Draft=new Regex(@"^draft\s*:\s*true\s*(?:#.*)?$",RegexOptions.IgnoreCase);
    static bool IsDraft(string text)
    {
        using(var r=new StringReader(text)){
            if(r.ReadLine()!="---")return false;
            string line;bool found=false;
            while((line=r.ReadLine())!=null){
                if(line=="---" || line=="...")return found;
                if(Draft.IsMatch(line))found=true;
            }
            return false;
        }
    }
    internal static List<string> Lookup(string root,string kind,string query,Func<bool> cancelled)
    {
        string dir=Folder(root,kind,false);
        var found=new List<KeyValuePair<string,DateTime>>();
        if(dir==null)return new List<string>();
        var pending=new Stack<string>();pending.Push(dir);
        char[] buffer=new char[65536];
        while(pending.Count>0){
            string current=pending.Pop();
            try{
                foreach(string path in Directory.EnumerateFileSystemEntries(current)){
                    if(cancelled())return new List<string>();
                    string name=Path.GetFileName(path);
                    if(name.StartsWith("."))continue;
                    try{
                        var attr=File.GetAttributes(path);
                        if((attr&(FileAttributes.ReparsePoint|FileAttributes.Hidden))!=0)continue;
                        if((attr&FileAttributes.Directory)!=0){pending.Push(path);continue;}
                        if(!name.EndsWith(".md",StringComparison.OrdinalIgnoreCase) ||
                            name.EndsWith(".excalidraw.md",StringComparison.OrdinalIgnoreCase))continue;
                        bool match=(kind=="notes"?Path.GetFileNameWithoutExtension(path):path.Substring(root.Length))
                            .IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
                        if(kind=="drafts" || (!match && kind=="find")){
                            using(var r=File.OpenText(path)){
                                int n=r.ReadBlock(buffer,0,buffer.Length);
                                string text=new string(buffer,0,n);
                                if(kind=="drafts"){if(!IsDraft(text))continue;}
                                else match=text.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
                                    (query.StartsWith("#") && query.Length>1 && HasTag(text,query.Substring(1)));
                            }
                        }
                        if(match)found.Add(new KeyValuePair<string,DateTime>(path,File.GetLastWriteTimeUtc(path)));
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }catch(IOException){if(current==dir)throw;}catch(UnauthorizedAccessException){if(current==dir)throw;}
        }
        if(kind=="random" && found.Count>0)return new List<string>{found[new Random().Next(found.Count)].Key};
        var ordered=kind=="notes"?found.OrderBy(x=>Path.GetFileName(x.Key)):found.OrderByDescending(x=>x.Value);
        return ordered.Take(500).Select(x=>x.Key).ToList();
    }
    static bool HasTag(string text,string tag)
    {
        using(var r=new StringReader(text)){
            if(r.ReadLine()!="---")return false;
            string line;bool tags=false;
            while((line=r.ReadLine())!=null && line!="---"){
                if(line.StartsWith("tags:",StringComparison.OrdinalIgnoreCase)){tags=true;line=line.Substring(5);}
                else if(!line.TrimStart().StartsWith("-"))tags=false;
                if(tags && line.TrimStart(' ','-','[').TrimEnd(' ',']').Split(',')
                    .Any(t=>t.Trim(' ','\'','"','#').Equals(tag,StringComparison.OrdinalIgnoreCase)))return true;
            }
            return false;
        }
    }
}
