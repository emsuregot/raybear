using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    void CommandDraft(string command)
    {
        Open(false); input.Text=command; input.SelectionStart=input.TextLength; input.Focus();
    }
    static string ApiError(Exception ex)
    {
        var web=ex as WebException;
        if(web==null)return ex is OperationCanceledException?"Request cancelled":"Request failed · check the connection";
        using(var response=web.Response as HttpWebResponse)
        {
            if(response==null)return "Network unavailable · check connection";
            switch((int)response.StatusCode){
                case 400:case 401:return "Authorization failed · reconnect in Extensions";
                case 403:return "Permission denied · check app and account access";
                case 404:case 410:case 412:return "Event changed or unavailable · refresh agenda";
                case 429:return "Rate limit reached · try again later";
                default:return "Service unavailable · check before retrying";
            }
        }
    }
    bool ScheduleQuery(string q)
    {
        string[] parts=q.Split(new[]{' '},2);
        string cmd=parts[0].ToLowerInvariant();
        if(!new[]{"!today","!tomorrow","!week","!agenda","!free"}.Contains(cmd))return false;
        string term=parts.Length==1?"":parts[1].Trim();
        shown.Clear();
        if(!CalendarOn || calendarJob!=null)
        {
            shown.Add(new Entry(calendarJob!=null?"Calendar busy · manage":"Connect or enable Google Calendar",CalendarMenu));
            return true;
        }
        DateTime date=DateTime.Today;
        if(cmd=="!tomorrow") date=date.AddDays(1);
        if(cmd=="!free")
        {
            if(term.Equals("tomorrow",StringComparison.OrdinalIgnoreCase))date=date.AddDays(1);
            else if(term!="" && !term.Equals("today",StringComparison.OrdinalIgnoreCase) &&
                    (!DateTime.TryParseExact(term,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date) || date.Year<1900 || date.Year>9998))
            {
                shown.Add(new Entry("Use !free, !free tomorrow or !free YYYY-MM-DD".Replace("!",opt.Prefix),()=>input.Focus()));return true;
            }
            term="";
        }
        int days=cmd=="!week"?7:cmd=="!agenda"?90:1;
        string label=cmd=="!free"?"Free time · "+date.ToString("d MMM")+" · 09:00–21:00":
            (cmd=="!agenda"?"Agenda · next 90 days":cmd=="!week"?"Schedule · next 7 days":date.ToString("dddd d MMM"))+(term==""?"":" · "+term);
        shown.Add(new Entry(label,()=>ReadAgenda(date,days,term,cmd=="!free",label),"\uE787","Calendar"));
        return true;
    }
    async void ReadAgenda(DateTime day,int days,string term,bool free,string label)
    {
        if(!CalendarOn || calendarJob!=null)return;
        var job=calendarJob=new CancellationTokenSource();
        var pending=new List<Entry>{new Entry("Loading calendar · Enter to cancel",()=>{if(calendarJob==job)job.Cancel();},"↻")};
        Push(pending,label);
        var rows=new List<Entry>();
        try
        {
            var data=await Task.Run(()=>GoogleCalendar.List(calendar,day,day.AddDays(days),term,job.Token));
            if(IsDisposed || Disposing || source!=pending || !Visible)return;
            job.Token.ThrowIfCancellationRequested();
            if(free)
            {
                DateTime a=day.AddHours(9), b=day.AddHours(21);
                if(day==DateTime.Today && DateTime.Now>a)a=day.AddMinutes(Math.Ceiling(DateTime.Now.TimeOfDay.TotalMinutes));
                foreach(var gap in AgendaItem.Gaps(data,a,b))
                {
                    string range=gap.Item1.ToString("HH:mm")+"-"+gap.Item2.ToString("HH:mm");
                    string prefix=opt.Prefix+"todo "+day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" ";
                    rows.Add(new Entry(range+" · "+(int)(gap.Item2-gap.Item1).TotalMinutes+" min",delegate{
                        CommandDraft(prefix+"Title "+range); input.Select(prefix.Length,5);
                    },"+","Draft"));
                }
            }
            else foreach(var row in data) {
                var account=calendar;
                rows.Add(new Entry(row.Label,()=>EventMenu(account,row),"\uE787",row.recurringEventId==null?"Event":"Repeats"));
            }
            if(rows.Count==0) rows.Add(new Entry(free?"No remaining openings in this window":"No events found",GoBack,"←"));
        }
        catch(Exception ex){ rows.Clear();rows.Add(new Entry(ApiError(ex),GoBack,"←")); }
        finally { calendarJob=null; job.Dispose(); }
        if(!IsDisposed && !Disposing && source==pending)SetPage(rows,label,input.Text,0);
    }
    void EventMenu(CalendarAccount account,AgendaItem row)
    {
        if(!CalendarOn || calendar!=account)return;
        var rows=new List<Entry>{
            new Entry("Edit event",()=>EditEvent(account,row),"\uE70F"),
            new Entry("Open Google Calendar",()=>Start("https://calendar.google.com/"),"↗"),
            new Entry("Delete event",delegate {
                Push(new List<Entry>{
                    new Entry("Cancel · "+row.Label,GoBack,"←"),
                    new Entry("Confirm delete · "+row.Title,()=>ChangeEvent(account,row,null),"×","Delete")
                },"delete this occurrence?");
            },"×")
        };
        Push(rows,row.Label);
    }
    void EditEvent(CalendarAccount account,AgendaItem row)
    {
        string payload=null;bool old=stayOpen;stayOpen=true;
        try
        {
            using(var f=new BearForm("Edit Calendar event",560,330,Icon))
            {
                f.LabelAt(row.recurringEventId==null?"Edit event":"Edit this occurrence",22,12,510,35,true);
                f.LabelAt("Title",22,54,500,22);
                var title=f.Field(22,78,512,32,false);title.Text=row.summary??"";
                bool timed=row.start.date==null && row.start.dateTime!=null;
                f.LabelAt(timed?"Local start and end · YYYY-MM-DD HH:mm":"All-day event · title only",22,122,520,24);
                var a=f.Field(22,153,249,32,false);var b=f.Field(286,153,248,32,false);
                const string fmt="yyyy-MM-dd HH:mm";
                a.Text=row.start.Local().ToString(fmt,CultureInfo.InvariantCulture);
                b.Text=row.end.Local().ToString(fmt,CultureInfo.InvariantCulture);
                string initialA=a.Text,initialB=b.Text;
                a.Visible=b.Visible=timed;
                var hint=f.LabelAt("Google may notify guests when an event changes.",22,202,515,38);
                f.ButtonAt("Cancel",260,260,124,()=>f.Close());
                f.ButtonAt("Save",398,260,136,delegate {
                    string name=title.Text.Trim();
                    if(name.Length==0){hint.Text="Enter a title.";return;}
                    if(a.Text==initialA && b.Text==initialB)payload=GoogleCalendar.EditBody(name,null,null);
                    else {
                        DateTime x,y;
                        if(!DateTime.TryParseExact(a.Text,fmt,CultureInfo.InvariantCulture,DateTimeStyles.None,out x) ||
                           !DateTime.TryParseExact(b.Text,fmt,CultureInfo.InvariantCulture,DateTimeStyles.None,out y) ||
                           x>=y || x.Year<1900 || y.Year>9998 || new[]{x,y}.Any(t=>TimeZoneInfo.Local.IsInvalidTime(t)||TimeZoneInfo.Local.IsAmbiguousTime(t)))
                        {hint.Text="Check both local times and put the end after the start.";return;}
                        payload=GoogleCalendar.EditBody(name,x,y);
                    }
                    f.Close();
                },true);
                f.ShowDialog(this);
            }
        }
        finally {stayOpen=old;}
        if(payload!=null)ChangeEvent(account,row,payload);
    }
    async void ChangeEvent(CalendarAccount account,AgendaItem row,string payload)
    {
        if(!CalendarOn || account!=calendar || calendarJob!=null)return;
        var job=calendarJob=new CancellationTokenSource();
        string message;
        Open(false);Hide();
        try {
            await Task.Run(()=>GoogleCalendar.Change(account,row,payload,job.Token));
            message=payload==null?"Calendar event deleted":"Calendar event updated";
        }
        catch(Exception ex){message=ApiError(ex);}
        finally {calendarJob=null;job.Dispose();}
        if(!IsDisposed && !Disposing)Notice(message);
    }
}
