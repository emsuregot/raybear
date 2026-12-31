using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal static class Vault
{
    public static string Create(string dir,string title,string body,string header="")
    {
        title=title.Trim();
        if(title.EndsWith(".md",StringComparison.OrdinalIgnoreCase))title=title.Substring(0,title.Length-3);
        if(title.Length==0 || title.Length>160 || title.StartsWith(".") || title.EndsWith(".") || title.EndsWith(" ") ||
           Regex.IsMatch(title,@"[<>:""/\\|?*\x00-\x1F]|^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)",RegexOptions.IgnoreCase))
            throw new ArgumentException("Use a simple note title without paths or special characters");
        string path=Path.Combine(dir,title+".md");
        if(File.Exists(path))throw new IOException("Note already exists · choose another title");
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
        using(var writer=new StreamWriter(file,new UTF8Encoding(false)))
        {
            if(header.Length>0)writer.WriteLine(header);
            writer.WriteLine("# "+title);
            if(body.Length>0){writer.WriteLine();writer.WriteLine(body);}
        }
        return path;
    }
    public static List<string> Find(string dir,string query)
    {
        var pending=new Stack<string>();pending.Push(dir);
        var list=new List<string>();
        while(pending.Count>0 && list.Count<500)
        {
            var folder=pending.Pop();
            try {
                foreach(string f in Directory.EnumerateFileSystemEntries(folder))
                {
                    if(Path.GetFileName(f).StartsWith("."))continue;
                    var attr=File.GetAttributes(f);
                    if((attr & FileAttributes.ReparsePoint)!=0)continue;
                    if((attr & FileAttributes.Directory)!=0) pending.Push(f);
                    else if(f.EndsWith(".md",StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileNameWithoutExtension(f).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
                    {
                        list.Add(f);if(list.Count>=500)break;
                    }
                }
            }
            catch(UnauthorizedAccessException){if(folder==dir)throw;}
            catch(IOException){if(folder==dir)throw;}
        }
        return list.OrderBy(Path.GetFileName).ToList();
    }
}
