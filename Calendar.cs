using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Web;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Threading;

internal class CalendarEvent
{
    public string Title;
    public DateTimeOffset Start, End;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static bool Matches(string query) { return Regex.IsMatch(query, @"^!todo(?:\s|$)", RegexOptions.IgnoreCase); }
    public static CalendarEvent Parse(string query, DateTime today, TimeZoneInfo zone)
    {
        var m = Regex.Match(query, @"^!todo\s+(?:(today|tomorrow|[0-9]{4}-[0-9]{2}-[0-9]{2})\s+)?(.+?)\s+([0-9]{1,2})(?::([0-9]{2}))?\s*[-–]\s*([0-9]{1,2})(?::([0-9]{2}))?$", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        string day = m.Groups[1].Value.ToLowerInvariant(), title = m.Groups[2].Value.Trim();
        if (title.Length == 0 || title.Length > 512 || Regex.IsMatch(title,@"^(today|tomorrow|[0-9]{4}-[0-9]{2}-[0-9]{2})$", RegexOptions.IgnoreCase)) return null;
        DateTime date = DateTime.SpecifyKind(today.Date, DateTimeKind.Unspecified);
        if (day == "tomorrow") date = date.AddDays(1);
        else if (day != "" && day != "today" && !DateTime.TryParseExact(day,"yyyy-MM-dd",Inv,DateTimeStyles.None,out date)) return null;
        if (date.Year < 1900 || date.Year > 9998) return null;
        int a = int.Parse(m.Groups[3].Value), b = int.Parse("0"+m.Groups[4].Value);
        int c = int.Parse(m.Groups[5].Value), d = int.Parse("0"+m.Groups[6].Value);
        if (a>23 || b>59 || c>24 || d>59 || (c==24 && d!=0) || a*60+b>=c*60+d) return null;
        DateTime start = date.AddMinutes(a*60+b), end = date.AddMinutes(c*60+d);
        if (zone.IsInvalidTime(start) || zone.IsInvalidTime(end) || zone.IsAmbiguousTime(start) || zone.IsAmbiguousTime(end)) return null;
        return new CalendarEvent { Title=title, Start=new DateTimeOffset(start,zone.GetUtcOffset(start)), End=new DateTimeOffset(end,zone.GetUtcOffset(end)) };
    }
    public string When { get { return Start.ToString("ddd d MMM yyyy  HH:mm",Inv)+"–"+End.ToString(End.Date==Start.Date?"HH:mm":"HH:mm (+1d)",Inv); } }
    public string Body(string id)
    {
        return new JavaScriptSerializer().Serialize(new {
            id=id, summary=Title,
            start=new { dateTime=Start.ToString("yyyy-MM-dd'T'HH:mm:sszzz",Inv) },
            end=new { dateTime=End.ToString("yyyy-MM-dd'T'HH:mm:sszzz",Inv) }
        });
    }
}

internal sealed class CalendarAttempt
{
    string last, id;
    DateTime when;
    public string IdFor(CalendarEvent item, DateTime now)
    {
        var key=item.Body("");
        if(key!=last || now-when>TimeSpan.FromMinutes(2)) id=Guid.NewGuid().ToString("N");
        last=key; when=now;
        return id;
    }
}

internal sealed class CalendarAccount
{
    public string ClientId, Secret, Refresh;
    public bool Enabled;
    public static CalendarAccount Client(string json)
    {
        var data = new JavaScriptSerializer().Deserialize<Dictionary<string,Dictionary<string,object>>>(json);
        var desktop = data["installed"];
        string id = (string)desktop["client_id"], secret = (string)desktop["client_secret"];
        if (!Regex.IsMatch(id, @"^[a-zA-Z0-9_-]+\.apps\.googleusercontent\.com$") || String.IsNullOrWhiteSpace(secret))
            throw new FormatException();
        return new CalendarAccount {ClientId=id, Secret=secret};
    }
    public static CalendarAccount Load(string file)
    {
        if (!File.Exists(file)) return null;
        var plain=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<CalendarAccount>(Encoding.UTF8.GetString(plain));
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var plain=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
        string temp=file+".tmp";
        File.WriteAllBytes(temp,ProtectedData.Protect(plain,null,DataProtectionScope.CurrentUser));
        if(File.Exists(file)) File.Replace(temp,file,null); else File.Move(temp,file);
    }
}

internal static partial class GoogleCalendar
{
    const string TokenUrl="https://oauth2.googleapis.com/token";
    const string EventsUrl="https://www.googleapis.com/calendar/v3/calendars/primary/events";
    const string Scope="https://www.googleapis.com/auth/calendar.events.owned";
    static string Base64(byte[] data) { return Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_'); }
    static string Nonce()
    {
        byte[] bytes=new byte[32];
        using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        return Base64(bytes);
    }
    static string Enc(string s) { return Uri.EscapeDataString(s); }
    internal static string Post(string url,string body,string bearer)
    {
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Method="POST"; req.AllowAutoRedirect=false; req.Timeout=20000; req.ReadWriteTimeout=20000;
        req.ContentType=bearer==null?"application/x-www-form-urlencoded":"application/json; charset=utf-8";
        if(bearer!=null) req.Headers[HttpRequestHeader.Authorization]="Bearer "+bearer;
        byte[] data=Encoding.UTF8.GetBytes(body);
        req.ContentLength=data.Length;
        using(var output=req.GetRequestStream()) output.Write(data,0,data.Length);
        using(var response=(HttpWebResponse)req.GetResponse())
        {
            if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300) throw new InvalidDataException();
            using(var reader=new StreamReader(response.GetResponseStream())) return reader.ReadToEnd();
        }
    }
    static string Token(CalendarAccount account,string grant,string key,Func<string,string,string,string> post)
    {
        var result=post(TokenUrl,"client_id="+Enc(account.ClientId)+"&client_secret="+Enc(account.Secret)+"&"+grant,null);
        var response=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(result);
        if(!response.ContainsKey(key) || String.IsNullOrWhiteSpace(response[key] as string)) throw new InvalidDataException();
        return (string)response[key];
    }
    public static string Callback(string request,string state)
    {
        if (request==null || !request.StartsWith("GET /?") || request.Length>8192) return null;
        string[] parts=request.Split(' ');
        if(parts.Length!=3) return null;
        var q=HttpUtility.ParseQueryString(parts[1].Substring(2));
        if(q["state"]!=state) return null;
        return q["code"] ?? "";
    }
    public static void Connect(CalendarAccount account,CancellationToken cancel)
    {
        account.Refresh=Authorize(account.ClientId,false,cancel,grant=>Token(account,grant,"refresh_token",Post));
        account.Enabled=true;
    }
    internal static string Authorize(string clientId,bool music,CancellationToken cancel,Func<string,string> exchange,bool playback=false)
    {
        string verifier=Nonce(),state=Nonce(),challenge;
        using(var hash=SHA256.Create()) challenge=Base64(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.ExclusiveAddressUse=true;
        listener.Start();
        string redirect="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/";
        string code=null;
        try
        {
            string url=(music?"https://accounts.spotify.com/authorize":"https://accounts.google.com/o/oauth2/v2/auth")+"?response_type=code&client_id="+Enc(clientId)
                +"&redirect_uri="+Enc(redirect)+(music?(playback?"&scope=user-modify-playback-state":""):"&scope="+Enc(Scope)+"&access_type=offline&prompt=consent")+"&state="+state
                +"&code_challenge_method=S256&code_challenge="+challenge;
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            var clock=Stopwatch.StartNew();
            while(code==null)
            {
                cancel.ThrowIfCancellationRequested();
                if(clock.Elapsed.TotalSeconds>180) throw new TimeoutException();
                if(!listener.Pending()){Thread.Sleep(100);continue;}
                using(var client=listener.AcceptTcpClient())
                try
                {
                    client.ReceiveTimeout=1500; client.SendTimeout=1500;
                    var stream=client.GetStream();
                    var buffer=new byte[16384]; int count=0;
                    while(count<buffer.Length && clock.Elapsed.TotalSeconds<180)
                    {
                        cancel.ThrowIfCancellationRequested();
                        int n=stream.Read(buffer,count,buffer.Length-count);
                        if(n==0) break;
                        count+=n;
                        if(Encoding.ASCII.GetString(buffer,0,count).Contains("\r\n\r\n")) break;
                    }
                    code=Callback(Encoding.ASCII.GetString(buffer,0,count).Split('\r')[0],state);
                    string msg=code==null?"Invalid callback.":"Return to Raybear to check the sign-in result. You can close this tab.";
                    var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: no-store\r\nContent-Type: text/plain\r\nConnection: close\r\nContent-Length: "+msg.Length+"\r\n\r\n"+msg);
                    stream.Write(bytes,0,bytes.Length);
                }
                catch(IOException) { }
            }
        }
        finally {listener.Stop();}
        cancel.ThrowIfCancellationRequested();
        if(code=="") throw new OperationCanceledException();
        return exchange("grant_type=authorization_code&code="+Enc(code)+"&redirect_uri="+Enc(redirect)+"&code_verifier="+verifier);
    }
    public static void Insert(CalendarAccount account,CalendarEvent item,string id,CancellationToken cancel, Func<string,string,string,string> post=null)
    {
        if(post==null)post=Post;
        cancel.ThrowIfCancellationRequested();
        string token=Token(account,"grant_type=refresh_token&refresh_token="+Enc(account.Refresh),"access_token",post);
        cancel.ThrowIfCancellationRequested();
        var result=post(EventsUrl,item.Body(id),token);
        var response=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(result);
        if((string)response["id"]!=id) throw new InvalidDataException();
    }
}
