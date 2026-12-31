using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class GuideItem
{
    public string Id, Group, Command, Help, Example, Key, Alias;
    public Entry Target;
    public bool IsShortcut;
    public string Label { get { return (Example.Length==0?Command:Example)+"  ·  "+Help+
        (String.IsNullOrWhiteSpace(Alias)?"":"  ·  "+Alias); } }
}

internal static class Keybinds
{
    // The launcher catalog supplies real bindings. Add examples for commands parsed only at query time.
    const string Commands=@"Raybear|keybinds|Browse commands and shortcuts
Raybear|raybear:quicklinks|Manage website shortcuts
Raybear|raybear:updates|Check for signed releases
Raybear|raybear:settings|Open settings and About
Raybear|raybear:extensions|Manage connections and extensions
Raybear|raybear:refresh|Refresh the app index
Raybear|raybear:quit|Quit Raybear
Appearance|appearance:compact|Toggle the compact search bar
Appearance|appearance:icons|Choose Native, Mono or Tiles
Appearance|appearance:themes|Import, reload or select a CSS theme
Appearance|appearance:effects|Transparency, Acrylic or Mica
Appearance|appearance:running|Toggle running app indicators
Calendar|!todo|Create an event today|!todo Study 9-13
Calendar|!todo|Schedule for tomorrow|!todo tomorrow Gym 17:30-18:30
Calendar|!todo|Schedule by date|!todo YYYY-MM-DD Title 9-13
Calendar|!today|Today’s events
Calendar|!tomorrow|Tomorrow’s events
Calendar|!week|Next seven days
Calendar|!today|Filter today’s events|!today study
Calendar|!tomorrow|Filter tomorrow’s events|!tomorrow gym
Calendar|!week|Filter this seven-day period|!week exam
Calendar|!agenda|Browse, edit or delete events
Calendar|!agenda|Search the next 90 days|!agenda exam
Calendar|!free|Open slots today, 09:00–21:00
Calendar|!free|Explicitly select today|!free today
Calendar|!free|Open slots tomorrow|!free tomorrow
Calendar|!free|Open slots by date|!free YYYY-MM-DD
Obsidian|!note|Create a Markdown note|!note Title
Obsidian|!note|Save a note with text|!note Title | Your text
Obsidian|!notes|Browse vault notes
Obsidian|!notes|Search note titles|!notes Physics
Obsidian|!daily|Open today’s daily journal
Obsidian|!find|Search paths, tags and text|!find physics
Obsidian|!blog|Create a blog draft|!blog Title
Obsidian|!clip|Save clipboard text to Inbox
Obsidian|!inbox|Browse Inbox
Obsidian|!recent|Recently changed notes
Obsidian|!drafts|Browse drafts
Obsidian|!random|Pick a random note
Obsidian|!obsidian|Open vault
Obsidian|!sync|Review Git sync in Obsidian
Obsidian|!publish|Open JEFFNET dashboard
Obsidian|!theatron|Capture a YouTube link
Obsidian|!bibliotheca|Capture an article link
Spotify|!spotify|Search in the app|!spotify Radiohead
Spotify|!play|Search tracks or play in background|!play Reckoner
Spotify|!song|Alternate track search|!song Reckoner
Spotify|!album|Search albums|!album In Rainbows
Spotify|!playlist|Search playlists|!playlist Study
Spotify|:spotify|Search music|:spotify Radiohead
Spotify|spotify|Open the Spotify client
Spotify|spotify|Search in Spotify|spotify Radiohead
Spotify|play|Search without starting playback|play Radiohead
Media|media:play_pause|Play or pause
Media|media:next|Next track
Media|media:previous|Previous track
Clipboard|clipboard:history|Browse text and images
Clipboard|clipboard:toggle|Turn recording on or off
Clipboard|clipboard:images|Toggle image capture
Clipboard|clipboard:clear|Clear clipboard history
System|!mic|Toggle microphone
Pomodoro|!pomo|Start focus or manage timer
Pomodoro|!focus|Start a custom session|!focus 50m 10m
Pomodoro|!pomo|Focus, short break, long break|!pomo 25m 5m 15m
Pomodoro|!pomo|Four focus rounds with automatic breaks|!pomo auto
Pomodoro|!pomo|Custom automatic set|!pomo auto 50m 10m 20m
Pomodoro|!pomo|Pause timer|!pomo pause
Pomodoro|!pomo|Resume timer|!pomo resume
Pomodoro|!pomo|Show countdown|!pomo status
Pomodoro|!pomo|Stop and reset|!pomo stop
Reminders|!remind|Timer in seconds|!remind 10s
Reminders|!remind|Minutes and a message|!remind 15m Take a break
Reminders|!remind|Hours and a message|!remind 1h Check export
Reminders|!remind|Days and a message|!remind 1d Review notes
Reminders|reminders:list|Browse or cancel reminders
AI|ai:setup|Set up local Ollama and choose model
AI|ai:settings|Choose a provider, model and key
AI|ai:toggle|Turn AI on or off
AI|ai:local|Switch to selected local model
AI|!ai|Open chat or add a question
AI|!ask|Ask a question|!ask Explain gravity
AI|:ai|Ask from search|:ai Explain gravity
AI|!fix|Correct grammar and spelling
AI|!rewrite|Rewrite text
AI|!summarise|Summarise text
AI|!summarize|Summarize text
AI|!translate|Translate text to English
AI|!code|Explain code
AI|!email|Draft an email
Files|files:search|Search desktop, documents and downloads
Files|files:recent|Recent files
Files|files:downloads|Browse Downloads
Tools|screenshot:area|Snip a screen region
Tools|Pick Color|Copy a screen pixel as HEX
Tools|Color History|Browse sampled colors
Tools|symbols:emoji|Emoji, symbols and Unicode codes
Tools|symbols:windows|Windows emoji picker
Tools|transcribe:dictate|Windows voice typing
Tools|caffeine:toggle|Keep screen awake or restore sleep
Tools|!caffeine|Toggle, on, off, status or set a duration|!caffeine 25m
Tools|(75+25)*1.18|Calculator · Enter copies answer
Tools|15%*750|Percentage calculation
Web|https://example.com|Open a website or domain
Windows|windows:switch|Switch open or minimized windows
Windows|windows:procs|Browse processes
Windows|windows:ports|Local TCP listeners
Windows|windows:explorer|Open File Explorer
Windows|windows:task manager|Open Task Manager
Windows|windows:settings|Windows Settings
Windows|windows:display|Display settings
Windows|windows:startup|Startup apps
Windows|windows:battery|Battery settings
Windows|windows:updates|Windows Update
Windows|apps:uninstall|Manage installed apps
Windows|audio:output|Sound settings
Windows|bluetooth:devices|Bluetooth devices
Windows|wifi:join|Wi-Fi settings
System|sys:cpu|Live CPU usage
System|sys:lock|Lock Windows immediately
System|sys:sleep|Request sleep
System|sys:shutdown|Shut down Windows
System|sys:restart|Restart Windows";

    const string Keys=@"Launcher|Ctrl+P|Pin or unpin an app or command
Launcher|Ctrl+I|Toggle inline preview
Launcher|Up / Down|Move through results
Launcher|Page Up / Page Down|Jump a page
Launcher|Enter|Run the selected result
Launcher|Esc|Go back or hide Raybear
Launcher|Backspace|Go back from an empty field
Launcher|Tab|Move your search into AI chat
Launcher|Ctrl+,|Open settings
Launcher|Ctrl+Tab|Switch windows
Launcher|Ctrl+Enter|Launch a fresh app instance
Launcher|Ctrl+K|Actions for the selected result
Launcher|Right-click|Show result actions
Launcher|Ctrl+Shift+A|Edit aliases for the selected app or command
Launcher|Ctrl+B|Assign a global hotkey
Launcher|Ctrl+C|Copy selected text or result
Launcher|Ctrl+X|Installed-app settings for an app
Binding|Ctrl or Alt + key|Set shortcut, optionally add Shift
Binding|Delete|Remove a custom hotkey
Binding|Esc|Cancel hotkey assignment
Clipboard|Enter|Paste in previous window
Clipboard|Ctrl+C|Copy without pasting
AI chat|Enter|Send draft
AI chat|Ctrl+Enter|Send draft
AI chat|Shift+Enter|Insert line break
AI chat|Ctrl+K|Chat actions
AI chat|Ctrl+1|Prepare a rewrite in blank chat
AI chat|Ctrl+2|Prepare a summary in blank chat
AI chat|Ctrl+3|Prepare a code explanation
AI chat|Ctrl+Shift+C|Copy last completed answer
AI chat|Ctrl+N|Clear chat and draft
AI chat|Ctrl+,|Open AI settings
AI chat|Esc|Stop generation or close chat
Symbols|U+1F680|Enter a Unicode code in symbols:emoji
Color|Esc|Cancel the eyedropper
Guide|Enter|Load an example or copy a key
Guide|Ctrl+C|Copy the highlighted command or shortcut
Guide|Ctrl+D|Hide or restore a command in search
Guide|Ctrl+B|Bind a catalog entry from the guide
Settings|Command prefix|Replace ! with your own prefix
Settings|Features|Choose search and command groups
Settings|About Raybear|Open the project page
Settings|Launch at sign-in|Fast, Standard or Off
Settings|Edit settings.json|Edit shortcuts, aliases and links
Settings|Open data folder|View local settings and data
Settings|Reset usage ranking|Clear search ranking history
Settings|Restart after editing|Reload the configuration
Tray|Open Raybear|Show launcher from tray
Tray|Restart|Restart Raybear
Actions|Open|Open selected result
Actions|Copy|Copy selected result
Actions|Clear history|Clear the clipboard list
AI chat|Turn AI off|Disable AI through chat actions
AI chat|Text tools|Append text or preview clipboard
Reminders|Cancel reminder|Select one in reminders:list
Processes|Enter|Copy process ID
Ports|Enter|Copy listener address
Symbols|Enter|Paste selected symbol
Windows|Enter|Focus selected window in windows:switch
Actions|Show in Explorer|Locate the selected file
Actions|Launch again|Request another app instance
Actions|Set Hotkey|Assign a global shortcut
Actions|Manage installed apps|Open Windows app settings
Themes|Import CSS file|Add a theme from disk
Themes|Open themes folder|Find your palette files
Themes|Reload themes|Refresh CSS changes
Extensions|All extensions|Enable or disable all integrations
Calendar|Connect or reconnect|Select Google Desktop JSON
Calendar|Enable or disable|Pause Calendar access
Calendar|Cancel current request|Stop the pending request
Calendar|Open Google Calendar|Visit Calendar in your browser
Calendar|Setup|Open Google Cloud clients
Calendar|Google account permissions|Manage account access
Calendar|Remove Google Calendar|Delete local connection and keep events
Calendar|Edit event|Select an event in !agenda
Calendar|Delete event|Select an event and confirm
Obsidian|Choose vault|Select an Obsidian vault folder
Obsidian|Enable or disable|Switch the vault integration
Obsidian|Remove vault|Disconnect and keep notes
Spotify|Connect or reconnect|Enable in-app results
Spotify|Enable or disable|Switch Spotify search
Spotify|Cancel Spotify request|Stop an active search
Spotify|Developer dashboard|Manage Spotify apps
Spotify|Remove connection|Disconnect and disable Spotify";

    public static List<Entry> Filter(IEnumerable<Entry> entries,string query)
    {
        if(String.IsNullOrWhiteSpace(query))return entries.ToList();
        var words=query.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        var matches=entries.Where(e=>words.All(w=>(e.Name+" "+e.Tags).IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0))
            .OrderByDescending(e=>String.Equals(e.Kind,query,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(e=>e.Name.StartsWith(query,StringComparison.OrdinalIgnoreCase)).ToList();
        if(matches.Count>0 || query.Length<3)return matches;
        return entries.Where(e=>Search.Score(query,e.Name)>=0).ToList();
    }
    static IEnumerable<string[]> Lines(string block)
    {
        return block.Split('\n').Select(line=>line.TrimEnd('\r').Split(new[]{'|'},4));
    }
    public static List<GuideItem> Build(IEnumerable<Entry> catalog,Options options,string launcher,bool clipboard)
    {
        var rows=new List<GuideItem>();
        var byName=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        var covered=new HashSet<Entry>();
        foreach(var e in catalog) if(e.Kind=="Command")byName[(e.CommandId??e.Name).Split(new[]{"  ·  "},StringSplitOptions.None)[0]]=e;
        Action<string,string,string> key=(group,name,help)=>rows.Add(new GuideItem{
            Group=group,Command=name,Help=help,Example="",Key="",IsShortcut=true});
        key("Global",launcher,"Toggle Raybear");
        key("Global",options.ClipboardKey,clipboard?"Open clipboard history":options.Minimal && !options.History?"Clipboard history off":"Clipboard shortcut unavailable");
        foreach(var r in Lines(Keys)) key(r[0],r[1],r[2]);
        Action<string,string,string,string,Entry> add=(group,command,help,example,target)=>{
            if(target==null)byName.TryGetValue(command,out target);
            string alias="";
            if(target!=null){covered.Add(target);options.Aliases.TryGetValue(target.Id,out alias);}
            rows.Add(new GuideItem{Group=group,Command=command,Help=help,Example=example,Target=target,
                Key=target==null?"":target.Key,Alias=alias});
        };
        foreach(var r in Lines(Commands))add(r[0],r[1],r[2],r.Length==4?r[3]:"",null);
        var names=new Dictionary<string,string>{{":g","Google"},{":yt","YouTube"},{":gh","GitHub"},{":syn","Synonyms"},{":dict","Dictionary"}};
        foreach(var pair in options.Links){
            if(BearCloud.Command(pair.Key)!=null || pair.Key.Equals(":spotify",StringComparison.OrdinalIgnoreCase))continue;
            string site;
            add("Web",pair.Key,names.TryGetValue(pair.Key,out site)?site+" search":"Custom web search",pair.Key+" search term",null);
        }
        if(options.QuicklinksEnabled){
            add("Quicklinks","!add","Create a website shortcut","!add blog https://example.com",null);
            foreach(var link in options.Quicklinks)
                add("Quicklinks","!"+link.Name,new Uri(link.Url).Host,"",catalog.FirstOrDefault(x=>x.Id==link.Id));
        }
        foreach(var e in catalog){
            if(covered.Contains(e))continue;
            if(e.Kind=="Command")add("Command",e.Name,e.Tags,"",e);
            else if(!String.IsNullOrEmpty(e.Key) || options.Aliases.ContainsKey(e.Id))
                add("Your apps",e.Name,"App shortcut or alias","",e);
        }
        foreach(var item in rows){
            if(item.IsShortcut)continue;
            item.Id=item.Command;
            if(options.IsRoute(item.Id) && item.Group!="Quicklinks")
                item.Alias=String.Join(", ",Options.Names(options.AliasText(item.Id,true)).Select(n=>options.Prefix+n));
            item.Command=options.Display(item.Command);
            item.Example=options.Display(item.Example);
            item.Help=item.Help.Replace("!agenda",options.Prefix+"agenda");
        }
        return rows;
    }
}
