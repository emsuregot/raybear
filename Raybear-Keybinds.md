# Raybear 0.21.8 · Keybinds

## Smart search

Press **Alt+Space**, type **settings** and open **Smart search**. New profiles start with learning, indexing and previews off. Existing ranking preferences carry over.

| Shortcut or example | What it does |
| --- | --- |
| Ctrl+P | Pin or unpin the selected app or command. Pinned matches appear first. Press Down in an empty compact launcher to expand it. |
| Ctrl+I | Preview a local file or folder when inline previews are enabled. Esc returns to results. Enter opens the item. |
| file: report | Find a file by name. |
| folder: projects | Find a folder by name. |
| in: river | Search inside .txt, .md and .markdown files for two or more characters. |
| recent: | List available files from Windows Recent Items. |
| bm: github | Match bookmark titles and web addresses from the browsers you enable. |

On a new profile, press **Ctrl+,** in Raybear to enable the features you want. Under **Command prefix**, choose a symbol or type your own, then press Enter. With a dot prefix, use `.todo` wherever this guide shows `!todo`. Open `keybinds` to see your actual prefix. Ctrl+D hides or restores a command in search.

Open Raybear with **Alt+Space**, type `keybinds` and press **Enter**. You can also open **Settings → Keybinds**. Search by command, category, key combination or description. Try `calendar`, `!note`, `Ctrl+` or `media`.

**Enter** loads a command for review. Replace the selected example text and press **Enter** again to run it. Shortcut and menu rows copy their labels. **Ctrl+C** copies a row when no text is selected. **Ctrl+B** assigns a shortcut when **Set Hotkey** appears. Press **Delete** during assignment to clear it.

This reference shows the defaults. The in-app guide also lists configured web searches, aliases and registered app shortcuts. Disabled extensions remain discoverable. AI text tools can take text after the command or preview clipboard text. Times use your local clock.

## Commands and examples

### Raybear

| Input or label | Action |
| --- | --- |
| `keybinds` | Browse commands and shortcuts |
| `raybear:settings` | Open settings and About |
| `raybear:extensions` | Manage connections and extensions |
| `raybear:refresh` | Refresh the app index |
| `raybear:quit` | Quit Raybear |

### Appearance

| Input or label | Action |
| --- | --- |
| `appearance:compact` | Toggle the compact search bar |
| `appearance:icons` | Choose Native, Mono or Tiles |
| `appearance:themes` | Import, reload or select a CSS theme |
| `appearance:effects` | Transparency, Acrylic or Mica |
| `appearance:running` | Toggle running app indicators |

### Calendar

| Input or label | Action |
| --- | --- |
| `!todo Study 9-13` | Create an event today |
| `!todo tomorrow Gym 17:30-18:30` | Schedule for tomorrow |
| `!todo YYYY-MM-DD Title 9-13` | Schedule by date |
| `!today` | Today’s events |
| `!tomorrow` | Tomorrow’s events |
| `!week` | Next seven days |
| `!today study` | Filter today’s events |
| `!tomorrow gym` | Filter tomorrow’s events |
| `!week exam` | Filter this seven-day period |
| `!agenda` | Browse, edit or delete events |
| `!agenda exam` | Search the next 90 days |
| `!free` | Open slots today, 09:00–21:00 |
| `!free today` | Explicitly select today |
| `!free tomorrow` | Open slots tomorrow |
| `!free YYYY-MM-DD` | Open slots by date |

### Obsidian

| Input or label | Action |
| --- | --- |
| `!note Title` | Create a Markdown note |
| `!note Title \| Your text` | Save a note with text |
| `!notes` | Browse vault notes |
| `!notes Physics` | Search note titles |
| `!daily` | Open today’s daily journal |

### Spotify

| Input or label | Action |
| --- | --- |
| `!spotify Radiohead` | Search in the app |
| `!play Reckoner` | Search tracks |
| `!song Reckoner` | Alternate track search |
| `!album In Rainbows` | Search albums |
| `!playlist Study` | Search playlists |
| `:spotify Radiohead` | Search music |
| `spotify` | Open the Spotify client |
| `spotify Radiohead` | Search in Spotify |
| `play Radiohead` | Search without starting playback |

### Media

| Input or label | Action |
| --- | --- |
| `media:play_pause` | Play or pause |
| `media:next` | Next track |
| `media:previous` | Previous track |

### Clipboard

| Input or label | Action |
| --- | --- |
| `clipboard:history` | Browse text and images |
| `clipboard:toggle` | Turn recording on or off |
| `clipboard:images` | Toggle image capture |
| `clipboard:clear` | Clear clipboard history |

### Reminders

| Input or label | Action |
| --- | --- |
| `!remind 10s` | Timer in seconds |
| `!remind 15m Take a break` | Minutes and a message |
| `!remind 1h Check export` | Hours and a message |
| `!remind 1d Review notes` | Days and a message |
| `reminders:list` | Browse or cancel reminders |

### AI

| Input or label | Action |
| --- | --- |
| `ai:setup` | Choose an Ollama model |
| `ai:settings` | Choose a provider, model and key |
| `ai:toggle` | Turn AI on or off |
| `ai:local` | Use the saved Ollama model |
| `!ai` | Open chat or add a question |
| `!ask Explain gravity` | Ask a question |
| `:ai Explain gravity` | Ask from search |
| `!fix` | Correct grammar and spelling |
| `!rewrite` | Rewrite text |
| `!summarise` | Summarise text |
| `!summarize` | Summarize text |
| `!translate` | Translate text to English |
| `!code` | Explain code |
| `!email` | Draft an email |

### Files

| Input or label | Action |
| --- | --- |
| `files:search` | Search desktop, documents and downloads |
| `files:recent` | Recent files |
| `files:downloads` | Browse Downloads |

### Tools

| Input or label | Action |
| --- | --- |
| `screenshot:area` | Snip a screen region |
| `Pick Color` | Copy a screen pixel as HEX |
| `Color History` | Browse sampled colors |
| `symbols:emoji` | Emoji, symbols and Unicode codes |
| `symbols:windows` | Windows emoji picker |
| `transcribe:dictate` | Windows voice typing |
| `caffeine:toggle` | Keep screen awake or restore sleep |
| `!caffeine` | Toggle or use on, off, status, 25m or 2h |
| `(75+25)*1.18` | Calculator · Enter copies answer |
| `15%*750` | Percentage calculation |

### Web

| Input or label | Action |
| --- | --- |
| `https://example.com` | Open a website or domain |
| `:g search term` | Google search |
| `:yt search term` | YouTube search |
| `:gh search term` | GitHub search |
| `:dict search term` | Inline meaning · ↑ ↓ browse · Ctrl+C copy |
| `:syn search term` | Synonyms search |

### Windows

| Input or label | Action |
| --- | --- |
| `windows:switch` | Switch open or minimized windows |
| `windows:procs` | Browse processes |
| `windows:ports` | Local TCP listeners |
| `windows:explorer` | Open File Explorer |
| `windows:task manager` | Open Task Manager |
| `windows:settings` | Windows Settings |
| `windows:display` | Display settings |
| `windows:startup` | Startup apps |
| `windows:battery` | Battery settings |
| `windows:updates` | Windows Update |
| `apps:uninstall` | Manage installed apps |
| `audio:output` | Sound settings |
| `bluetooth:devices` | Bluetooth devices |
| `wifi:join` | Wi-Fi settings |

### System

| Input or label | Action |
| --- | --- |
| `sys:cpu` | Live CPU usage |
| `sys:lock` | Lock Windows immediately |
| `sys:sleep` | Request sleep |
| `sys:shutdown` | Shut down Windows |
| `sys:restart` | Restart Windows |


## Shortcuts and menu actions

### Global

| Input or label | Action |
| --- | --- |
| `Alt+Space` | Open Raybear by default |
| `Ctrl+Shift+H` | Clipboard history by default |

### Launcher

| Input or label | Action |
| --- | --- |
| `Up / Down` | Move through results |
| `Page Up / Page Down` | Jump a page |
| `Enter` | Run the selected result |
| `Esc` | Go back or hide Raybear |
| `Backspace` | Go back from an empty field |
| `Tab` | Move your search into AI chat |
| `Ctrl+,` | Open settings |
| `Ctrl+Tab` | Switch windows |
| `Ctrl+Enter` | Launch a fresh app instance |
| `Ctrl+K` | Actions for the selected result |
| `Right-click` | Show result actions |
| `Ctrl+B` | Assign a global hotkey |
| `Ctrl+C` | Copy selected text or result |
| `Ctrl+X` | Installed-app settings for an app |

### Binding

| Input or label | Action |
| --- | --- |
| `Ctrl or Alt + key` | Set shortcut, optionally add Shift |
| `Delete` | Remove a custom hotkey |
| `Esc` | Cancel hotkey assignment |

### Clipboard

| Input or label | Action |
| --- | --- |
| `Enter` | Paste in previous window |
| `Ctrl+C` | Copy without pasting |

### AI chat

| Input or label | Action |
| --- | --- |
| `Enter` | Send draft |
| `Ctrl+Enter` | Send draft |
| `Shift+Enter` | Insert line break |
| `Ctrl+K` | Chat actions |
| `Ctrl+1` | Prepare a rewrite in blank chat |
| `Ctrl+2` | Prepare a summary in blank chat |
| `Ctrl+3` | Prepare a code explanation |
| `Ctrl+Shift+C` | Copy last completed answer |
| `Ctrl+N` | Clear chat and draft |
| `Ctrl+,` | Open AI settings |
| `Esc` | Stop generation or close chat |
| `Turn AI off` | Disable AI through chat actions |
| `Text tools` | Append text or preview clipboard |

### Symbols

| Input or label | Action |
| --- | --- |
| `U+1F680` | Enter a Unicode code in symbols:emoji |
| `Enter` | Paste selected symbol |

### Color

| Input or label | Action |
| --- | --- |
| `Esc` | Cancel the eyedropper |

### Guide

| Input or label | Action |
| --- | --- |
| `Enter` | Load an example or copy a key |
| `Ctrl+C` | Copy the highlighted command or shortcut |
| `Ctrl+D` | Hide or restore a command in search |
| `Ctrl+B` | Bind a catalog entry from the guide |

### Settings

| Input or label | Action |
| --- | --- |
| `Command prefix` | Replace ! with your own prefix |
| `Features` | Choose search and command groups |
| `About Raybear` | Open the project page |
| `Launch at sign-in` | Toggle automatic startup |
| `Edit settings.json` | Edit shortcuts, aliases and links |
| `Open data folder` | View local settings and data |
| `Reset usage ranking` | Clear search ranking history |
| `Restart after editing` | Reload the configuration |

### Tray

| Input or label | Action |
| --- | --- |
| `Open Raybear` | Show launcher from tray |
| `Restart` | Restart Raybear |

### Actions

| Input or label | Action |
| --- | --- |
| `Open` | Open selected result |
| `Copy` | Copy selected result |
| `Clear history` | Clear the clipboard list |
| `Show in Explorer` | Locate the selected file |
| `Launch again` | Request another app instance |
| `Set Hotkey` | Assign a global shortcut |
| `Manage installed apps` | Open Windows app settings |

### Reminders

| Input or label | Action |
| --- | --- |
| `Cancel reminder` | Select one in reminders:list |

### Processes

| Input or label | Action |
| --- | --- |
| `Enter` | Copy process ID |

### Ports

| Input or label | Action |
| --- | --- |
| `Enter` | Copy listener address |

### Windows

| Input or label | Action |
| --- | --- |
| `Enter` | Focus selected window in windows:switch |

### Themes

| Input or label | Action |
| --- | --- |
| `Import CSS file` | Add a theme from disk |
| `Open themes folder` | Find your palette files |
| `Reload themes` | Refresh CSS changes |

### Extensions

| Input or label | Action |
| --- | --- |
| `All extensions` | Enable or disable all integrations |

### Calendar

| Input or label | Action |
| --- | --- |
| `Connect or reconnect` | Select Google Desktop JSON |
| `Enable or disable` | Pause Calendar access |
| `Cancel current request` | Stop the pending request |
| `Open Google Calendar` | Visit Calendar in your browser |
| `Setup` | Open Google Cloud clients |
| `Google account permissions` | Manage account access |
| `Remove Google Calendar` | Delete local connection and keep events |
| `Edit event` | Select an event in !agenda |
| `Delete event` | Select an event and confirm |

### Obsidian

| Input or label | Action |
| --- | --- |
| `Choose vault` | Select an Obsidian vault folder |
| `Enable or disable` | Switch the vault integration |
| `Remove vault` | Disconnect and keep notes |

### Spotify

| Input or label | Action |
| --- | --- |
| `Connect or reconnect` | Enable in-app results |
| `Enable or disable` | Switch Spotify search |
| `Cancel Spotify request` | Stop an active search |
| `Developer dashboard` | Manage Spotify apps |
| `Remove connection` | Disconnect and disable Spotify |


## Website shortcuts and updates

| Input | Action |
| --- | --- |
| `raybear:quicklinks` | Enable or manage Quicklinks |
| `!add blog https://jeffnet.blog` | Save a website command when enabled |
| `!blog` | Open the saved website |
| `!add yt https://www.youtube.com/results?search_query={query}` | Save a search template |
| `!yt radiohead` | Open search results |
| `raybear:updates` | Manage update checks in a publisher build |

## Pomodoro

Enable Pomodoro in Features. Replace `!` with your command prefix.

| Command | Action |
|---|---|
| `!pomo` or `!focus` | Start a round or manage the active timer |
| `!pomo auto` | Four focus rounds, three short breaks, then one long break and stop |
| `!pomo auto 50m 10m 20m` | Customize automatic rounds |
| `!pomo 50m 10m 20m` | Set focus, short break and fourth-round break |
| `!pomo pause` / `!pomo resume` | Pause or resume |
| `!pomo status` | Show the countdown |
| `!pomo stop` | Cancel and reset the cycle |



## Desktop bar commands

Inside Desktop bar → Widgets, press Enter to hide or show the selected widget. Clear the filter, then use Ctrl+Up or Ctrl+Down on a right-side widget to move it left or right. Task icons minimize the active window, restore a minimized window or focus a background window.

The factory prefix is !. Existing quicklinks with the same names take precedence.

| Command | Action |
|---|---|
| .bar | Open bar settings |
| .bar show / .bar hide | Enable or disable the bar |
| .bar edit / .bar reload | Edit independent CSS or reapply bar settings |
| .control | Open the Control Center dropdown. Select More for launcher actions |
| Alt+M or Ctrl+Alt+M | Toggle default microphone while the bar is enabled, unless reassigned or disabled |
| .mic | Toggle the default microphone |
| .volume 50 | Set playback volume. A positive value unmutes speakers |
| .brightness 70 | Set brightness on WMI-compatible built-in displays |
| .music | Current media controls |
| .notifications | Recent Raybear bar events |
| .workspace add study | Create a group, then add installed applications |
| .workspace study | Review the group before choosing Open all |
| .workspace | Manage groups or switch windows |

Workspaces store up to twelve launcher app IDs per group. They do not save window positions, tabs or documents. Removing a group leaves its apps installed. To recover from a display issue, quit the tray app, run raybear.exe --no-bar and disable Desktop bar before your next launch.
