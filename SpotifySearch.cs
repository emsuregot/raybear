using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class SpotifyAccess
{
    public bool canPlay {get;set;}
    public string client { get; set; }
    public string refresh { get; set; }
    public class Match
    {
        public string name { get; set; }
        public string id { get; set; }
        public string type { get; set; }
        public Match[] artists { get; set; }
        public Match owner { get; set; }
        public string display_name {get;set;}
        public string Label { get { return name + (artists!=null?" · "+String.Join(", ",artists.Select(x=>x.name)):
            owner!=null?" · "+owner.display_name:""); } }
    }
    public class Page { public Match[] items {get;set;} }
    public static List<Match> Decode(string text,string kind)
    {
        var data=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Dictionary<string,Page>>(text);
        return data[kind+"s"].items.Where(x=>x!=null && x.type==kind && !String.IsNullOrEmpty(x.name)
            && Regex.IsMatch(x.id??"","^[a-zA-Z0-9]+$")).ToList();
    }
    public static SpotifyAccess Load(string path)
    {
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<SpotifyAccess>(Encoding.UTF8.GetString(bytes));
    }
    string Exchange(string grant,string path)
    {
        string raw=GoogleCalendar.Post("https://accounts.spotify.com/api/token","client_id="+Uri.EscapeDataString(client)+"&"+grant,null);
        var response=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(raw);
        if(response.ContainsKey("refresh_token"))
        {
            refresh=(string)response["refresh_token"];
            if(String.IsNullOrEmpty(refresh))throw new InvalidDataException();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
            File.WriteAllBytes(path+".tmp",ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
        }
        if(String.IsNullOrEmpty(refresh)) throw new InvalidDataException();
        return (string)response["access_token"];
    }
    public void Connect(string path,CancellationToken ct)
    {
        GoogleCalendar.Authorize(client,true,ct,grant=>Exchange(grant,path),canPlay);
    }
    internal static string TrackBody(string id)
    {
        if(!Regex.IsMatch(id??"",@"\A[a-zA-Z0-9]{22}\z"))throw new InvalidDataException();
        return new JavaScriptSerializer().Serialize(new {uris=new[]{"spotify:track:"+id}});
    }
    internal static bool PlayTrack(string id,string term,CancellationToken ct,Func<string,List<Match>> search,Action<string> send)
    {
        ct.ThrowIfCancellationRequested();
        if(id==null){
            var first=search(term).FirstOrDefault();
            if(first==null)return false;
            id=first.id;
        }
        ct.ThrowIfCancellationRequested();
        send(TrackBody(id));
        return true;
    }
    public bool Play(string path,string term,string id,CancellationToken ct)
    {
        if(!canPlay)throw new UnauthorizedAccessException();
        ct.ThrowIfCancellationRequested();
        string access=Exchange("grant_type=refresh_token&refresh_token="+Uri.EscapeDataString(refresh),path);
        return PlayTrack(id,term,ct,q=>Lookup(access,"track",q),
            body=>GoogleCalendar.Api("https://api.spotify.com/v1/me/player/play",access,"PUT",body));
    }
    public List<Match> Search(string path,string kind,string term,CancellationToken ct)
    {
        string access=Exchange("grant_type=refresh_token&refresh_token="+Uri.EscapeDataString(refresh),path);
        ct.ThrowIfCancellationRequested();
        return Lookup(access,kind,term);
    }
    static List<Match> Lookup(string access,string kind,string term)
    {
        string url="https://api.spotify.com/v1/search?limit=10&type="+kind+"&q="+Uri.EscapeDataString(term);
        return Decode(GoogleCalendar.Api(url,access),kind);
    }
}

internal static class PlaybackRule
{
    public static bool Confirmed(string before, string previous, string current)
    {
        return !String.IsNullOrWhiteSpace(current) && current!=before && previous==current;
    }
    public static bool IsSpotify(string source)
    {
        return !String.IsNullOrEmpty(source) && source.IndexOf("Spotify",StringComparison.OrdinalIgnoreCase)>=0;
    }
    public static string Line(string input)
    {
        return (input??"").Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim();
    }
}
