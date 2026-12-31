using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    readonly string calendarFile=Path.Combine(home,"extensions","google-calendar.dat");
    CalendarAccount calendar;
    CancellationTokenSource calendarJob;
    CalendarAttempt eventAttempt=new CalendarAttempt();
    const string ExtensionsPage="extensions";
    const string CalendarPage="extensions / Google Calendar";

    void LoadExtensions()
    {
        try {calendar=CalendarAccount.Load(calendarFile);}
        catch(Exception) {Startup.Trace("Calendar settings unreadable. Reconnect or remove the extension.");}
        Add("raybear:extensions","\uE74C",Extensions,"Google Calendar todo manage extensions");
    }
    bool CalendarOn {get {return opt.ExtensionsEnabled && calendar!=null && calendar.Enabled;}}
    string CalendarStatus
    {
        get {return calendarJob!=null?"Working":calendar==null?"Available":CalendarOn?"On":"Off";}
    }
    void Extensions() {Push(ExtensionRows(),ExtensionsPage);}
    List<Entry> ExtensionRows()
    {
        return new List<Entry> {
            new Entry("All extensions · "+(opt.ExtensionsEnabled?"on":"off"),delegate {
                if(calendarJob!=null || musicBusy){Notice("Wait for the current extension request");return;}
                opt.ExtensionsEnabled=!opt.ExtensionsEnabled;
                if(!Save(config,opt)) opt.ExtensionsEnabled=!opt.ExtensionsEnabled;
                if(!opt.ExtensionsEnabled) StopPlayingBar();
                BindKeys();SetPage(ExtensionRows(),ExtensionsPage,"",0);
            },"\uE713"),
            new Entry("Obsidian",VaultMenu,Bridge.Logo,VaultOn?"On":String.IsNullOrEmpty(opt.ObsidianVault)?"Set up":"Off","notes markdown daily"),
            new Entry("Spotify",MusicMenu,"♫",MusicOn?"On":"Off","albums songs playlists"),
            new Entry("Google Calendar",CalendarMenu,"\uE787",CalendarStatus,"events todo")
        };
    }
    void CalendarMenu() {Push(CalendarRows(),CalendarPage);}
    List<Entry> CalendarRows()
    {
        var rows=new List<Entry>();
        if(calendarJob!=null)
        {
            rows.Add(new Entry("Cancel current request",delegate {if(calendarJob!=null)calendarJob.Cancel();},"×"));
            return rows;
        }
        if(!opt.ExtensionsEnabled)
            rows.Add(new Entry("Enable all extensions",delegate {
                opt.ExtensionsEnabled=true;
                if(!Save(config,opt)) opt.ExtensionsEnabled=false;
                SetPage(CalendarRows(),CalendarPage,"",0);
            },"\uE713"));
        else if(calendar!=null)
        {
            rows.Add(new Entry(calendar.Enabled?"Disable Google Calendar":"Enable Google Calendar",delegate {
                calendar.Enabled=!calendar.Enabled;
                try {calendar.Save(calendarFile);} catch {calendar.Enabled=!calendar.Enabled; throw;}
                if(opt.Sounds)NotificationSound.Toggle(calendar.Enabled);
                SetPage(CalendarRows(),CalendarPage,"",0);
            },"\uE713"));
            if(calendar.Enabled) rows.Add(new Entry("New event · "+opt.Prefix+"todo title 9-13",delegate {
                Open(false); input.Text=opt.Display("!todo "); input.SelectionStart=input.TextLength;
            },"\uE787"));
        }
        if(opt.ExtensionsEnabled)
            rows.Add(new Entry(calendar==null?"Connect · choose Google Desktop JSON":"Reconnect · choose Google Desktop JSON",ConnectCalendar,"\uE8B5"));
        if(CalendarOn) foreach(string name in new[]{"!today","!tomorrow","!week","!agenda","!free"})
        {
            string cmd=opt.Display(name);
            rows.Add(new Entry(cmd,()=>CommandDraft(cmd),"\uE787","Calendar"));
        }
        rows.Add(new Entry("Open Google Calendar",()=>Start("https://calendar.google.com/"),"↗"));
        rows.Add(new Entry("Setup · Google Cloud clients",()=>Start("https://console.cloud.google.com/auth/clients"),"↗"));
        if(File.Exists(calendarFile))
        {
            rows.Add(new Entry("Google account permissions",()=>Start("https://myaccount.google.com/connections"),"↗"));
            rows.Add(new Entry("Remove Google Calendar from Raybear",delegate {
                Push(new List<Entry>{
                    new Entry("Cancel",GoBack,"←"),
                    new Entry("Delete local connection · keep events",delegate {
                        if(calendarJob!=null)return;
                        File.Delete(calendarFile+".tmp");
                        File.Delete(calendarFile);
                        calendar=null; eventAttempt=new CalendarAttempt();
                        Open(false); Extensions(); Notice("Local connection removed");
                    },"×")
                },"remove Google Calendar?");},"×"));
        }
        return rows;
    }
    void ConnectCalendar()
    {
        if(calendarJob!=null || !opt.ExtensionsEnabled)return;
        var old=stayOpen;
        CalendarAccount client;
        try
        {
            stayOpen=true;
            using(var dlg=new OpenFileDialog{Filter="Google Desktop OAuth client (*.json)|*.json",RestoreDirectory=true})
            {
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                if(new FileInfo(dlg.FileName).Length>65536)throw new FormatException();
                client=CalendarAccount.Client(File.ReadAllText(dlg.FileName));
            }
        }
        catch(Exception){Notice("Choose a Desktop app OAuth client JSON file");return;}
        finally {stayOpen=old;}
        CalendarRun(client,null);
    }
    bool CalendarQuery(string query)
    {
        if(!CalendarEvent.Matches(query))return false;
        shown.Clear();
        if(!CalendarOn || calendarJob!=null)
        {
            shown.Add(new Entry(calendarJob!=null?"Calendar busy · manage request":"Google Calendar · "+(calendar==null?"Connect":"Enable"),CalendarMenu,"\uE787","Extension"));
            return true;
        }
        var item=CalendarEvent.Parse(query,DateTime.Today,TimeZoneInfo.Local);
        if(item==null)
            shown.Add(new Entry("Use "+opt.Prefix+"todo title 9-13 or "+opt.Prefix+"todo tomorrow title 14:30-16",()=>input.Focus(),"\uE787","24-hour"));
        else
            shown.Add(new Entry(item.When+" · "+item.Title,delegate {CalendarRun(calendar,item);},"\uE787","Create"));
        return true;
    }
    async void CalendarRun(CalendarAccount client,CalendarEvent item)
    {
        if(calendarJob!=null || !opt.ExtensionsEnabled || (item!=null && (!CalendarOn || client!=calendar)))return;
        string id=item==null?null:eventAttempt.IdFor(item,DateTime.UtcNow);
        var job=calendarJob=new CancellationTokenSource();
        string message;
        try
        {
            if(item==null) Hide();
            else {input.Clear();Hide();}
            await Task.Run(delegate {
                if(item==null)GoogleCalendar.Connect(client,job.Token);
                else GoogleCalendar.Insert(client,item,id,job.Token);
            });
            if(IsDisposed || Disposing)return;
            if(item==null)
            {
                job.Token.ThrowIfCancellationRequested();
                client.Save(calendarFile); calendar=client; eventAttempt=new CalendarAttempt();
                message="Calendar connected · try "+opt.Prefix+"todo Study 9-13";
            }
            else message="Event added · "+item.When;
        }
        catch(OperationCanceledException) {message="Calendar request cancelled";}
        catch(TimeoutException) {message="Sign-in timed out · connect again";}
        catch(WebException ex)
        {
            using(var r=ex.Response as HttpWebResponse)
            {
                int statusCode=r==null?0:(int)r.StatusCode;
                message=statusCode==409?"Event already exists · check Calendar":
                    statusCode==403?"Access denied · check Calendar API and permissions":
                    statusCode==401 || statusCode==400?"Calendar authorization failed · reconnect":
                    "Calendar unavailable · check your calendar before retrying";
            }
        }
        catch(Exception){message="Calendar request failed · check setup and calendar";}
        finally {calendarJob=null;job.Dispose();}
        if(IsDisposed || Disposing)return;
        if(Visible && page==CalendarPage)SetPage(CalendarRows(),CalendarPage,"",0);
        else if(Visible && page==ExtensionsPage)SetPage(ExtensionRows(),ExtensionsPage,"",0);
        else if(Visible && source==root)Filter();
        Notice(message);
    }
}
