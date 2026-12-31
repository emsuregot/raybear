using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public partial class Options
{
    // Keys are canonical commands. Values never contain the user's prefix.
    public Dictionary<string,string> CommandAliases = new Dictionary<string,string>();
    public static IEnumerable<string> Names(string value)
    {
        return (value??"").Split(',').Select(x=>x.Trim()).Where(x=>x.Length>0);
    }
    public bool IsRoute(string key)
    {
        if(String.IsNullOrEmpty(key))return false;
        if(key[0]==':')return key==":spotify" || key==":ai" || key==":dict" || Links.ContainsKey(key);
        return key[0]=='!' && (verbs.Contains(key.Substring(1)) ||
            key=="!pomo" || key=="!play" || key=="!focus" || key=="!caffeine");
    }
    public string AliasText(string id,bool route)
    {
        string value;
        return (route?CommandAliases:Aliases).TryGetValue(id,out value)?value??"":"";
    }
    public string RouteFor(string name)
    {
        foreach(var p in CommandAliases)
            if(Names(p.Value).Contains(name,StringComparer.OrdinalIgnoreCase))return p.Key;
        return null;
    }
    public string ExpandAlias(string query)
    {
        if(CommandAliases.Count==0 || !query.StartsWith(Prefix,StringComparison.Ordinal))return query;
        var parts=query.Substring(Prefix.Length).Split(new[]{' ','\t'},2);
        string id=RouteFor(parts[0]);
        if(!IsRoute(id) || IsRoute("!"+parts[0]))return query;
        return Display(id)+(parts.Length==2?" "+parts[1]:"");
    }
    public string UpdateAliases(string id,bool route,string text,IEnumerable<Entry> catalog)
    {
        var map=route?CommandAliases:Aliases;
        var names=Names(text).ToList();
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string name in names){
            string key=route?name:Search.Clean(name).Trim();
            if(name.Length>64 || key.Length==0 || name.Any(Char.IsControl))
                return "Use a name between 1 and 64 characters.";
            if(!used.Add(key))return "Repeated alias   "+name;
            if(route){
                if(!Regex.IsMatch(name,@"^[\p{L}\p{N}_-]+$"))
                    return "Use letters, numbers, - or _ without the prefix.";
                if(ReservedLink(name) || IsRoute("!"+name) || (Prefix==":" && IsRoute(":"+name)) ||
                    Quicklinks.Any(x=>String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))
                    return "Command or quicklink already exists   "+Prefix+name;
            }else if(name.StartsWith(Prefix,StringComparison.Ordinal) || name.StartsWith(":") ||
                new[]{"keybinds","settings","aliases","extensions","spotify"}.Contains(key,StringComparer.OrdinalIgnoreCase) ||
                catalog.Any(e=>e.Id!=id && Search.Clean(e.Name).Trim()==key))
                return "Choose a name that does not match another app or command.";
            foreach(var p in map)
                if(p.Key!=id && Names(p.Value).Any(x=>String.Equals(route?x:Search.Clean(x).Trim(),key,StringComparison.OrdinalIgnoreCase)))
                    return "Alias already used   "+name;
        }
        if(names.Count==0)map.Remove(id);
        else map[id]=String.Join(", ",names);
        return null;
    }
}
