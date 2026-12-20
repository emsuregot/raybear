using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public partial class Options
{
    public bool QuicklinksEnabled=false, AutoUpdates=false;
    public List<Quicklink> Quicklinks=new List<Quicklink>();
    public static bool ReservedLink(string name)
    {
        return verbs.Contains(name) || new[]{"add","quicklinks","settings","keybinds","updates"}.Contains(name,StringComparer.OrdinalIgnoreCase);
    }
}
public sealed class Quicklink
{
    public string Name="", Url="", Search="", Icon="↗";
    [System.Web.Script.Serialization.ScriptIgnore]
    public string Id {get{return "quicklink/"+Name.ToLowerInvariant();}}
    public static string Address(string raw,string term)
    {
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>4096||raw.Any(c=>Char.IsControl(c)||c=='\\'||c=='"'))return null;
        string value=raw.Trim();
        if(term!=null){
            if(!value.Contains("{query}")||term.Length>4000)return null;
            int pos=value.IndexOf("{query}",StringComparison.Ordinal);
            int sep=value.IndexOf("://",StringComparison.Ordinal);
            int boundary=value.IndexOfAny(new[]{'/','?','#'},sep+3);
            if(sep<0||boundary<0||pos<boundary)return null;
            value=value.Replace("{query}",Uri.EscapeDataString(term));
        }
        if(value.Contains("{")||value.Contains("}"))return null;
        Uri uri;
        if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http")||
           uri.Host==""||uri.UserInfo!="")return null;
        return uri.AbsoluteUri;
    }
    public string Error(){
        if(Name==null||!Regex.IsMatch(Name,@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,39}\z"))return "Use letters, numbers, hyphens or underscores.";
        if(Options.ReservedLink(Name))return "This command is reserved. Choose another name.";
        if(Address(Url,null)==null)return "Enter a full https:// or http:// website URL.";
        if(!String.IsNullOrEmpty(Search)&&Address(Search,"test")==null)return "Use a search URL with {query} after the domain.";
        if(String.IsNullOrWhiteSpace(Icon)||Icon.Length>12||Icon.Any(Char.IsControl))return "Use a short symbol or emoji.";
        return null;
    }
    public static Quicklink From(string name,string url){
        var link=new Quicklink{Name=name,Url=url};
        if(url.Contains("{query}")&&Address(url,"test")!=null){
            link.Search=url;
            link.Url=new Uri(Address(url,"test")).GetLeftPart(UriPartial.Authority)+"/";
        }
        return link;
    }
}
