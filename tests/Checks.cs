using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Web.Script.Serialization;
class Checks
{
    static int count;
    static void Check(bool value, string name)
    {
        if (!value)
            throw new Exception(name);
        Console.WriteLine("PASS " + name);
        count++;
    }
    static void BackgroundChecks()
    {
        Check(!Options.Fresh().SpotifyBackground,"background playback opt in");
        var js=new JavaScriptSerializer();
        Check(!js.Deserialize<SpotifyAccess>("{\"client\":\"old\"}").canPlay,"legacy Spotify connection needs permission");
        Check(js.Deserialize<Options>(js.Serialize(new Options{SpotifyBackground=true})).SpotifyBackground,"persist playback switch");
        string first="4iV5W9uYEdYUVa79Axb7Rh",second="1Je1IMUlBXcx1Fz0WE7oPT";
        var ct=System.Threading.CancellationToken.None;
        var sent=new List<string>();
        var matches=new List<SpotifyAccess.Match>{new SpotifyAccess.Match{id=first},new SpotifyAccess.Match{id=second}};
        Check(SpotifyAccess.PlayTrack(null,"test",ct,q=>q=="test"?matches:null,sent.Add) &&
              sent.Single()=="{\"uris\":[\"spotify:track:"+first+"\"]}","one request for top match");
        Check(SpotifyAccess.PlayTrack(second,"",ct,q=>{throw new Exception();},sent.Add) &&
              sent.Count==2 && sent.Last().Contains(second),"selected track skips search");
        Check(!SpotifyAccess.PlayTrack(null,"",ct,q=>new List<SpotifyAccess.Match>(),sent.Add) && sent.Count==2,"no playback for no hits");
        try{SpotifyAccess.PlayTrack("bad",null,ct,null,sent.Add);throw new Exception();}catch(System.IO.InvalidDataException){}
        Check(sent.Count==2,"invalid track rejected");
        var cancel=new System.Threading.CancellationTokenSource();
        try{SpotifyAccess.PlayTrack(null,"test",cancel.Token,q=>{cancel.Cancel();return matches;},sent.Add);throw new Exception();}catch(OperationCanceledException){}
        cancel.Dispose();
        Check(sent.Count==2,"cancel before playback");
    }
    public sealed class FakeCollection
    {
        public int Kind=-1;
        public dynamic Item=new System.Dynamic.ExpandoObject();
        public dynamic Create(int kind){Kind=kind;return Item;}
    }
    static void SignInTests()
    {
        dynamic task=new System.Dynamic.ExpandoObject();
        task.RegistrationInfo=new System.Dynamic.ExpandoObject();
        task.Principal=new System.Dynamic.ExpandoObject();
        task.Settings=new System.Dynamic.ExpandoObject();
        task.Triggers=new FakeCollection();task.Actions=new FakeCollection();
        var exe=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"My Launcher","raybear.exe");
        SignIn.Configure(task,"sampleuser",exe);
        Check(task.Triggers.Kind==9 && task.Triggers.Item.Delay=="PT0S" && task.Triggers.Item.Enabled,"immediate logon trigger");
        Check(task.Triggers.Item.UserId=="sampleuser" && task.Principal.UserId=="sampleuser" &&
              task.Principal.RunLevel==0 && task.Principal.LogonType==3,"interactive user only");
        Check(!task.Settings.DisallowStartIfOnBatteries && !task.Settings.StopIfGoingOnBatteries,"battery startup");
        Check(!task.Settings.RunOnlyIfIdle && !task.Settings.RunOnlyIfNetworkAvailable,"no network or idle dependency");
        Check(task.Settings.ExecutionTimeLimit=="PT0S" && task.Settings.MultipleInstances==2,"no runtime cutoff or duplicate");
        Check(task.Actions.Kind==0 && task.Actions.Item.Path==exe && task.Actions.Item.Arguments=="--hidden" &&
              task.Actions.Item.WorkingDirectory==System.IO.Path.GetDirectoryName(exe),"hidden sign-in path with spaces");
    }
    static void PolishChecks()
    {
        using(var art=new PanelArt("DejaVu Sans Mono",2)){
            int reads=0;
            art.IconLoader=path=>{reads++;return new Bitmap(40,40);};
            for(int i=0;i<80;i++)art.CachedIcon("app"+i);
            Check(art.CachedIcons==64 && reads==80,"bounded icon cache");
            var retained=art.CachedIcon("app16");
            art.TrimIcons(16);
            Check(art.CachedIcons==16 && art.CachedIcon("app16")==retained && reads==80,"hidden cache keeps recent hit");
            art.CachedIcon("app17");
            Check(reads==81,"evicted icon reloads");
            art.TrimIcons(0);
            Check(art.CachedIcons==0,"release icon cache");
        }
        double half=BarLayout.FocusBlend(8);
        Check(Math.Abs(1-(1-half)*(1-half)-BarLayout.FocusBlend(16))<1e-8,"focus animation frame independence");
        Check(BarLayout.FocusBlend(-1)==0 && BarLayout.FocusBlend(1200)<=1,"focus blend bounded");
        Entry a=new Entry("Alpha 2",null),b=new Entry("Alpha 1",null),c=new Entry("Alpha",null);
        var list=new[]{a,b,c};
        var cfg=Options.Fresh();
        var stats=new Dictionary<string,Hit>();
        Check(Search.Rank(list,"alpha",stats,cfg).SequenceEqual(new[]{c,a,b}),"stable equal score order");
        a.Tags="unique term";
        Check(Search.Rank(list,"unique",stats,cfg).Single()==a,"normalized tag search");
        a.Tags="other";
        Check(Search.Rank(list,"unique",stats,cfg).Count==0,"changed tags invalidate cache");
        cfg.Aliases[b.Id]="test-alias";
        Check(Search.Rank(list,"test alias",stats,cfg).Single()==b,"multiword alias");
        Check(Catalog.MatchesRunning("visual studio code","code","README") &&
              Catalog.MatchesRunning("notes","xyz","Example — Notes"),"background app matching");
        Check(Catalog.SameApp("Spotify Music","Spotify","Track"),"Spotify app normalization");
    }
    static void SmartChecks()
    {
        var o=Options.Fresh();
        Check(!o.IndexOn() && !o.Ranking && !o.HourRanking && !o.InlinePreview,"private search defaults");
        Check(BarLayout.ClickStrength(0)==0 && BarLayout.ClickStrength(45)==1 && BarLayout.ClickStrength(210)==0,"bar press endpoints");
        Check(BarLayout.ClickStrength(22)>BarLayout.ClickStrength(10) && BarLayout.ClickStrength(100)>BarLayout.ClickStrength(180),"bar press easing");
        var h=new Hit();
        h.Record(DateTime.UtcNow.Ticks,23,false,true);
        Check(h.Weight==0 && h.Context(0)==.3 && h.Context(23)==1 && h.Context(12)==0,"hour rollover");
        h.Record(DateTime.UtcNow.Ticks,1,true,false);
        Check(h.Weight==1 && h.Context(1)==0,"independent learning");
        var app=new Entry("Beta",delegate{},"","Application");
        var apps=new List<Entry>{new Entry("Alpha",delegate{},"","Application"),app};
        var log=new Dictionary<string,Hit>{{app.Id,h}};
        o.Ranking=true;
        Check(Search.Rank(apps,"",log,o).First()==app,"adaptive app order");
        o.Ranking=false;o.HourRanking=true;h.Record(DateTime.UtcNow.Ticks,DateTime.Now.Hour,false,true);
        Check(Search.Rank(apps,"",log,o).First()==app,"hourly app order");
        o.Pins.AddRange(new[]{"a","a",null});o.NormalizeSearch();
        Check(o.Pins.SequenceEqual(new[]{"a"}),"unique pins");
        var token=System.Threading.CancellationToken.None;
        var dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString());
        try{
            var sub=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir,"notes")).FullName;
            System.IO.File.WriteAllText(System.IO.Path.Combine(sub,"alpha.md"),"Hello\nRiver");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"beta.txt"),"river");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"fake.png"),"river");
            o.SearchFolders.Add(dir);o.IndexFiles=true;
            var idx=SearchIndex.Build(o,token);
            Check(idx.Find("notes","folder",token).Count==1 && idx.Find("alpha","file",token).Count==1,"nested files and folders");
            Check(idx.Find("river","in",token).Count==0,"content switch off");
            o.IndexText=true;o.IndexFiles=false;idx=SearchIndex.Build(o,token);
            Check(idx.Find("alpha","",token).Count==0 && idx.Find("RIVER","in",token).Count==2,"text only search");
            bool cancelled=false;
            try{SearchIndex.Build(o,new System.Threading.CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
            Check(cancelled,"cancelled index");
            var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>("{\"roots\":{\"bar\":{\"children\":[{\"name\":\"Google\",\"url\":\"https://example.org/a\"}]}}}");
            idx.ChromeTree(json["roots"],token);
            idx.AddLink("duplicate","https://example.org/a");idx.AddLink("invalid","javascript:alert(0)");
            Check(idx.Find("google","bm",token).Count==1 && idx.Find("","bm",token).Count==1,"Chromium JSON and URL filtering");
            Check(idx.Find("example.org","bm",token).Count==1,"bookmark domain");
        }finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
    }
    static void CalendarChecks()
    {
        var zone=TimeZoneInfo.CreateCustomTimeZone("IST",TimeSpan.FromMinutes(330),"India","India");
        DateTime today=new DateTime(2026,12,31);
        Func<string,CalendarEvent> parse=q=>CalendarEvent.Parse(q,today,zone);
        var item=parse("!todo task 9-13");
        Check(item.Title=="task" && item.Start.Hour==9 && item.End.Hour==13 && item.Start.Date==today,"today 9-13");
        Check(item.End-item.Start==TimeSpan.FromHours(4),"four hour event");
        Check(item.Body("abc").Contains("09:00:00+05:30"),"Windows offset preserved");
        Check(parse("!todo tomorrow Finish rough cut 9:30-11").Start.Date==today.AddDays(1),"tomorrow across year");
        Check(parse("!todo 2028-02-29 Read 10:15 – 12:45").End.Minute==45,"leap day and minutes");
        Check(parse("!todo Late 23-24").End.Date==today.AddDays(1),"end at midnight");
        Check(parse("!TODO Week 1 - study 9-13").Title=="Week 1 - study","title with numbers");
        Check(!CalendarEvent.Matches("!todone") && CalendarEvent.Matches("!todo"),"extension command boundary");
        foreach(string q in new[]{"task 9-13","!todo 9-13","!todo x 9-9","!todo x 13-9","!todo x 9:60-11","!todo x 24-25","!todo x 9-24:10","!todo 2027-02-29 x 9-10","!todo x 9-13 extra"})
            Check(parse(q)==null,"invalid input "+q);
        Check(GoogleCalendar.Callback("GET /?state=valid&code=abc%2B12 HTTP/1.1","valid")=="abc+12","OAuth code decode");
        Check(GoogleCalendar.Callback("GET /?state=wrong&code=x HTTP/1.1","valid")==null,"reject incorrect state");
        Check(GoogleCalendar.Callback("GET /?state=valid&error=access_denied HTTP/1.1","valid")=="","access denied");
        var client=CalendarAccount.Client("{\"installed\":{\"client_id\":\"demo.apps.googleusercontent.com\",\"client_secret\":\"demo\",\"redirect_uris\":[\"http://localhost\"]}}");
        Check(client.Refresh==null && !client.Enabled,"desktop client is initially offline");
        client.Refresh="demo-token";
        int calls=0;
        string sentId=null;
        var key=new CalendarAttempt();
        string id=key.IdFor(item,today);
        Check(key.IdFor(item,today.AddSeconds(115))==id,"repeat uses same event id");
        Check(key.IdFor(item,today.AddMinutes(4))!=id,"intentional repeat later");
        Func<string,string,string,string> post=(url,body,bearer)=>{
            calls++;
            if (calls==1)
            {
                Check(url=="https://oauth2.googleapis.com/token" && body.Contains("grant_type=refresh_token") && bearer==null,"refresh before insert");
                return "{\"access_token\":\"fake\"}";
            }
            Check(url=="https://www.googleapis.com/calendar/v3/calendars/primary/events" && bearer=="fake","primary calendar only");
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
            sentId=(string)data["id"];
            Check((string)data["summary"]=="task" && !data.ContainsKey("attendees"),"event title without invitations");
            return new JavaScriptSerializer().Serialize(new {id=sentId});
        };
        GoogleCalendar.Insert(client,item,id,System.Threading.CancellationToken.None,post);
        Check(calls==2 && sentId==id,"one event insertion");
        try { GoogleCalendar.Insert(client,item,id,new System.Threading.CancellationToken(true),post); }
        catch(OperationCanceledException) {}
        Check(calls==2,"cancel before network");
    }
    static void ExtensionTests()
    {
        string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try {
            string file=Vault.Create(dir,"Test note","Body #tag");
            Check(System.IO.File.ReadAllText(file).Contains("Body #tag"),"note Markdown saved");
            bool block=false;
            try{Vault.Create(dir,"Test note.md","replace");}catch(System.IO.IOException){block=true;}
            Check(block && !System.IO.File.ReadAllText(file).Contains("replace"),"duplicates never overwrite");
            foreach(string title in new[]{"../bad","a\\b","CON","a:b","..","nul.txt","a|b"}){
                block=false;
                try{Vault.Create(dir,title,"");}catch(ArgumentException){block=true;}
                Check(block,"reject note title "+title);
            }
            Vault.Create(System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir,"Class")).FullName,"Physics","test");
            Vault.Create(System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir,".trash")).FullName,"Physics","test");
            Check(Vault.Find(dir,"PHYS").Count==1 && Vault.Find(dir,"").Count==2,"recursive search skips trash");
        }finally{System.IO.Directory.Delete(dir,true);}
        var day=new DateTime(2027,1,4);
        int page=0;
        var data=GoogleCalendar.List(null,day,day.AddDays(1),"class & work",System.Threading.CancellationToken.None,url=>{
            page++;
            Check(url.Contains("singleEvents=true") && url.Contains("orderBy=startTime") && url.Contains("q=class%20%26%20work"),"recurring expansion + encoded query");
            if(page==1)return "{\"items\":[{\"id\":\"abc\",\"summary\":\"Hello\",\"start\":{\"date\":\"2027-01-04\"},\"end\":{\"date\":\"2027-01-05\"}}],\"nextPageToken\":\"p+2\"}";
            Check(url.Contains("pageToken=p%2B2"),"page token");
            return "{\"items\":[{\"status\":\"cancelled\"}]}";
        });
        Check(data.Single().Label.Contains("Hello") && page==2,"pages and cancellations");
        Check(AgendaItem.Gaps(data,day.AddHours(9),day.AddHours(21)).Count==0,"all day blocks schedule");
        data[0].transparency="transparent";
        Check(!data[0].Busy,"transparent event ignored");
        data[0].transparency="opaque";
        data[0].attendees=new[]{new AgendaItem.Person{self=true,responseStatus="declined"}};
        Check(!data[0].Busy,"declined event ignored");
        Func<int,int,AgendaItem> busy=(a,b)=>new AgendaItem{
            start=new AgendaItem.Moment{dateTime=day.AddHours(a).ToString("o")},
            end=new AgendaItem.Moment{dateTime=day.AddHours(b).ToString("o")}};
        var gaps=AgendaItem.Gaps(new[]{busy(13,16),busy(8,10),busy(12,14),busy(19,23)},day.AddHours(9),day.AddHours(21));
        Check(gaps.Count==2 && gaps[0].Item1.Hour==10 && gaps[0].Item2.Hour==12 &&
            gaps[1].Item1.Hour==16 && gaps[1].Item2.Hour==19,"merge overlap and clip hours");
        Check(GoogleCalendar.EditBody("Edited",null,null)=="{\"summary\":\"Edited\"}","title only preserves times");
        Check(GoogleCalendar.EditBody("Test",day,day.AddHours(1)).Contains("dateTime"),"timed update");
        foreach(string k in new[]{"track","album","playlist"}){
            string raw="{\""+k+"s\":{\"items\":[null,{\"id\":\"bad/path\",\"name\":\"X\",\"type\":\""+k+"\"},{\"name\":\"Title\",\"id\":\"xyz123\",\"type\":\""+k+"\",\"artists\":[{\"name\":\"Artist\"}]}]}}";
            Check(SpotifyAccess.Decode(raw,k).Single().Label=="Title · Artist","filter Spotify "+k);
        }
        var cfg=new JavaScriptSerializer().Deserialize<Options>("{\"ExtensionsEnabled\":false}");
        Check(!cfg.ExtensionsEnabled && !cfg.ObsidianEnabled && cfg.SpotifyEnabled,"upgrade respects global off");
    }
    static void GuideChecks()
    {
        bool fired=false;
        var options=new Options();
        options.Links[":custom"]="https://example.org/{query}";
        var danger=new Entry("sys:shutdown",()=>fired=true){Key="Ctrl+Alt+Q"};
        var app=new Entry("Editor",null,"","Application"){Key="Alt+E"};
        options.Aliases[app.Id]="Text editor";
        var web=new Entry(":custom  ·  example.org",null);
        var catalog=new[]{danger,app,web,new Entry("future:command",null)};
        var rows=Keybinds.Build(catalog,options,"Ctrl+Alt+Space",false);
        Check(catalog.All(e=>rows.Any(r=>r.Target==e)),"catalog and future commands");
        Check(rows.Single(r=>r.Target==danger).Key==danger.Key,"live hotkey");
        Check(rows.Single(r=>r.Target==web).Example==":custom search term","configured search");
        Check(rows.Single(r=>r.Target==app).Label.Contains("Text editor"),"application alias");
        Check(rows.First().Command=="Ctrl+Alt+Space" && rows[1].Help.Contains("unavailable"),"fallback key");
        Check(BearCloud.Tools.Keys.All(k=>rows.Any(r=>r.Command==k)),"AI shortcuts");
        foreach(string k in "keybinds !todo !today !tomorrow !week !agenda !free !daily !note !notes !spotify !song !album !playlist !remind :ai !ask !ai !summarize :spotify play spotify".Split(' '))
            Check(rows.Any(r=>!r.IsShortcut && r.Command==k),"guide "+k);
        Check(rows.Any(r=>r.Example=="!note Title | Your text"),"pipe in note example");
        var list=rows.Select(r=>new Entry(r.Label,null,"",r.Group,r.Group+" "+r.Key)).ToList();
        Check(Keybinds.Filter(list,"calendar !week").Count==2,"combined guide query");
        Check(Keybinds.Filter(list,"Ctrl+Alt+Q").Count==1,"find hotkey");
        Check(Keybinds.Filter(list,"!").All(e=>e.Name.Contains("!")),"literal punctuation");
        Check(!fired,"guide never executes a command");
    }
    static void PreferencesTests()
    {
        var json=new JavaScriptSerializer();
        var fresh=Options.Fresh();
        Check(fresh.Compact && fresh.Minimal && !fresh.AIEnabled && !fresh.History && !fresh.Images && !fresh.Indicators &&
            !fresh.ExtensionsEnabled && !fresh.SpotifyEnabled && !fresh.ObsidianEnabled && !fresh.Sounds &&
            !fresh.Ranking && !fresh.Transparent && fresh.Backdrop=="None","search only first launch");
        Check(Options.Groups.All(g=>!fresh.On(g)),"all groups inactive initially");
        foreach(var name in new[]{"clipboard:toggle","!ai","ai:local","!remind","sys:lock","windows:switch","appearance:themes",
            "files:recent","media:next","screenshot:area",":spotify",":g  ·  Google","keybinds","raybear:quit"})
            Check(!fresh.VisibleInSearch(new Entry(name,null),""),"no initial "+name);
        Check(fresh.VisibleInSearch(new Entry("Notepad",null,"","Application"),"note"),"application search works");
        Check(fresh.VisibleInSearch(new Entry("raybear:settings",null),"settings"),"settings reachable");
        fresh.Disabled.Remove("Reminders");
        Check(fresh.Available(new Entry("!remind",null))&&!fresh.Available(new Entry("sys:cpu",null)),"independent switches");
        var legacy=json.Deserialize<Options>("{\"History\":true,\"SpotifyEnabled\":true,\"Shortcuts\":{\"!remind\":\"Ctrl+G\"}}");
        legacy.Normalize();
        Check(legacy.History && legacy.ExtensionsEnabled && legacy.SpotifyEnabled && !legacy.Minimal &&
            legacy.Sounds && legacy.Prefix=="!" && legacy.On("Media"),"keep old user preferences");
        Check(!Options.Valid("")&&!Options.Valid("  ")&&!Options.Valid("x y")&&!Options.Valid(new string('x',17)),"reject invalid prefixes");
        foreach(string prefix in new[]{".","/","!!","rb:","$","🐻",":","!","+"}){
            legacy.Prefix=prefix;
            var reminder=new Entry(legacy.Display("!remind"),null){CommandId="!remind"};
            var guide=Keybinds.Build(new[]{reminder},legacy,"Alt+Space",true);
            Check(guide.Where(r=>r.Id!=null && r.Id.StartsWith("!")).All(r=>
                r.Command.StartsWith(prefix,StringComparison.Ordinal) && legacy.ParseCommand(r.Command)==r.Id),"all verbs "+prefix);
            Check(guide.Any(r=>r.Target==reminder && r.Example==prefix+"remind 10s") && legacy.Shortcuts[reminder.Id]=="Ctrl+G","retain binding "+prefix);
            Check(legacy.ParseCommand(prefix+"note hi! | one.two!")=="!note hi! | one.two!","preserve body "+prefix);
            Check(legacy.ParseCommand("report.txt")=="report.txt" && legacy.ParseCommand(":yt bear")==":yt bear","plain search "+prefix);
            Check(CalendarEvent.Matches(legacy.ParseCommand(prefix+"todo Test 9-13")) &&
                BearReminder.Parse(legacy.ParseCommand(prefix+"remind 10m"),DateTime.UtcNow)!=null &&
                ChatText.Draft(legacy.ParseCommand(prefix+"ai Hi!"))=="Hi!","handlers "+prefix);
        }
        legacy.Prefix=".";
        Check(legacy.ParseCommand("!todo task 9-13")==null,"retire previous prefix");
        legacy.Hidden.Add("!note");
        Check(legacy.HiddenQuery(".note example")&&!legacy.HiddenQuery(".notes"),"individual visibility");
        var saved=json.Deserialize<Options>(json.Serialize(legacy));
        Check(saved.Prefix=="." && saved.HiddenQuery(".note task") && saved.History,"persist custom controls");
        Check(json.Deserialize<Options>(json.Serialize(fresh)).Disabled.Count==Options.Groups.Length-1,"persist feature preferences");
    }
    static void FontChecks()
    {
        var previous=Theme.Current;
        try{
            Check(Theme.Parse(":root { --accent:#abc; }").EffectiveFont("Consolas")=="Consolas","old CSS honors settings font");
            var t=Theme.Parse(":root { --font-family: \"JetBrains Mono\", Consolas, monospace; }");
            Check(t.FontFamily=="JetBrains Mono, Consolas, monospace","quoted fallback list");
            Check(Theme.Parse(":root { font-family: 'Segoe UI'; }").FontFamily=="Segoe UI","standard CSS font-family");
            Check(Theme.Parse(":root { --font-family: monospace; font-family: serif; }").FontFamily=="serif","last font declaration");
            Check(Theme.Parse(":root { font-family: serif; }").Background.ToArgb()==Color.Black.ToArgb(),"font-only themes");
            foreach(var bad in new[]{":root {font-family: url(https://example.com);}",":root {font-family: ;}",":root {font-family: foo,,bar;}",":root {font-family: 'unclosed;}",":root {font-family: C:/font.ttf;}"})
            {
                bool rejected=false; try{Theme.Parse(bad);}catch(FormatException){rejected=true;}
                Check(rejected,"reject unsafe or invalid font syntax "+bad);
            }
            var available=FontFamily.Families.First(f=>f.IsStyleAvailable(FontStyle.Regular)).Name;
            Theme.Current=Theme.Parse(":root { --font-family: 'Nonexistent Test Font 123', '"+available+"'; }");
            using(var art=new PanelArt(Theme.Current.EffectiveFont("Consolas")))
            using(var chat=ChatArt.Face(15,"Consolas")){
                Check(art.Title.FontFamily.Name==available && chat.FontFamily.Name==available,"launcher and chat use installed fallback");
                Check(art.Normal.FontFamily.Name==available && art.Small.FontFamily.Name==available,"all launcher text uses font");
            }
            using(var fallback=ThemeFonts.Face("Nonexistent Test Font 123",16))
                Check(fallback!=null && fallback.FontFamily.Name!="Nonexistent Test Font 123","missing font safe fallback");
            Theme.Current=Theme.Parse(":root { font-family: monospace; }");
            using(var chat=new ChatArt("Consolas")){Theme.Current=Theme.Parse(":root { font-family: serif; }");chat.ApplyFont("Consolas");}
        }finally{Theme.Current=previous;}
    }
    static void ReleaseTests()
    {
        var json=new JavaScriptSerializer();
        var cfg=Options.Fresh();
        Check(!cfg.AutoUpdates&&!cfg.QuicklinksEnabled,"new features opt in");
        Check(!json.Deserialize<Options>("{}").AutoUpdates,"upgrade stays offline");
        foreach(string bad in new[]{"javascript:alert(1)","file:///C:/windows","https://me:password@x.com","abc","http://","https://{query}.example.com"})
            Check(Quicklink.Address(bad,null)==null,"reject "+bad);
        Check(Quicklink.Address("https://{query}.example.com/a","hi")==null,"search host stays fixed");
        Check(Quicklink.Address("https://example.org/find?q={query}","C++ & a").EndsWith("C%2B%2B%20%26%20a"),"escape link arguments");
        var link=Quicklink.From("tube","https://www.youtube.com/results?search_query={query}");
        Check(link.Url=="https://www.youtube.com/" && link.Error()==null,"template derives homepage");
        Check(Quicklink.From("notes","https://example.com").Error()!=null,"protect Obsidian");
        Check(Quicklink.From("add","https://example.com").Error()!=null,"protect quicklink creator");
        Check(Quicklink.From("my-blog","https://jeffnet.blog").Error()==null,"direct link");
        cfg.QuicklinksEnabled=true;cfg.Prefix=".";cfg.Quicklinks.Add(link);cfg.Quicklinks.Add(link);
        cfg=json.Deserialize<Options>(json.Serialize(cfg));cfg.Normalize();
        Check(cfg.Quicklinks.Count==1&&cfg.Quicklinks[0].Id=="quicklink/tube","persist deduplicated quicklinks");
        var rows=Keybinds.Build(new Entry[0],cfg,cfg.Launcher,false);
        Check(rows.Any(x=>x.Command==".tube")&&rows.Any(x=>x.Command==".add"),"guide uses custom prefix");
        cfg.Prefix="rb:";
        Check(Keybinds.Build(new Entry[0],cfg,cfg.Launcher,false).Any(x=>x.Command=="rb:tube"),"multi-character prefix");
        using(var signer=new System.Security.Cryptography.RSACryptoServiceProvider(2048)){
            signer.PersistKeyInCsp=false;
            string repo="demo/raybear",key=signer.ToXmlString(false);
            var r=new Release{version="1.2.10",hash=Release.Digest(new byte[]{2,4,6})};
            r.signature=Convert.ToBase64String(signer.SignData(r.Payload(repo),"SHA256"));
            var copy=json.Deserialize<Release>(json.Serialize(r));
            Check(copy.Newer(repo,key,"1.2.9"),"signed update");
            Check(!copy.Newer(repo,key,"1.2.10")&&!copy.Newer(repo,key,"2.0.0"),"reject replay or downgrade");
            foreach(var invalid in new[]{"repo","version","hash","signature"}){
                var item=json.Deserialize<Release>(json.Serialize(r));
                if(invalid=="hash")item.hash=Release.Digest(new byte[]{1,3,5});
                if(invalid=="version")item.version="4.0.0";
                if(invalid=="signature")item.signature=Convert.ToBase64String(new byte[256]);
                bool failed=false;
                try{item.Newer(invalid=="repo"?"demo/other":repo,key,"1.0.0");}catch(System.IO.InvalidDataException){failed=true;}
                Check(failed,"reject altered "+invalid);
            }
        }
    }
    static void Main()
    {
        var night=Theme.Parse(Theme.Presets["Midnight.css"]);
        Check(night.Background.ToArgb()==Color.Black.ToArgb() && night.EffectiveFont("Other").Contains("Fira Code"),"bar Midnight font and black");
        Check(BarLayout.WindowCommand(false,true)==0xF020,"task click minimizes foreground");
        Check(BarLayout.WindowCommand(true,false)==0xF120,"restore minimized task");
        Check(BarLayout.WindowCommand(true,true)==0xF120,"minimized takes priority");
        Check(BarLayout.WindowCommand(false,false)==0,"focus background task");
        var shape=Options.Fresh();
        shape.BarOrder=new List<string>{"Control","Volume","Volume","bad"};
        shape.NormalizeBar();
        Check(shape.BarOrder.Count==Options.RightWidgets.Length && shape.BarOrder[0]=="Control" && !shape.BarOrder.Contains("bad"),"restore missing widgets without duplicates");
        Check(!shape.MoveWidget("Control",-1) && shape.MoveWidget("Control",1) && shape.BarOrder[1]=="Control","widget move within bounds");
        Check(!shape.MoveWidget("Clock",1),"fixed center clock");
        shape.Preset(true);
        Check(shape.BarTop==6 && shape.BarSides==10 && shape.BarRadius==12,"floating preset");
        Check(BarLayout.Inset(new Rectangle(-1920,0,1920,40),10,6)==new Rectangle(-1910,6,1900,34),"floating reserved area");
        shape.Preset(false);
        Check(shape.BarTop==0 && shape.BarSides==0 && shape.BarRadius==0,"square preset");
        shape.BarTop=-2;shape.BarSides=300;shape.BarMotion=5000;shape.NormalizeBar();
        Check(shape.BarTop==0 && shape.BarSides==64 && shape.BarMotion==400,"limit bar spacing and speed");
        Check(BarLayout.Reveal(0,false)==0 && BarLayout.Reveal(1,false)==1 && BarLayout.Reveal(1,true)==0,"toggle endpoints");
        Check(BarLayout.Reveal(.5,false)>.5 && BarLayout.Reveal(.5,true)>.5,"toggle easing");
        Check(BarLayout.CoverSize(34,5,30,220,60,true)==24,"complete square cover");
        Check(BarLayout.CoverSize(34,5,30,64,60,true)==0,"narrow bar keeps title space");
        Check(BarLayout.CoverSize(68,10,60,440,120,true)==48,"high DPI cover");
        Check(BarLayout.CoverSize(34,5,30,220,60,false)==0,"missing artwork leaves no gap");
        Check(BarLayout.FitCover(600,600,144)==new Rectangle(0,0,144,144),"square art fills tile");
        Check(BarLayout.FitCover(1920,1080,144)==new Rectangle(0,31,144,81),"wide art keeps aspect ratio");
        Check(BarLayout.FitCover(300,600,144)==new Rectangle(36,0,72,144),"portrait art keeps aspect ratio");
        int mediaDir=1,mediaPos=0;
        foreach(int expected in new[]{2,4,5,3,1,0,2}){
            mediaPos=BarLayout.ScrollStep(mediaPos,5,2,ref mediaDir);
            Check(mediaPos==expected,"media viewport reaches exact endpoints");
        }
        Check(LauncherInput.CanFocus(true,true,false,true),"resume typing on active settings page");
        Check(!LauncherInput.CanFocus(false,true,false,true),"never reopen hidden search");
        Check(!LauncherInput.CanFocus(true,false,false,true),"do not interrupt a modal dialog");
        Check(!LauncherInput.CanFocus(true,true,true,true),"do not interrupt shortcut capture");
        Check(!LauncherInput.CanFocus(true,true,false,false),"do not take focus after alt tab");
        Check(LauncherInput.PreserveCaret("features","features","med","med"),"preserve caret after toggle");
        Check(!LauncherInput.PreserveCaret("features","features","med",""),"reset caret for a different filter");
        Check(!LauncherInput.PreserveCaret("features","widgets","med","med"),"new page starts fresh");
        var leftDisplay=new Rectangle(-3840,-324,3840,2100);
        Check(PanelArt.FitScale(2.5f,leftDisplay)==2.5f,"4K secondary scale");
        Check(PanelArt.Position(leftDisplay,new Size(1500,948),2)==new Point(-2670,-50),"negative secondary origin");
        foreach(var work in new[]{leftDisplay,new Rectangle(0,34,1366,694),new Rectangle(1920,0,1080,1870),new Rectangle(0,0,7680,4280)}){
            foreach(float requested in new[]{1f,1.25f,1.5f,2f,2.5f,3f,4f}){
                float fit=PanelArt.FitScale(requested,work);
                var size=new Size((int)Math.Round(PanelArt.W*fit),(int)Math.Round(PanelArt.H*fit));
                Check(fit<=requested && work.Contains(new Rectangle(PanelArt.Position(work,size,fit),size)),
                    "panel fits "+work.Width+" at "+requested);
            }
        }
        BackgroundChecks();
        Check(AppWatch.Launchable("App.LNK") && AppWatch.Launchable("Setup Tool.exe") &&
              AppWatch.Launchable("App.appref-ms"),"app watcher file types");
        Check(!AppWatch.Launchable("Uninstall Application.lnk") && !AppWatch.Launchable("notes.txt") &&
              !AppWatch.Launchable("Test.lnk.tmp"),"ignore unrelated files and uninstallers");
        Check(AppWatch.Roots.Length==4 && AppWatch.Roots.Count(AppWatch.Recursive)==2 &&
              !AppWatch.Recursive(Environment.SpecialFolder.DesktopDirectory),"watch Start Menu trees and desktop roots");
        var eco=new Options{BarYasbScroll=true};
        eco.CycleVisualizer();
        Check(eco.ShowMeter() && eco.AnimateMedia(),"normal widget settings");
        eco.LowCpu=true;
        Check(!eco.ShowMeter() && !eco.AnimateMedia(),"pause expensive widgets");
        Check(eco.MediaDelay(false,false,false)==2000 && eco.MediaDelay(true,true,false)==700,"economy media cadence");
        Check(eco.MediaDelay(true,true,true)==250,"fast controls remain available");
        Check(eco.TaskPeriod()==8 && eco.AppFallbackDelay()==180000,"bounded background checks");
        var restoredEco=new JavaScriptSerializer().Deserialize<Options>(new JavaScriptSerializer().Serialize(eco));
        Check(restoredEco.LowCpu && restoredEco.Spectrum && restoredEco.BarYasbScroll,"preserve visualizer preferences");
        restoredEco.LowCpu=false;
        Check(restoredEco.ShowMeter() && restoredEco.AnimateMedia(),"restore visualizer and scrolling");
        var silenceTest=new BandAnalyzer(48000);var silentLevels=new float[8];
        for(int n=0;n<1024;n++)silenceTest.Push(1);
        silenceTest.Silence(4800);silenceTest.Analyze(silentLevels);
        Check(silentLevels.Max()==0,"clear silent capture buffer");
        SignInTests();
        PolishChecks();
        SmartChecks();
        var modes=Options.Fresh();
        modes.SelectProvider(true,false);Check(modes.DesktopBar && !modes.YasbEnabled,"native only");
        modes.SelectProvider(false,true);Check(!modes.DesktopBar && modes.YasbEnabled,"YASB only");
        modes.DesktopBar=true;modes.NormalizeBar();
        Check(!modes.DesktopBar && modes.YasbEnabled,"old dual configuration chooses YASB");
        modes.SelectProvider(false,false);Check(!modes.DesktopBar && !modes.YasbEnabled,"both bars off");
        Check(modes.VisualizerMode()=="Off","meter disabled by default");
        modes.CycleVisualizer();Check(modes.VisualizerMode()=="Spectrum","opt in spectrum");
        modes.CycleVisualizer();Check(modes.VisualizerMode()=="Level","lightweight level option");
        modes.CycleVisualizer();Check(modes.VisualizerMode()=="Off","disable audio meter");
        foreach(int rate in new[]{44100,48000}){
            foreach(int hz in new[]{0,80,440,1000,4000,10000}){
                var fft=new BandAnalyzer(rate);var levels=new float[8];
                for(int sample=0;sample<1024;sample++)fft.Push(.25*Math.Sin(2*Math.PI*hz*sample/rate));
                fft.Analyze(levels);
                int band=Array.IndexOf(levels,levels.Max());
                Check(hz==0?levels.Max()==0:levels.Max()>.1 && (hz==80?band<=1:hz==440?band==2||band==3:hz==1000?band==4:hz==4000?band==6:band==7),"spectrum "+rate+" Hz playback tone "+hz);
            }
        }
        var tile=new Rectangle(28,3,141,28);
        Check(BarLayout.Overlay(tile,3)==new Rectangle(25,0,147,34),"art shade overlaps all four edges");
        var names=Options.Fresh();
        Check(names.BarYasbMedia && names.BarYasbScroll && !names.BarFullTitle && !names.DesktopBar,"native defaults independent of integration");
        Check(BarLayout.AppName("firefox.exe")=="Firefox","browser process only");
        Check(BarLayout.AppName("Code")=="VS Code","editor label");
        Check(BarLayout.AppName("msedge")=="Edge","short Edge label");
        Check(BarLayout.AppName("spotify")=="Spotify","music label");
        Check(BarLayout.AppName("myApp.exe")=="MyApp","generic process");
        Check(BarLayout.AppName("")=="Desktop","desktop fallback");
        Check(BarLayout.LoopStep(0,2,17)==2 && BarLayout.LoopStep(16,2,17)==0,"left scrolling loop wraps");
        var quiet=Options.Fresh();
        Check(!quiet.YasbEnabled && !quiet.BarMediaTint && !quiet.BarMediaScroll && quiet.BarMediaMode==0,"no YASB or moving text at install");
        quiet.NextMediaMode();Check(quiet.BarMediaMode==1,"title only");
        quiet.NextMediaMode();Check(quiet.BarMediaMode==2,"artist optional");
        quiet.NextMediaMode();Check(quiet.BarMediaMode==0,"return to cover only");
        quiet.BarMediaMode=-4;quiet.NormalizeBar();Check(quiet.BarMediaMode==0,"sanitize media mode");
        foreach(var newline in new[]{"\n","\r\n"}){
            string yaml=String.Join(newline,new[]{"bars:","  status-bar:","    widgets:","      left: [\"tasks\"]","widgets:","  tasks:","    type: task"});
            string exe=@"C:\My Apps\Jeff's\raybear.exe";
            string added=YasbConfig.Change(yaml,exe,false);
            Check(added.Contains("Jeff''s") && added.Contains("--yasb-media") && added.Contains("--yasb-open") && added.Contains("--yasb-control"),"quoted YASB actions");
            Check(YasbConfig.Change(added,exe,true)==yaml,"YASB round trip");
            bool duplicate=false;try{YasbConfig.Change(added,exe,false);}catch(FormatException){duplicate=true;}
            Check(duplicate,"prevent duplicate YASB widgets");
            bool changed=false;try{YasbConfig.Change(added.Replace("--yasb-control","custom"),exe,true);}catch(FormatException){changed=true;}
            Check(changed,"preserve manual widget edits");
        }
        var micOptions=Options.Fresh();
        Check(!micOptions.UseMicDefaults(),"no mic keys without bar");
        micOptions.DesktopBar=true;
        Check(micOptions.UseMicDefaults(),"bar mic shortcuts enabled");
        micOptions.Shortcuts["bar:mic"]="Ctrl+F10";
        Check(!micOptions.UseMicDefaults(),"explicit mic shortcut wins");
        micOptions.Shortcuts.Clear();micOptions.BarMicKeys=false;
        Check(!micOptions.UseMicDefaults(),"opt out of mic shortcuts");
        Check(BarLayout.MediaLabel("Song","Artist",false)=="Song - Artist","YASB full label");
        Check(BarLayout.MediaLabel("Song","Artist",true)=="Song","alternate label");
        Check(BarLayout.MediaLabel("Song","",false)=="Song","artist missing");
        Check(BarLayout.MediaLabel("","Artist",false)=="","empty session hidden");
        Check(BarLayout.Popup(new Rectangle(0,34,1920,1046),new Rectangle(1870,0,30,34),390,444,6)==new Point(1510,40),"right dropdown alignment");
        Check(BarLayout.Popup(new Rectangle(-1280,34,1280,720),new Rectangle(-1260,0,28,34),360,208,6)==new Point(-1280,40),"secondary display clamp");
        var bar=Options.Fresh();
        Check(!bar.DesktopBar && bar.BarHeight==34 && bar.BarRadius==0 && bar.BarTop==0,"flush default bar");
        Check(!bar.VisibleInSearch(new Entry("bar:toggle",null),"bar"),"no bar in fresh app results");
        Check(bar.HasWidget("Clock") && !bar.HasWidget("Visualizer"),"default clock and optional peaks");
        bar.Prefix=".";
        foreach(string name in Options.BarVerbs)
            Check(bar.ParseCommand("."+name+" 12")=="!"+name+" 12","bar prefix "+name);
        Check(bar.ParseCommand(".barista")==".barista","exact verb only");
        Check(bar.ParseCommand(".play music")=="!play music","no Spotify command collision");
        bar.DesktopBar=true;
        Check(bar.VisibleInSearch(new Entry("bar:control",null),"bar"),"bar can be found");
        bar.BarHeight=-60;bar.BarGap=100;bar.BarRadius=-1;
        bar.BarHidden=new List<string>{"Clock","Clock","bad"};
        bar.BarWorkspaces["study"]=new List<string>{"A","A","B",""};
        bar.Normalize();
        Check(bar.BarHeight==28 && bar.BarGap==12 && bar.BarRadius==0,"layout safety limits");
        Check(bar.BarHidden.Count==1 && !bar.HasWidget("Clock"),"widget cleanup");
        Check(bar.BarWorkspaces["study"].Count==2,"workspace app normalization");
        var saver=new JavaScriptSerializer();
        var restoredBar=saver.Deserialize<Options>(saver.Serialize(bar));
        restoredBar.Normalize();
        Check(restoredBar.DesktopBar && !restoredBar.HasWidget("Clock") && restoredBar.BarWorkspaces.ContainsKey("study"),"bar settings saved");
        int percent;
        Check(Options.Percentage("0",out percent) && Options.Percentage("100",out percent),"volume edge values");
        Check(!Options.Percentage("-1",out percent) && !Options.Percentage("101",out percent) && !Options.Percentage("1.5",out percent),"reject invalid volume");
        var oldBar=new ToggleStates(bar);
        bar.DesktopBar=false;
        Check(new ToggleStates(bar).CueSince(oldBar)==null,"silent bar when sounds off");
        foreach(int width in new[]{320,640,1024,1366,1920,2560,3840})
        foreach(int factor in new[]{1,2}){
            int middle=BarLayout.ClockWidth(width,154*factor);
            int limit=(width+middle)/2+6*factor;
            int edge=width-6*factor;
            bool fits=true;
            foreach(int request in new[]{30,30,30,68,67,30,30,84,194,36,30,30,30,30}){
                int previous=edge;
                int x=BarLayout.TakeRight(ref edge,limit,request*factor,4*factor);
                fits&=x==-1?edge==previous:x>=limit && (x+request*factor)<=previous;
            }
            Check(fits,"bar right group stays clear of clock "+width+" x"+factor);
        }
        var settings=Options.Fresh();
        var muted=new ToggleStates(settings);
        Check(muted.CueSince(null)==null,"silent initial settings");
        settings.Compact=!settings.Compact;
        Check(new ToggleStates(settings).CueSince(muted)==null,"mute settings cues");
        settings.Sounds=true;
        var audible=new ToggleStates(settings);
        Check(audible.CueSince(muted)==true,"unmute cue");
        Check(new ToggleStates(settings).CueSince(audible)==null,"no duplicate cue");
        settings.Minimal=false;
        var expandedSettings=new ToggleStates(settings);
        Check(expandedSettings.CueSince(audible)==true,"show inactive is on");
        settings.Disabled.Remove("Tools");
        var toolsOn=new ToggleStates(settings);
        Check(toolsOn.CueSince(expandedSettings)==true,"tool group enabled");
        settings.Disabled.Add("Tools");
        Check(new ToggleStates(settings).CueSince(toolsOn)==false,"tool group disabled");
        settings.OllamaModel="different";
        Check(new ToggleStates(settings).CueSince(expandedSettings)==null,"model edits silent");
        settings.SpotifyEnabled=true;
        Check(new ToggleStates(settings).CueSince(expandedSettings)==true,"extension toggle");
        settings.Sounds=false;
        Check(new ToggleStates(settings).CueSince(expandedSettings)==false,"final off cue");
        var dot=new Options { Prefix="." };
        Check(!Options.Fresh().Pomodoro,"Pomodoro off initially");
        Check(dot.ParseCommand(".pomo 50m")=="!pomo 50m" && dot.ParseCommand(".focus")=="!focus","Pomodoro prefix");
        Check(PomoClock.Parse("").SequenceEqual(new[]{1500,300,900}),"default durations");
        Check(PomoClock.Parse("50m 10m 1h").SequenceEqual(new[]{3000,600,3600}),"custom durations");
        Check(PomoClock.Parse("0m")==null && PomoClock.Parse("5h")==null && PomoClock.Parse("oops")==null && PomoClock.Parse("1m 1m 1m 1m")==null,"reject invalid durations");
        var timer=new PomoClock();
        timer.Start(100,5,3,7);
        Check(timer.Seconds(101)==5 && timer.Seconds(1100)==4,"round countdown up");
        timer.Toggle(1100);
        Check(timer.Tick(10100)==0 && timer.Paused && timer.Seconds(10100)==4,"pause survives elapsed time");
        timer.Toggle(10100);
        Check(timer.Tick(14099)==0 && timer.Seconds(14099)==1,"resume exact remaining");
        Check(timer.Tick(14100)==1 && timer.Resting && timer.Duration==3,"end focus once");
        Check(timer.Tick(14101)==0 && timer.Rounds==1,"prevent duplicate chime");
        Check(timer.Tick(17100)==2 && !timer.Active && timer.Finished,"manual next round");
        for(int i=0;i<3;i++){timer.Start(20000,5,3,7);timer.Tick(25000);}
        Check(timer.Rounds==4 && timer.Resting && timer.Duration==7,"long break after four");
        Check(timer.Tick(32000)==2 && timer.Tick(33000)==0,"end long break once");
        timer.Start(34000,5,3,7);
        Check(timer.Tick(44000)==1 && timer.Finished && !timer.Active,"late tick crosses both phases");
        Check(dot.ParseCommand(".play 15 Step")=="!play 15 Step","play prefix");
        Check(dot.ParseCommand(".song 15 Step")=="!song 15 Step","song compatibility");
        Check(dot.ParseCommand(".playlist first")=="!playlist first","playlist unchanged");
        Check(dot.ParseCommand(".caffeine 1h")=="!caffeine 1h","caffeine prefix");
        Check(!Options.Fresh().Available(new Entry("!caffeine",null)),"caffeine disabled initially");
        Check(CaffeineSeconds.Parse("25m")==1500,"minutes");
        Check(CaffeineSeconds.Parse("24H")==86400,"hours");
        Check(CaffeineSeconds.Parse("1s")==1,"seconds");
        Check(CaffeineSeconds.Parse("0m")==0 && CaffeineSeconds.Parse("25h")==0,"bounds");
        Check(CaffeineSeconds.Parse("999999999999h")==0 && CaffeineSeconds.Parse("bad")==0,"malformed duration");
        var peek=new PomoPeek();
        var running=new PomoClock();
        running.Start(0,1500,300,900,true);
        peek.Open(0);
        for(int ms=0;ms<=4000;ms+=1000)running.Tick(ms);
        Check(peek.Visible(4000) && !peek.Visible(4800),"countdown ticks do not extend peek");
        Check(!peek.Visible(5000) && running.Active && running.Seconds(5000)==1495,"hidden timer continues");
        peek.Open(6000);
        Check(peek.Visible(10000) && !peek.Visible(11000),"status peek reopens once");
        running.Toggle(12000);
        peek.Open(12000);
        Check(!peek.Visible(17000) && running.Paused && running.Seconds(17000)==1488,"paused peek expires");
        peek.Open(18000);
        peek.Clear();
        Check(!peek.Visible(18001),"manual dismissal");
        Check(PomoRing.Steps(0)==0 && PomoRing.Steps(float.NaN)==0 && PomoRing.Steps(0.00001f)==0,"no tiny progress arc");
        Check(PomoRing.Steps(1)==72 && PomoRing.Steps(0.5f)==36,"full and half ring");
        foreach(float scale in new[]{0.75f,1f,1.25f,1.5f,2f}) {
            using(var surface=new Bitmap(160,160))
            using(var g=Graphics.FromImage(surface)) {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                for(int i=0;i<=144;i++)PomoRing.Paint(g,scale,i/144f,Color.LightGreen);
                Check(surface.GetPixel((int)(35*scale),(int)(24*scale)).A>0,"render progress "+scale);
            }
        }
        bool automatic;
        Check(PomoClock.Parse("auto",out automatic).SequenceEqual(new[]{1500,300,900}) && automatic,"auto defaults");
        Check(PomoClock.Parse("auto 5s 3s 6s",out automatic).SequenceEqual(new[]{5,3,6}) && automatic,"auto custom");
        Check(PomoClock.Parse("automatic",out automatic)==null && !automatic,"auto exact token");
        Check(PomoClock.Parse("auto 1m 0s",out automatic)==null,"auto rejects zero");
        timer.Start(0,5,3,6,true);
        Check(timer.Automatic && timer.Rounds==0,"auto starts fresh after manual");
        long at=0;
        for(int round=1;round<=4;round++) {
            at+=5000;
            Check(timer.Tick(at)==1 && timer.Rounds==round && timer.Resting,"end focus "+round);
            Check(timer.Duration==(round==4?6:3) && timer.Tick(at)==0,"break and no double chime "+round);
            at+=round==4?6000:3000;
            Check(timer.Tick(at)==(round==4?2:3) && !timer.Resting && timer.Active==(round!=4),"exit break "+round);
        }
        Check(timer.Finished && timer.Tick(at+100000)==0 && timer.Rounds==4,"never start a fifth round");
        timer.Start(0,5,3,6,true);
        Check(timer.Tick(16500)==3 && timer.Rounds==2 && timer.Remaining(16500)==4500,"catch up without drift");
        timer.Toggle(17000);
        Check(timer.Tick(50000)==0 && timer.Remaining(50000)==4000,"pause auto");
        timer.Toggle(50000);
        Check(timer.Tick(54000)==1 && timer.Rounds==3,"resume auto");
        timer.Start(0,1500,300,900,true);
        Check(timer.Tick(6900000)==1 && timer.Rounds==4 && timer.Duration==900,"long break after 115 minutes");
        Check(timer.Tick(7800000)==2 && timer.Finished,"default set ends at 130 minutes");
        timer.Start(0,5,3,6);
        Check(!timer.Automatic && timer.Rounds==0 && timer.Tick(5000)==1 && timer.Tick(8000)==2 && !timer.Active,"manual after auto");
        Check(!Options.Fresh().NowPlaying,"music bar opt-in");
        Check(PlaybackRule.IsSpotify("SpotifyAB.SpotifyMusic_xyz!Spotify"),"Store client");
        Check(PlaybackRule.IsSpotify("spotify.exe"),"desktop client");
        Check(!PlaybackRule.IsSpotify("firefox.exe"),"ignore unrelated browser");
        Check(!PlaybackRule.Confirmed("old","old","old"),"search alone is silent");
        Check(!PlaybackRule.Confirmed(null,null,null),"pause is silent");
        Check(!PlaybackRule.Confirmed("one","two","three"),"ignore fast skips");
        Check(PlaybackRule.Confirmed(null,"song","song"),"resume");
        Check(PlaybackRule.Confirmed("old","new","new"),"new track");
        Check(PlaybackRule.Line("  A & B\nC   ")=="A & B C","single line song");
        var cfg = new Options();
        var usage = new Dictionary<string, Hit>();
        var items =
            new[] { "screenshot:area",  "clipboard:history", "Pick Color",      "symbols:emoji",
                    "raybear:settings", "windows:procs",     "files:downloads", "files:recent",
                    "media:play_pause", "media:next",        "media:previous" }
                .Select((n, i) => new Entry(
                            n, null, new[] { "▧", "▣", "◩", "☺", "⚙", "▥", "↓", "▤", "▷", "»", "«" }[i]))
                .ToList();
        items[1].Key = cfg.ClipboardKey;
        Check(Search.Score("clip", "clipboard") > Search.Score("clip", "my clip"), "prefix priority");
        Check(Search.Score("clip", "my clip") > Search.Score("clip", "unclip"), "word priority");
        Check(Search.Score("ssar", "screenshot:area") > 0, "subsequence");
        Check(Search.Score("settings ray", "raybear:settings") > 0, "word order");
        Check(Search.Score("raybear settings", "raybear:settings") == 5000, "separator");
        Check(Search.Rank(items, "pck", usage, cfg).First().Name == "Pick Color", "rank");
        Check(Search.Rank(items, "zzz", usage, cfg).Count == 0, "no match");
        cfg.Aliases["Pick Color"] = "ink";
        Check(Search.Rank(items, "ink", usage, cfg).First().Name == "Pick Color", "alias");
        var h = new Hit { Time = DateTime.UtcNow.Ticks, Weight = 8 };
        usage["files:recent"] = h;
        Check(h.Value(h.Time + TimeSpan.FromDays(3).Ticks) == 4, "three-day half life");
        Check(Search.Rank(items, "", usage, cfg).First().Name == "files:recent", "usage order");
        Check(Calculation.Try("2*(5-3)^2") == "8", "arithmetic");
        Check(Calculation.Try("2^3^2") == "512", "power associativity");
        Check(Calculation.Try("50%*80") == "40", "percent");
        Check(Calculation.Try("4/0") == null && Calculation.Try("2+") == null &&
                  Calculation.Try("3+4)") == null,
              "bad input");
        Check(Search.Link("file:///c:/", "") == null, "block local URL");
        Check(Search.Link(cfg.Links[":yt"], "c++ & jazz").EndsWith("c%2B%2B%20%26%20jazz"),
              "encode web searches");
        var serializer = new JavaScriptSerializer();
        Check(serializer.Deserialize<Options>(serializer.Serialize(cfg)).Aliases["Pick Color"] == "ink",
              "save settings");
        Check(serializer.Deserialize<Dictionary<string, Hit>>(serializer.Serialize(usage))["files:recent"]
                      .Time == h.Time,
              "save usage");
        using (var b = new Bitmap(750, 474)) using (var g = Graphics.FromImage(b)) using (
            var a = new PanelArt("DejaVu Sans Mono"))
        {
            a.Draw(g, items, 0, 0, "", true);
            a.Text(g, "search apps", a.Title, a.Muted, 16, 0, 700, 50);
            b.Save("panel-test.png");
            Check(b.GetPixel(200, 60).ToArgb() == Theme.Current.Selection.ToArgb() && b.GetPixel(200, 100).R == 0, "panel selection");
        }
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 3f, 3.5f, 4f })
        {
            using (var b = new Bitmap((int)Math.Round(750 * scale), (int)Math.Round(474 * scale))) using (
                var g = Graphics.FromImage(b)) using (var art = new PanelArt("DejaVu Sans Mono", scale))
            {
                art.IconLoader = path =>
                {
                    Bitmap icon = new Bitmap(32, 32);
                    using (var canvas = Graphics.FromImage(icon)) canvas.Clear(Color.Magenta);
                    return icon;
                };
                var rows = Enumerable.Range(0, 15)
                               .Select(i => new Entry("Example " + i, null, "□",
                                                      "Application") { Path = "mock" + i })
                               .ToList();
                art.Draw(g, rows, 7, 4, "", false);
                for (int row = 0; row < 11; row++)
                {
                    double mid = (67 + row * 34) * scale;
                    var r = art.IconBox(row);
                    if (Math.Abs(r.Top + r.Height * .5 - mid) > 1.1 ||
                        Math.Abs(r.Left + r.Width * .5 - 25 * scale) > 1.1)
                        throw new Exception("Icon drift at row " + row);
                    if (b.GetPixel((int)(25 * scale), (int)mid).ToArgb() != Color.Magenta.ToArgb())
                        throw new Exception("Wrong icon pixel");
                    if (b.GetPixel((int)(25 * scale), (int)(mid + 15 * scale)).ToArgb() ==
                        Color.Magenta.ToArgb())
                        throw new Exception("Icon crossed row");
                }
                Check(true, "11 scrolled icon rows at " + scale * 100 + "%");
            }
        }
        Check(Catalog.Unique(new[] { "Firefox - Copy.lnk", "firefox (2).lnk", "Firefox.lnk" }).Single() ==
                  "Firefox.lnk",
              "prefer original shortcut");
        Check(Catalog.Unique(new[] { "Zen.lnk", "Zen Private Browsing.lnk", "Zen - Copy (2).lnk" }).Count() ==
                  2,
              "preserve private shortcut");
        Check(Catalog.Label("Spotify Music") == "Spotify", "unify Store Spotify");
        Check(Catalog.Label("Visual Studio Code (Insiders)") == "Visual Studio Code (Insiders)",
              "keep distinct editions");
        var catalog = new[] { "Firefox", "Spotify", "Discord", "Visual Studio Code" }
                          .Select(n => new Entry(n, null, "□", "Application"))
                          .ToList();
        foreach (var pair in new Dictionary<string, string> { { "fireofx", "Firefox" },
                                                              { "spotfy", "Spotify" },
                                                              { "discrod", "Discord" },
                                                              { "firwfox", "Firefox" },
                                                              { "spootify", "Spotify" },
                                                              { "visaul", "Visual Studio Code" } })
            Check(Search.Rank(catalog, pair.Key, usage, cfg).First().Name == pair.Value, "typo " + pair.Key);
        Check(Catalog.Typo("x", "Xy") < 0 && Catalog.Typo("xxxxyyyy", "Spotify") < 0,
              "avoid unrelated suggestions");
        Check(Catalog.SameApp("Visual Studio Code", "Code", "Core.cs"), "process match");
        Check(Catalog.SameApp("Zen Browser", "zen", "Home"), "browser match");
        Check(!Catalog.SameApp("Zen Private Browsing", "zen", "Home"), "private launch distinct");
        Check(Catalog.SpotifyUri("Radiohead & Björk") == "spotify:search:Radiohead%20%26%20Bj%C3%B6rk",
              "native Spotify search");
        Check(Catalog.SpotifyWeb("A+B") == "https://open.spotify.com/search/A%2BB", "web fallback");
        Check(Catalog.SpotifyUri("") == "spotify:", "open desktop");
        var now = new DateTime(2026, 12, 19, 23, 55, 0, DateTimeKind.Utc);
        var reminder = BearReminder.Parse("!remind 15m", now);
        Check(reminder.Confirmation("!remind 15m")=="Timer · 15m" && reminder.Message=="15m timer finished","start and end use separate messages");
        Check(BearReminder.Parse("!remind 10s Water",now).Confirmation("!remind 10s Water")=="Water","named reminder confirmation");
        Check(reminder.Due == now.AddMinutes(15).Ticks && reminder.Message == "15m timer finished",
              "plain 15m across midnight");
        Check(BearReminder.Parse("!remind 1h Drink water", now).Message == "Drink water", "message");
        Check(BearReminder.Parse("!remind 10S", now).Due == now.AddSeconds(10).Ticks, "seconds");
        Check(BearReminder.Parse("!remind 2 d", now).Due == now.AddDays(2).Ticks, "days");
        Check(new[] { "!remind", "!remind 15", "!remind 0m", "!remind 99999999d", "!remind -2s",
                      "!remind 1hour" }
                  .All(q => BearReminder.Parse(q, now) == null),
              "invalid times rejected");
        Check(serializer.Deserialize<List<BearReminder>>(serializer.Serialize(new[] { reminder }))[0].Due ==
                  reminder.Due,
              "restore pending reminders");
        Check(Metrics.Cpu(250, 1000) == 75 && Metrics.Cpu(0, 0) == 0 && Metrics.Cpu(1000, 1000) == 0,
              "CPU samples");
        Check(Metrics.Rows(true, true, 77) == 0 && Metrics.Rows(true, false, 18) == 6 &&
                  Metrics.Rows(true, false, 1) == 1 && Metrics.Rows(false, true, 77) == 11,
              "compact row count");
        var saved = serializer.Deserialize<Options>("{\"History\":true}");
        Check(saved.Indicators && saved.IconPack == "Native" && saved.History && !saved.Compact,
              "old settings");
        using (var img = new Bitmap(240, 120))
        {
            img.SetPixel(128, 45, Color.Crimson);
            var clip = ClipItem.FromImage(img);
            Check(clip.Thumb.Width == 48 && clip.Thumb.Height == 24, "image thumbnail");
            using (var ms = new System.IO.MemoryStream(clip.Png)) using (var restored = new Bitmap(ms)) Check(
                restored.GetPixel(128, 45).ToArgb() == Color.Crimson.ToArgb(), "lossless image restore");
            clip.Release();
            Check(clip.Png == null && clip.Thumb == null, "release image");
        }
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 3f, 3.5f, 4f })
        {
            using (var a = new PanelArt("DejaVu Sans Mono", scale))
            {
                a.VisibleRows = 0;
                Check(a.PanelHeight == 54, "collapsed at " + scale);
                a.VisibleRows = 3;
                var samples =
                    new List<Entry> { new Entry("Firefox", null, "F", "Application") { Running = true },
                                      new Entry("Spotify", null, "S", "Application"),
                                      new Entry("Discord", null, "D", "Application") };
                foreach (string pack in new[] { "Native", "Mono", "Tiles" })
                {
                    a.Pack = pack;
                    using (var bm = new Bitmap(
                               (int)Math.Round(750 * scale),
                               (int)Math.Round(a.PanelHeight * scale))) using (var g = Graphics.FromImage(bm))
                    {
                        a.Draw(g, samples, 1, 0, "", true);
                        Check(bm.GetPixel((int)(635 * scale), (int)(67 * scale)).ToArgb() == Theme.Current.Accent.ToArgb() &&
                                  bm.GetPixel((int)(635 * scale), (int)(101 * scale)).ToArgb() == Theme.Current.Selection.ToArgb(),
                              "running dot " + pack + " " + scale);
                    }
                }
            }
        }
        Check(!new Options().AIEnabled && !saved.AIEnabled, "AI off for clean installs and upgrades");
        Check(CloudProvider.All.Length == 4 &&
                  CloudProvider.All.All(x => new Uri(x.Endpoint).Scheme == "https" &&
                                             x.Endpoint.EndsWith("/chat/completions")),
              "fixed provider HTTPS endpoints");
        Check(CloudProvider.Get("https://invalid.example") == null, "reject arbitrary endpoints");
        Check(BearCloud.Command(":ai question") == ":ai" && BearCloud.Command("!AI x") == "!ai" &&
                  BearCloud.Command("!ask") == "!ask",
              "AI commands");
        Check(BearCloud.Command("!summarize") == "!summarise" && BearCloud.Command("!fix") == "!fix",
              "clipboard aliases");
        Check(BearCloud.Command("!remind 15m") == null && BearCloud.Command(":yt cats") == null,
              "other commands unaffected");
        string strange = "hello\r\n\"test\" · বাংলা";
        var turns = new List<BearCloud.Turn> { new BearCloud.Turn("user", strange) };
        var body = BearCloud.Body("example", turns);
        var obj = serializer.Deserialize<Dictionary<string, object>>(body);
        Check((bool)obj["stream"] && obj.Count == 3 && body.Contains("hello") && !body.Contains("APIKey"),
              "streamed JSON request");
        var token = System.Threading.CancellationToken.None;
        bool blocked = false;
        try
        {
            BearCloud.Send(false, null, "", turns,
                           x =>
                           {},
                           token);
        }
        catch (InvalidOperationException ex)
        {
            blocked = ex.Message.Contains("off");
        }
        Check(blocked, "disabled request rejected before key access");
        string stream = ": ping\n\ndata: {\"choices\":[{\"delta\":{\"role\":\"assistant\"}}]}\n\ndata: " +
                        "{\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}\n\ndata: " +
                        "{\"choices\":[{\"delta\":{\"content\":\" 🐻\"}}]}\n\ndata: [DONE]\n";
        string answer = "";
        BearCloud.Parse(new System.IO.StringReader(stream), s => answer += s, token);
        Check(answer == "Hello 🐻", "SSE deltas and keepalive");
        string plain = "";
        BearCloud.Parse(new System.IO.StringReader("{\"choices\":[{\"message\":{\"content\":\"Hi\"}}]}"),
                        s => plain += s, token);
        Check(plain == "Hi", "single JSON response");
        using (var cts = new System.Threading.CancellationTokenSource())
        {
            bool stopped = false;
            int chunks = 0;
            try
            {
                BearCloud.Parse(new System.IO.StringReader(stream),
                                s =>
                                {
                                    chunks++;
                                    cts.Cancel();
                                },
                                cts.Token);
            }
            catch (OperationCanceledException)
            {
                stopped = true;
            }
            Check(stopped && chunks == 1, "cancel during streaming");
            bool skipped = false;
            try
            {
                BearCloud.Send(true, CloudProvider.All[0], "demo", turns,
                               s =>
                               {},
                               cts.Token);
            }
            catch (OperationCanceledException)
            {
                skipped = true;
            }
            Check(skipped, "cancel before credentials and network");
        }
        foreach (string sample in new[] { "data: [DONE]", "data: {\"error\":{\"message\":\"sensitive\"}}",
                                          stream.Split(new[] { "data: [DONE]" },
                                                       StringSplitOptions.None)[0] })
        {
            bool rejected = false;
            try
            {
                BearCloud.Parse(new System.IO.StringReader(sample),
                                s =>
                                {},
                                token);
            }
            catch (System.IO.InvalidDataException ex)
            {
                rejected = !ex.Message.Contains("sensitive");
            }
            Check(rejected, "incomplete, empty or error stream");
        }
        Check(BearCloud.Failure(429).Contains("quota") && BearCloud.Failure(401).Contains("denied"),
              "provider errors");
        Check(new Options().LocalAI && saved.LocalAI, "local by default");
        var upgrade = serializer.Deserialize<Options>("{\"AIEnabled\":true,\"AIProvider\":\"OpenAI\"}");
        Check(upgrade.LocalAI && upgrade.EngineName() == "Local / qwen2.5:0.5b", "upgrades default to local");
        var req = LocalModel.Request("chat");
        Check(req.RequestUri.AbsoluteUri == "http://127.0.0.1:11434/api/chat" && !req.AllowAutoRedirect &&
                  req.Proxy == null && req.Headers["Authorization"] == null,
              "local only with no credentials");
        var localJson = serializer.Deserialize<Dictionary<string, object>>(LocalModel.Body(turns));
        Check(localJson["model"].ToString() == "qwen2.5:0.5b" && (int)localJson["keep_alive"] == 0,
              "Qwen auto-unload");
        Check(LocalModel.Body(turns, "llama3.2:1b").Contains("llama3.2:1b"), "custom model request");
        Check(!LocalModel.ValidName("foo & bar") && LocalModel.ValidName("gemma3:1b"), "model name validation");
        var localPrefs=new Options{OllamaModel="llama3.2:3b",AIModel="cloud-only"};
        var roundTrip=serializer.Deserialize<Options>(serializer.Serialize(localPrefs));
        Check(roundTrip.SelectedModel()=="llama3.2:3b" && roundTrip.AIModel=="cloud-only","independent model settings");
        Check(roundTrip.EngineName().Contains("llama3.2:3b"),"current model label");
        Check(LocalModel.ParseInstalled("{\"models\":[]}").Length==0,"no invented installed models");
        var models=LocalModel.ParseInstalled("{\"models\":[{\"name\":\"team/model:q4\"},null,{\"name\":\"team/model:q4\"},{\"name\":\"bad name\"}]}");
        Check(models.Length==1 && models[0]=="team/model:q4","filter installed list");
        Check(!LocalModel.ValidName("http://wrong")&&!LocalModel.ValidName("a/../b")&&!LocalModel.ValidName("--help"),"invalid model identifiers");
        Check(LocalModel.ValidName("localhost:5000/user/llama:3b-q4_K_M"),"registry and quantization tag");
        var entry=new Entry("Browser",null,"","Application");
        var emptyStats=new Dictionary<string,Hit>();
        Check(Search.Rank(new[]{entry},"browsre",emptyStats,localPrefs).Count==1,"cached typo");
        entry.Name="Studio";
        Check(Search.Rank(new[]{entry},"browsre",emptyStats,localPrefs).Count==0,"invalidate renamed entry");
        Check(Catalog.Typo(new string('a',40),new string('a',42))>=0,"maximal edit buffer");
        var many = Enumerable.Range(0, 13)
                       .Select(i => new BearCloud.Turn(i % 2 == 0 ? "user" : "assistant", "msg" + i))
                       .ToList();
        var trimmed = LocalModel.Body(many);
        Check(!trimmed.Contains("msg0") && trimmed.Contains("msg12") && many.Count == 13,
              "short local context");
        bool disabledLocal = false;
        try
        {
            LocalModel.Send(false, turns,
                            x =>
                            {},
                            token);
        }
        catch (InvalidOperationException)
        {
            disabledLocal = true;
        }
        Check(disabledLocal, "disable local inference");
        string chunksLocal = "{\"message\":{\"content\":\"hello\"},\"done\":false}\n{\"message\":{" +
                             "\"content\":\" bear\"},\"done\":true}\n";
        string resultLocal = "";
        LocalModel.Read(new System.IO.StringReader(chunksLocal), t => resultLocal += t, token);
        Check(resultLocal == "hello bear", "Ollama streamed response");
        bool localCancelled = false;
        using (var localToken = new System.Threading.CancellationTokenSource())
        {
            try
            {
                LocalModel.Read(new System.IO.StringReader(chunksLocal), t => localToken.Cancel(),
                                localToken.Token);
            }
            catch (OperationCanceledException)
            {
                localCancelled = true;
            }
        }
        Check(localCancelled, "local cancellation");
        bool noFallback = false;
        try
        {
            LocalModel.Read(new System.IO.StringReader("{\"error\":\"model missing\"}"),
                            s =>
                            {},
                            token);
        }
        catch (System.IO.InvalidDataException)
        {
            noFallback = true;
        }
        Check(noFallback, "missing model fails locally");
        bool overLimit = false;
        try
        {
            LocalModel.Body(new List<BearCloud.Turn> { new BearCloud.Turn("user", new string('x', 4801)) });
        }
        catch (System.IO.InvalidDataException)
        {
            overLimit = true;
        }
        Check(overLimit, "long input warning");
        using (var look = new ChatArt())
        {
            Check(look.Hit(718, 33) == 10, "menu button");
            Check(look.Hit(708, 452) == -1, "disabled send when empty");
            look.Ready = true;
            Check(look.Hit(708, 452) == 7, "send hit area");
            look.Ready = false;
            look.Busy = true;
            Check(look.Hit(708, 452) == 7, "stop while streaming");
            look.Busy = false;
            look.Focused = true;
            look.Focus = 1;
            Check(look.Hit(708, 400) == -1, "transcript click never sends");
            look.HasReply = true;
            Check(look.Hit(630, 30) == 9, "copy from chat header");
            Check(look.Divider == ChatArt.H - 66, "bottom composer");
            Check(ChatArt.Ease(0) == 0 && ChatArt.Ease(1) == 1 && ChatArt.Ease(.5) > .5, "ease endpoints");
            foreach (float factor in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 3f, 3.5f, 4f })
            {
                using (var canvas = new Bitmap(
                           (int)Math.Round(ChatArt.W * factor),
                           (int)Math.Round(ChatArt.H * factor))) using (var graphics =
                                                                            Graphics.FromImage(canvas))
                {
                    graphics.ScaleTransform(factor, factor);
                    look.Empty = true;
                    look.Busy = false;

                    look.Draw(graphics);
                    Check(canvas.GetPixel((int)(400 * factor), (int)(34 * factor)).ToArgb() ==
                              Color.Black.ToArgb(),
                          "black bar " + factor);
                    look.Empty = false;
                    look.Busy = true;

                    look.Time = .5;
                    look.Draw(graphics);
                    Check(canvas.GetPixel((int)(400 * factor), (int)(180 * factor)).ToArgb() ==
                              Color.Black.ToArgb(),
                          "black reply " + factor);
                }
            }
        }
        Check(ChatText.Draft("") == "", "blank Tab draft");
        Check(ChatText.Draft("  how does this work?") == "  how does this work?", "search to chat");
        Check(ChatText.Draft("!ai hello") == "hello", "omit AI prefix");
        Check(ChatText.Draft(":AI  hello") == "hello", "alternate prefix");
        Check(ChatText.Draft("!ask") == "", "blank ask");
        Check(ChatText.Draft("!fix hello") == "!fix hello", "Tab doesn't trigger clipboard tools");
        string raw = "**bold**\n# title\n```cs\n{ hello }\n```\n🐻\t  \\end";
        var buf = new System.Text.StringBuilder();
        int offset = 0;
        string received = "";
        foreach (char ch in raw)
        {
            buf.Append(ch);
            received += ChatText.Read(buf, ref offset, false);
            if (char.IsHighSurrogate(received[received.Length-1])) throw new Exception("split emoji");
        }
        Check(received == raw, "verbatim incremental reply");
        Check(ChatText.Read(buf, ref offset, true) == "", "no second rendering");
        buf.Append(" final fragment");
        Check(ChatText.Read(buf, ref offset, true) == " final fragment", "drain final burst");
        Check(ChatText.Read(buf, ref offset, false) == "", "late timer cannot duplicate final burst");
        buf.Clear(); offset = 0;
        buf.Append(raw);
        Check(ChatText.Read(buf, ref offset, true) == raw, "fast reply between ticks");
        var shortReply = new ChatScroll(100,300,0,300,24);
        Check(shortReply.Length == 0 && shortReply.Follow(false), "no thumb until overflow");
        var atEnd = new ChatScroll(900,300,600,300,24);
        Check(atEnd.Length == 100 && atEnd.Top == 200, "thumb at bottom");
        Check(atEnd.Follow(false) && !atEnd.Follow(true), "selection pauses follow");
        var reading = new ChatScroll(1000,300,350,300,24);
        Check(!reading.Follow(false) && reading.Position == 350, "respect manual scrolling");
        Check(reading.Target(reading.Top) == 350, "drag to middle");
        Check(reading.Target(-15) == 0 && reading.Target(400) == 700, "clamp drag");
        var huge = new ChatScroll(200000,300,199700,300,24);
        Check(huge.Length == 24 && huge.Target(276) == 199700, "long reply minimum thumb");
        int y = 0;
        for (int n = 0; n < 2000; n++)
        {
            var current = new ChatScroll(n,300,y,300,24);
            if (!current.Follow(false)) throw new Exception("lost follow");
            y = current.Limit;
        }
        Check(y == 1699, "continuous growth across overflow");
        Check(Theme.Current.Background.ToArgb() == Color.Black.ToArgb() &&
              Theme.Current.Accent.ToArgb() == Color.FromArgb(135,176,148).ToArgb(), "Sage palette");
        Check(serializer.Deserialize<Options>("{}").ThemeFile == "Sage.css", "old settings get Sage");
        Check(serializer.Deserialize<Options>(serializer.Serialize(new Options { ThemeFile="My theme.css" })).ThemeFile
              == "My theme.css", "save chosen filename");
        Check(Theme.Parse("/*test*/ :root { --accent: #abc }").Accent.ToArgb() ==
              Color.FromArgb(170,187,204).ToArgb(), "CSS comments, shorthand, defaults");
        Check(Theme.Parse(":root { --accent: #aaa; --accent:#ddd; }").Accent.R == 221, "last CSS declaration");
        foreach (var bad in new [] { ":root{}", ":root{--accent:#ggg}", ":root{--text:#000}", ":root{--background:#fff}",
                                      "@import url(foo);", ":root{--other:#eee}", ":root{--text:#999;--border:}" })
        {
            bool failed = false;
            try { Theme.Parse(bad); } catch (FormatException) { failed = true; }
            Check(failed, "reject invalid theme " + bad);
        }
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Theme.Seed(dir);
            Check(System.IO.Directory.GetFiles(dir).Length == Theme.Presets.Count && Theme.Presets.Keys.All(n=>System.IO.File.Exists(System.IO.Path.Combine(dir,n))), "seed all CSS themes");
            var file = System.IO.Path.Combine(dir, "Sage.css");
            System.IO.File.WriteAllText(file, ":root { --accent: #abc; }");
            Theme.Seed(dir);
            Check(Theme.Parse(Theme.Read(dir,"Sage.css")).Accent.G == 187, "edited preset survives startup");
            Check(Theme.Import(dir,file) == "Sage (2).css" && Theme.Import(dir,file) == "Sage (3).css",
                  "duplicate imports keep both files");
            bool rejected = false;
            try { Theme.Read(dir, "../x.css"); } catch (FormatException) { rejected = true; }
            Check(rejected, "theme confined to folder");
            System.IO.File.WriteAllText(file,"invalid");
            rejected = false;
            try { Theme.Import(dir,file); } catch (FormatException) { rejected = true; }
            Check(rejected && System.IO.Directory.GetFiles(dir).Length == Theme.Presets.Count+2, "reject broken imports without copying");
        }
        finally { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir,true); }
        using (var art = new PanelArt("DejaVu Sans Mono"))
        using (var bmp = new Bitmap(750,474))
        using (var gfx = Graphics.FromImage(bmp))
        {
            var rows = Theme.Presets.Select(x => new Entry(System.IO.Path.GetFileNameWithoutExtension(x.Key),
                null, "●", x.Key == Theme.DefaultName ? "Active" : "Theme") { Swatch=Theme.Parse(x.Value) }).ToList();
            rows.Add(new Entry("Import CSS file",null,"+","Add"));
            rows.Add(new Entry("Open themes folder",null,"▣","Folder"));
            rows.Add(new Entry("Reload themes",null,"↻","Refresh"));
            art.VisibleRows = rows.Count;
            foreach (var row in rows.Take(Theme.Presets.Count))
            {
                Theme.Current = row.Swatch;
                art.Draw(gfx, rows, 0,0,"themes",false);
                Check(bmp.GetPixel(400,60).ToArgb() == row.Swatch.Selection.ToArgb() &&
                      art.Accent == row.Swatch.Accent && ChatArt.Text == row.Swatch.Text, "switch " + row.Name);
            }
            Theme.Current = Theme.Parse(":root { --background: #101315; }");
            art.Draw(gfx,rows,0,0,"themes",false);
            Check(bmp.GetPixel(400,40).ToArgb() == ChatArt.Bg.ToArgb() && ChatArt.Bg.R == 16, "custom background");
            Theme.Current = rows[0].Swatch;
        }
        FontChecks();
        ReleaseTests();
        CalendarChecks();
        PreferencesTests();
        GuideChecks();
        ExtensionTests();
        Console.WriteLine(count + " checks passed");
    }
}
