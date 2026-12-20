using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal class AgendaItem
{
    public string id { get; set; }
    public string summary { get; set; }
    public string etag { get; set; }
    public string transparency { get; set; }
    public string status { get; set; }
    public string recurringEventId { get; set; }
    public string eventType { get; set; }
    public Moment start { get; set; }
    public Moment end { get; set; }
    public Person[] attendees { get; set; }
    public class Person { public bool self {get;set;} public string responseStatus {get;set;} }
    public class Moment
    {
        public string dateTime { get; set; }
        public string date { get; set; }
        public DateTime Local()
        {
            if(dateTime==null) return DateTime.ParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture);
            return DateTimeOffset.Parse(dateTime,CultureInfo.InvariantCulture).LocalDateTime;
        }
    }
    public bool Busy { get { return status!="cancelled" && transparency!="transparent" &&
        (attendees==null || !attendees.Any(p=>p.self && p.responseStatus=="declined")); } }
    public string Title { get { return String.IsNullOrWhiteSpace(summary)?"(untitled)":summary; } }
    public string Label { get {
        var a=start.Local(); var b=end.Local();
        return a.ToString("ddd d MMM ") + (start.date!=null?"all day":a.ToString("HH:mm")+"–"+b.ToString(a.Date==b.Date?"HH:mm":"d MMM HH:mm"))+" · "+Title;
    } }
    public static List<Tuple<DateTime,DateTime>> Gaps(IEnumerable<AgendaItem> items,DateTime from,DateTime to)
    {
        var result=new List<Tuple<DateTime,DateTime>>();
        foreach(var x in items.Where(e=>e.Busy).OrderBy(e=>e.start.Local()))
        {
            var start=x.start.Local(); var end=x.end.Local();
            if(start>=to) break;
            if(start>from) result.Add(Tuple.Create(from,start));
            if(end>from) from=end;
        }
        if(from<to) result.Add(Tuple.Create(from,to));
        return result;
    }
}

internal static partial class GoogleCalendar
{
    public class Page { public AgendaItem[] items {get;set;} public string nextPageToken {get;set;} }
    internal static string Api(string url,string token,string method="GET",string body=null,string etag=null)
    {
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Method=method; req.AllowAutoRedirect=false; req.Timeout=20000; req.ReadWriteTimeout=20000;
        req.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
        if(etag!=null)req.Headers[HttpRequestHeader.IfMatch]=etag;
        if(body!=null)
        {
            req.ContentType="application/json; charset=utf-8";
            var data=Encoding.UTF8.GetBytes(body); req.ContentLength=data.Length;
            using(var stream=req.GetRequestStream())stream.Write(data,0,data.Length);
        }
        using(var r=(HttpWebResponse)req.GetResponse())
        {
            if((int)r.StatusCode>=300) throw new InvalidDataException();
            if(method=="DELETE")return "";
            using(var reader=new StreamReader(r.GetResponseStream())) return reader.ReadToEnd();
        }
    }
    static string Access(CalendarAccount a)
    {
        return Token(a,"grant_type=refresh_token&refresh_token="+Enc(a.Refresh),"access_token",Post);
    }
    static string Stamp(DateTime d) {return new DateTimeOffset(d).ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture);}
    public static List<AgendaItem> List(CalendarAccount account, DateTime from, DateTime to,string term,CancellationToken ct,Func<string,string> fetch=null)
    {
        if(fetch==null){string token=Access(account);fetch=address=>Api(address,token);}
        string url=EventsUrl+"?singleEvents=true&orderBy=startTime&showDeleted=false&maxResults=250&timeMin="+Enc(Stamp(from))+"&timeMax="+Enc(Stamp(to));
        if(term!="")url+="&q="+Enc(term);
        var json=new JavaScriptSerializer{MaxJsonLength=16777216};
        var rows=new List<AgendaItem>(); string next=null;
        do {
            ct.ThrowIfCancellationRequested();
            var page=json.Deserialize<Page>(fetch(url+(next==null?"":"&pageToken="+Enc(next))));
            if(page.items==null)throw new InvalidDataException();
            rows.AddRange(page.items.Where(x=>x.status!="cancelled" && x.start!=null && x.end!=null));
            next=page.nextPageToken;
        }while(!String.IsNullOrEmpty(next));
        return rows;
    }
    public static void Change(CalendarAccount account,AgendaItem item,string payload,CancellationToken cancel)
    {
        if(String.IsNullOrEmpty(item.id)||String.IsNullOrEmpty(item.etag))throw new InvalidDataException();
        string access=Access(account);
        cancel.ThrowIfCancellationRequested();
        Api(EventsUrl+"/"+Enc(item.id),access,payload==null?"DELETE":"PATCH",payload,item.etag);
    }
    public static string EditBody(string title, DateTime? a, DateTime? b)
    {
        var json=new JavaScriptSerializer();
        if(!a.HasValue)return json.Serialize(new{summary=title});
        return json.Serialize(new{summary=title,start=new{dateTime=Stamp(a.Value)},end=new{dateTime=Stamp(b.Value)}});
    }
}
