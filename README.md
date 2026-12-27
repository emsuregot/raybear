See DICTIONARY.md for the inline :dict command and Windows build steps.

# raybear 1.1.0 for Windows

A minimal Windows app launcher with optional commands and integrations. For the source package, run `build.cmd test` on Windows before starting Raybear. The Windows package includes the executable. See [sharing and release instructions](SHARING.md).

## Fast sign-in

Keep raybear.exe in a permanent folder. Press **Alt+Space → settings → Launch at sign-in** and select **Fast** once. A fresh installation starts with sign-in off. Existing shortcuts stay unchanged until you choose a mode.

- **Fast** asks Windows Task Scheduler to start this copy hidden at your own interactive logon, on battery or mains, with zero configured delay. It uses your normal account without elevation or a saved password. After verifying the task, Raybear removes its old Startup shortcut.
- **Standard** uses the Startup folder. Use it if your Windows policy blocks scheduled tasks.
- **Off** removes Raybear's sign-in registrations. Select it before uninstalling. After moving the EXE, select your preferred mode again.

Sign out and back in. Try Alt+Space as soon as the desktop appears. Under **Launch at sign-in → View startup timing**, compare the first timestamp with **Hotkey registration** and **Desktop apps ready**. Elapsed times begin when Raybear runs. They exclude time Windows spent waiting to launch it. The log is replaced on each run.

At hidden sign-in, app search starts first. Optional content indexing and update checks are scheduled later. Opening search can trigger indexing earlier. Windows controls actual launch timing.

## Low CPU mode

Open Settings → Desktop bar → Low CPU mode. This switch starts off. It pauses the native visualizer and label scrolling without changing your saved choices. It checks for playing media every 700 ms, paused media every second and an absent session every two seconds. The open media panel checks more frequently. Controls still request immediate updates. The task list checks every eight seconds and on foreground changes. Installer notifications remain enabled. The fallback scan waits at least three minutes between checks. External YASB widgets are managed separately.

All modes cache shaded artwork, limit scrolling repaints to the media tile, skip unchanged bar redraws, avoid repeated visualizer paints during silence and read the media timeline only when needed.

To compare, keep the same Firefox tabs and Discord call open. Press Ctrl+Shift+Esc, check CPU, GPU, memory and disk in Task Manager for 30 seconds, then quit Raybear from its tray icon and repeat. Start the extracted build, enable Low CPU mode and repeat once more. Hiding the launcher with Esc leaves the background bar running. Settings are shared with other copies. Updates are optional.

## Automatic app refresh · 0.22.1

Leave Raybear running. Install an app and search with Alt+Space. Raybear watches the user and shared Start Menu program folders and desktops. After about a second without changes it refreshes the list in the background. It also watches local package folders and checks again six seconds later for delayed Store registration. Renames and removals refresh the list too.

If an installer sends no notification, opening the launcher triggers another check when the catalog is at least 30 seconds old. While the launcher stays open it checks every minute. You can also type **raybear:refresh**. No file-content indexing or extra extension is required.

For a portable app that Windows does not list, put a shortcut in the Start Menu Programs folder (Win+R, **shell:programs**) or directly on the desktop. The app list accepts .lnk, .exe and .appref-ms entries, excludes uninstallers and includes registered packaged apps.

## 0.22.0 · Performance & Polish

This build includes the 0.21.10 display changes. Quit Raybear from the tray before running the build in a separate folder. Existing settings are shared. No new feature switches are required.

- Startup defers optional bar setup until after the first window is shown, skips unused usage data and avoids overlapping app scans.
- Search keeps stable ties, caches normalized tags and does less work per query. Running indicators refresh asynchronously. The local index releases its temporary lookup tables after building.
- The launcher retains up to 64 native icons during use and the 16 most recently used icons when hidden. The bundled font loads in chunks.
- Chat focus transitions use elapsed time. Dismissing a notification during its entrance continues from its current opacity. Task icons refresh when the window list changes, and the visualizer timer stops when the meter is hidden.

To verify on Windows, run `build.cmd test` in the source folder. Compare cold launches using the Starting .NET and Panel painted timestamps in `%TEMP%\raybear-startup.log` on the same PC. Test startup with the launcher visible. For idle memory, compare private working sets in Task Manager after scrolling through apps and hiding the launcher. Use identical extensions and Windows scale settings.

## High DPI and mixed monitors

The launcher uses the Windows scale of the screen under your pointer when you open it. It fits the available work area and refreshes the fonts, icons, input box and rounded outline when the scale changes. Each native bar uses its own monitor. Chat, setup windows, notifications and dropdowns measure the target display when they open. Close and reopen these secondary windows after changing display settings. Older systems fall back to system scaling.

For a Windows smoke test, quit the running copy from the tray and run the extracted build. Open Alt+Space on each screen. Check the caret and selected row, scroll a long list, expand a file preview, and click icons on both bars. Try changing Windows Display scale with the launcher visible, then repeat after disconnecting the second display. The build shares your settings and has no publishing credentials.

## Background playback

Open **Settings → Extensions → Spotify**, enable **Background playback** and select **Connect for playback**. Sign in once to allow playback control. Existing search-only connections need this new permission. Spotify Premium and an active Spotify Connect device are required. Select this computer in Spotify and start a song once before minimizing it. If your phone or speaker is active, playback goes there instead.

With a dot prefix, enter **.play Reckoner** and press Enter to play the top result. Use **Choose a track** to pick a specific match. The **.song** alias works the same way. Raybear sends the request directly to Spotify and does not launch an app or browser on playback failure. **Open Spotify search** is an explicit foreground action. Album and playlist commands keep their existing behavior.

The switch starts off. Turning it off restores foreground search. It does not revoke authorization. For a search-only connection, reconnect with the switch off. To revoke the grant, use [Spotify account apps](https://www.spotify.com/account/apps/).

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

Ordinary searches of two or more characters also include matching names and bookmarks. Use **in:** for contents. Preview shows up to 4,096 text characters, 12 folder entries, an image thumbnail or basic file details. Images are limited to 12 MB and 16 megapixels.

Choose a folder before enabling indexing to limit what is read. The first custom location replaces Desktop, Documents and Downloads. Removing the last custom folder turns both file switches off. Raybear scans local fixed drives, skipping hidden, system, offline and linked entries. The background index lives in memory. It refreshes at startup, on opening after five minutes and through **Refresh index**. Limits are 25,000 paths, 65,536 characters per text file, 8,388,608 characters overall, 120 recent shortcuts and 10,000 unique bookmarks. Each query returns up to 60 indexed matches.

Enable Chrome, Edge, Zen or Firefox separately. Raybear reads standard local profile folders and includes only HTTP and HTTPS bookmarks. If a profile is locked, close the browser and refresh. Custom profile locations may be missed.

**Adaptive ranking** uses launch frequency and recency. **Learn apps by hour** uses local-hour counts from apps launched through Raybear. Both use usage.json. Turning them off stops learning and scoring. Use **Reset ranking history** to clear past counts. Pins and folder choices are saved in settings.json.

## Native desktop bar

**Desktop bar → Animate widget clicks** adds a 210 ms accent pulse. It defaults on for the optional native bar and respects the Windows menu animation preference. Click actions run on release without waiting for the pulse. YASB renders its own widgets.


The desktop bar is optional and starts disabled. It runs in the same process as the launcher. To use your existing YASB bar instead, leave the native bar off and follow [YASB.md](YASB.md). Adding or removing the optional button requires choosing and confirming a configuration file. Leave the Windows taskbar in place. Its system tray still holds the Raybear icon.

### Try it

1. Quit any running copy of Raybear from its tray icon. Extract the build into a separate folder and run raybear.exe. Local and published builds share your local preferences. Back up %LOCALAPPDATA%\raybear\settings.json if you want to keep a copy.
2. Press Alt+Space and type settings. Open Desktop bar and turn on Enable desktop bar. Alternatively enter !bar show or .bar show if you use the dot prefix. Right-click the clock for its settings. Use .bar hide to disable it.
3. For the black Fira Code layout choose Settings → Themes → Midnight. The bar follows the launcher palette and font by default. For independent colors choose Desktop bar → Bar theme and select a theme or Use custom bar.css. Edit bar.css, save changes and use .bar reload. The file at %LOCALAPPDATA%\raybear\bar.css accepts the same :root variables as launcher themes. It does not parse YASB stylesheets. Select Use launcher transparency and backdrop to inherit your appearance settings. Windows effects depend on the device and OS.
4. Adjust height, corner radius, gap, seconds and displays in Desktop bar. Defaults are 34 logical pixels high, square outer corners and all displays. Turning All displays off selects the primary display. Use Settings → Launch at sign-in for the whole app. The bar uses Windows app-bar registration and steps aside for fullscreen notifications from the shell.
5. In Widgets select the items you want. Opening a dropdown can read audio levels and enabled media even when those widgets are hidden. Feature switches are independent. Enable Media, Pomodoro, Tools or System in Features to use the corresponding widgets. Clipboard, AI and extensions require their own opt-ins. On narrow displays some widgets collapse. The bear opens search and the sliders icon opens Control Center.
6. Assign global shortcuts in Desktop bar → Assign bar shortcuts. Select a bar: command and press Ctrl+B. Alt+M and Ctrl+Alt+M toggle the microphone when the bar is enabled. An assigned bar:mic shortcut replaces both defaults. Turn off Default mic shortcuts under Desktop bar to release them. If a key is busy, quit YASB or the conflicting app and restart Raybear.

### Keyboard focus in 0.21.7

After a setting changes, type directly into the visible launcher. When a settings page refreshes with the same filter, it preserves the caret and selection. Switching to another app, a dialog or shortcut capture takes priority over search.

On Windows, open Settings → Features and click a toggle. Type a filter immediately. Repeat with Enter, then change a desktop bar setting and type again after the bar redraws. Switch apps while a bar change is in progress and check that typing stays in the selected app.

### Switching bars and playback in 0.21.6

Open Settings → Desktop bar. Enable desktop bar asks a running YASB to stop before Raybear takes the top edge. YASB · start / stop closes the native bar and starts YASB if needed. Turning the active switch off leaves both off. The existing widget and config.yaml stay intact. Choose yasbc.exe if automatic discovery fails. See YASB.md for startup behavior.

For the native spectrum, enable Media in Features and set Audio visualizer to Spectrum in Desktop bar. The selector cycles through Off, Spectrum and Level. Spectrum uses Windows playback loopback and a built-in eight-band FFT. Playback samples are processed locally in memory and never saved or sent. It uses the default output device, including audio from other apps. If the format is unsupported the meter falls back to Level. After changing output devices use .bar reload. No CAVA install is needed. YASB retains its own visualizer.

The native bar checks the current Windows media session at 200 ms intervals while a track is active and 500 ms while waiting for playback. The label refreshes independently of artwork. Pausing freezes the YASB-style caption and shows a pause symbol. The overlay extends past the image bounds within a common clip, with dark fades along the top, bottom and sides. Player and Windows metadata latency can still affect visible response.

### Music and app labels in 0.21.5

The optional native media widget now uses a YASB-inspired background with faded artwork, a 16-character viewport and a left-scrolling title and artist. Right-click for title only or back, middle-click for playback and left-click for the player. Turn off Scroll long media labels for stationary text. Turn off YASB media style to restore the separate cover tile and your old display preferences. YASB media style works without installing YASB.

The active window and task icon tooltips use short app names by default. Turn on Show full window title in Settings → Desktop bar for document and tab titles. The window switcher still shows complete titles. Process names can be generic for Windows-hosted apps.

If you use YASB as your only bar, see YASB.md for the optional active window snippet.

### Windows smoke test

1. Exit YASB, enable Desktop bar and Media, then play a long track in Spotify. Compare the title with the Windows media session, pause and resume, try title-only mode and close Spotify.
2. Open Control Center and verify alignment under the right-hand icon. Test Escape and outside-click dismissal on each screen.
3. In Windows Sound settings verify that Alt+M changes the default microphone mute state once. Change input level while muted and confirm mute stays on. Restore the original state and try Ctrl+Alt+M.
4. Turn off the bar and confirm the shortcuts are released.

### Using the bar

- Left side — click the bear or search symbol for the launcher. Click the foreground window to minimize it, a minimized window to restore it or another window to focus it. The default task limit is eight windows. Click the title for the full switcher.
- Clock — hover for seconds or the current Pomodoro time. Click for recent bar events. Major alerts still use Raybear's original popup below the reserved area. The bar keeps the last 20 short event labels in memory, without copying the text of reminders or AI replies. It does not read other apps' notification histories.
- Media — the optional meter shows the playback spectrum or recent output levels. The media tile uses the current Windows media session, with artwork when available. Click for previous, play/pause and next. Middle-click toggles playback. The music provider and Windows must expose media metadata.
- Timer — click Pomodoro to manage a session and middle-click to pause or resume. The compact countdown stays on the strip when the floating five-second status closes. Click Caffeine to toggle the existing keep-awake request.
- Sound — click the mic to toggle the default capture endpoint. This applies across apps that use that device. Click volume to toggle speaker mute, or scroll over it in two-point steps where Windows routes wheel events to the bar. The battery widget is omitted on systems without a battery.
- Other optional widgets open clipboard history, calendar, Obsidian capture, AI chat, Windows wallpaper settings or the updater. Power actions use the existing System commands. Selecting Lock locks immediately. Sleep, shutdown and restart ask for confirmation.
- While enabled, the bar samples the clock, battery and audio at one-second intervals. The window list refreshes approximately every three seconds. Media uses a separate timer. The optional visualizer and scrolling media text use faster timers. The bar releases its shell reservation when hidden or when Raybear exits.

### Dot-prefix commands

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

### Windows smoke test before publishing

Verify the bar on your actual monitors and scaling settings. Maximize a window, switch displays, enter fullscreen, exit fullscreen and hide the bar. Check that no space remains reserved. Test audio on a safe device, verify Pomodoro countdown and automatic transitions, try sleep and resume, and confirm that quitting releases the desktop space. These hardware and shell checks require Windows.

## Downloads and updates

See [Install Raybear](INSTALL.md) for Windows setup and [Publish from GitHub](PUBLISH.md) for the maintainer workflow. This build uses the existing emsuregot/raybear publisher. Public builds use the version of the Git tag. After installing a publisher build once, enable Settings → Updates → Automatic updates.

## Quicklinks

Open Settings → Quicklinks and turn it on. Type `!add blog https://jeffnet.blog`, then press Enter. Type `!blog` to open it. For custom searches use `!add yt https://www.youtube.com/results?search_query={query}` and try `!yt radiohead`. If you set a custom prefix, substitute it for the exclamation mark. Ctrl+B on the saved launcher entry assigns a hotkey.

## Start with app search

Extract the ZIP and run raybear.exe. If upgrading, quit Raybear in the tray first and replace the old executable in its usual folder. Existing settings and connections carry over. A clean profile starts with a single search field. Press Alt+Space and type an app name, or press Down to browse.

Press **Ctrl+,** in the launcher or type **settings**. The tray also has Settings.

- **Command prefix** lets you pick a preset or type 1–16 characters without spaces. Press Enter to apply or Esc to cancel. Use `.` for `.todo Study 9-13`, `.notes physics`, `.song Reckoner` and `.remind 15m`. Change it again at any time. The guide follows your choice. Examples in these documents use the original `!`. Built-in colon shortcuts keep their spelling. If names collide, enabled prefixed commands take precedence.
- **Features** controls web searches, calculator, reminders, files, Windows shortcuts, system controls, media, tools, appearance commands, notification sounds and usage ranking. Turning off reminders pauses pending alerts. Overdue alerts fire after re-enabling. Windows may play its own system sounds.
- **Extensions** controls Google Calendar, Obsidian and Spotify. Turn on the main switch and enable the integration you want. AI, clipboard history, image capture, visual effects and startup have separate controls in Settings.
- **Keybinds** lists available and disabled features. Enter on an Off command opens its settings. Ctrl+D hides or restores individual command names in search. Assigned global shortcuts stay assigned. Settings and keybinds remain reachable.

## Keybinds

Quit the old tray instance, extract the package and run raybear.exe. Press Alt+Space, type `keybinds` and press Enter. You can also use Settings → Keybinds. See [Raybear-Keybinds.md](Raybear-Keybinds.md) for the default command reference.

Filter by group, action or shortcut. Enter loads a draft for commands and copies the label for reference rows. Ctrl+C copies the selected example when no text is selected. Ctrl+B assigns a shortcut wherever Set Hotkey appears. Press Delete while binding to remove a custom key. Escape goes back.

## Extensions

See [Extensions.md](Extensions.md) for Obsidian, Spotify and all six Google Calendar commands.

Open raybear:settings → Extensions → Google Calendar to connect, disable or remove the built-in integration. See [Google Calendar setup](Google-Calendar-Setup.md). After connecting, use `!todo task 9-13` to preview a timed event for today, then press Enter to create it. There is no live account connected in this package.

Extract the entire ZIP. Quit any previous Raybear instance in the tray and launch raybear.exe.
Keep a backup of your previous installation while testing the update.

To rebuild, open the source folder in Command Prompt and run build.cmd test.
The bundled Fira Code font, animated bear, icon and notification audio are included.
No Ollama model or cloud API key is bundled.

Search appearance:effects or use Settings > Transparency and wallpaper blur.
Transparency is off by default. Acrylic and Mica are experimental native compositor requests; availability and visible blur depend on Windows version, settings and rendering compatibility. Plain transparency is the fallback. Mica is a wallpaper-tinted material, not live background blur.

Clipboard: enable clipboard history and image capture. Copy a screenshot using Win+Shift+S, or copy an image in a browser, then open Ctrl+Shift+H. Image handling now tries PNG streams/arrays, bitmap and DIB formats and retries busy clipboard reads. Privacy markers are respected. Existing memory limits remain. Image files copied in Explorer are not the same as image data.

Settings > About raybear opens https://notes.jeffnet.blog/raybear in the default browser.

## Dark themes

Quit the old tray app and replace raybear.exe. Press Alt+Space, search for `themes` and open `appearance:themes`. You can also open Themes in `raybear:settings`. Choose a row with Enter or a click. The active theme moves to the top. Press Esc to return. The color dots show background, selection, text and accent.

Sage is the default. Classic restores the old blue launcher accent. Ember and Iris use warm orange and lavender. All four have a pure black background.

### Create your own palette

1. Choose **Open themes folder** in the picker. It opens `%LOCALAPPDATA%\raybear\themes`.
2. Duplicate `Sage.css`, rename the copy and edit its colors. Use a .css extension, not .css.txt.
3. Open `appearance:themes` again and choose your file. For later edits, select **Reload themes** or select the same theme again.
4. To bring in an external file, choose **Import CSS file**. Raybear validates the file, copies it into the themes folder and selects it. Duplicate filenames get a number. Edit the imported copy for future changes.

The executable creates the presets automatically. The samples folder in the ZIP is a separate reference copy. Existing theme files are preserved during upgrades. Changes apply to the launcher and chat immediately. Reopen settings and reminder windows to see changes there. Native Windows dialogs, tray menus, app icons and the black-backed bear artwork keep their original appearance.

### Supported CSS

Set `--font-family` or `font-family` inside your theme’s existing `:root` block. The first available regular face wins. Use up to eight comma-separated names. The launcher, result list, footer, reminder bar and AI chat use this family. Native dialogs, icons and other standalone popups keep their original fonts. The CSS file can reference installed fonts and embedded Fira Code. It cannot load online fonts or font files. Themes without a font use the Font preference in settings.json. Try importing samples/Ink.css, then change the first name in the imported copy and choose Reload themes.

The seven color variables are optional. Values are #RGB or #RRGGBB. Omitted variables inherit Sage colors. Use a dark background. Files are limited to 64 KiB. CSS comments are supported. Browser selectors, font sizes, layout rules, imports and scripts are unsupported. A broken theme is marked Invalid. Selecting it shows the error and leaves the current palette in place. A missing or invalid startup theme falls back to Sage.

```css
:root {
  --font-family: "JetBrains Mono", "Fira Code", Consolas, monospace;
  --background: #000000;
  --text: #EDEDEB;
  --muted: #ADB5B0;
  --accent: #87B094;
  --selection: #192B21;
  --border: #303A34;
  --scrollbar: #536D5C;
}
```

A resting bear appears in an empty AI chat. Press Ctrl+N for a fresh chat. The animation pauses when hidden.

The supplied notification clip plays for launcher notices, due reminders and completed local or cloud AI replies. Cancelled and failed replies stay silent. The sound is embedded in raybear.exe. Other tray notifications may still use Windows sounds.

Replies follow the bottom as they arrive. Scroll up or select text to pause following. Return to the bottom to resume. The slim scrollbar appears when the conversation overflows.
## Spotlight AI chat

Quit raybear from its tray menu, extract the ZIP and replace raybear.exe. Existing AI settings and Ollama carry over. Press Alt+Space, then Tab. Any search text comes along as an editable draft. Press Enter to send. On fresh profiles enable AI in Settings before using Tab. Ctrl+Tab requires Windows under Features. Fira Code is embedded in the executable. Drag the waveform to move the chat window.

| Shortcut | Action |
| --- | --- |
| Enter or Ctrl+Enter | Send the draft |
| Ctrl+K | Open the actions menu |
| Shift+Enter | Insert a new line |
| Ctrl+1 / Ctrl+2 / Ctrl+3 | Prepare a rewrite, summary or code explanation in a blank chat |
| Ctrl+Shift+C | Copy the last completed response, including its original Markdown |
| Ctrl+N | Clear the current conversation and draft |
| Ctrl+, | Open AI settings. Settings closes the current conversation |
| Esc | Stop generation and restore the prompt, or close an idle chat |

The three prompt templates are editable. They do not read the clipboard. Open the three-dot menu to change AI settings or turn AI off. Replies stream as plain text. Markdown markers stay visible and the final answer stays in place. The conversation is held in memory until closed or cleared.

## Ollama models

1. Start Ollama. Open Raybear with Alt+Space, press Ctrl+, and choose AI. Opening AI settings closes the current chat. Copy anything you want to keep first.
2. Pick a local chat model from the dropdown or type an identifier like `llama3.2:3b`. Click Refresh after installing a model elsewhere. Default restores `qwen2.5:0.5b` in the field.
3. If needed, click Download model. For custom Ollama locations, use `ollama pull llama3.2:3b` in PowerShell. Models can be large. Only download one if you need it.
4. Choose Use local AI to save your choice. Open Raybear and press Tab. The chat header shows the selected model. Cloud model settings are stored separately.

Raybear contacts Ollama at 127.0.0.1 on port 11434. Choose locally hosted weights for offline use. Raybear requests unload after each reply. A missing model gives an error. The local mode keeps a 2,048-token context, two CPU threads, a 512-token response budget and a 4,800-character prompt limit. Model memory and latency depend on the actual weights, hardware and Ollama configuration.

## Optional cloud AI

Cloud AI starts off on both new installs and upgrades. No local model, GPU, separate runtime or background AI service is needed.

1. Open raybear with Alt+Space. Run ai:settings and select Cloud settings.
2. Choose OpenAI, Gemini, Groq or OpenRouter. Use Get API key to open that provider's key page. Check access, billing and quotas with your provider. Use a key you control and keep it private.
3. Paste the key into the masked box in raybear. Select Enable cloud AI and Save settings. Model IDs are editable if the suggested model is unavailable. The model must support streaming chat completions.
4. Enter !ai Explain integration in three sentences and press Enter. The answer streams into the native chat window. Use Ctrl+Enter for follow-ups. Stop interrupts a reply. New chat clears the conversation. Esc stops a response or closes an idle chat.

| Command | Behaviour |
| --- | --- |
| ai:toggle | Switch the selected AI engine off or back on. Opens setup if no key is available. |
| ai:settings | Choose a provider and model, enable or disable access, replace or delete a key. |
| !ask or !ai | Open a blank chat or return to the current one. |
| !ai question, !ask question or :ai question | Send the question on Enter. The old :ai browser shortcut now uses this integration and respects the off switch. |
| !fix or !rewrite | Prepare a grammar correction or rewrite for review. |
| !summarise or !summarize | Prepare a concise summary. |
| !translate | Prepare an English translation. Edit the target language in the draft. |
| !code or !email | Prepare a code explanation or draft email. |

For the six text tools, type text after the command or leave it blank to preview current clipboard text. Text is read only after you select the command. Review and edit the draft before pressing Send. No email is sent and no generated code is executed.

### Privacy and controls

- Turn AI off from the chat window, tray menu, ai:toggle or settings. This closes the conversation and cancels the active request. Cancellation cannot recall data already received or guarantee that provider billing stops.
- Each provider's key is saved separately in Windows Credential Manager under raybear/cloud. Turning AI off keeps the key for later. Delete key removes it locally. Revoke it through the provider to invalidate it.
- raybear pauses its clipboard recorder while AI settings are open. Other clipboard tools may retain copied keys. Keep credentials out of prompts, logs and screenshots.
- In cloud mode, submitted text and recent chat context go to the chosen provider. Follow-ups include up to six prior exchanges within 64,000 characters. Provider data policies and API charges apply. raybear does not save chat transcripts to disk. Copy reply can place text in clipboard history.
- Requests have a three-minute timeout. For an access error check the selected provider, model and key. For quota errors check the provider dashboard. No automatic provider fallback is used.

## Switch sounds

Enable Settings → Features → Notification sounds to hear a short rising or falling cue when a setting switches on or off. Turning sounds off plays one final off cue. Saving the same state, changing a model name, browsing settings or starting Raybear is silent. The build embeds toggle-on.wav and toggle-off.wav alongside the existing reminder and Pomodoro clips.

## Pomodoro

**Automatic set** — With Pomodoro enabled and a dot prefix, run `.pomo auto`. Raybear runs four 25-minute focus rounds. Rounds 1–3 each get a 5-minute break. Round 4 gets a 15-minute long break, then the timer stops. The full set takes 130 minutes. Each focus starts and ends with the corresponding embedded sound when notification sounds are on. The bar shows the current round out of four. Use `.pomo auto 50m 10m 20m` to customize focus, short and long breaks, or `.pomo auto 5s 3s 6s` for a 35-second test. Pause, resume, status and stop work during the whole set.

Turn on Pomodoro in Settings → Features. Enable Notification sounds for the two embedded focus cues. The default prefix is `!`. With the dot prefix, use `.pomo` or `.focus` to begin 25 minutes of focus. The timer automatically switches to a 5-minute break, or a 15-minute break after every fourth completed focus session. In manual mode the next focus starts only when you ask. Use `.pomo 50m 10m 20m` to set focus, short break and long break for this round. Each duration accepts 1 second to 4 hours using s, m or h. Try `.pomo 10s 5s 5s` for a quick test.

The bar appears for up to five seconds at the start of each phase and when you request status, pause or resume. The timer continues in the background. Click the countdown to pause or resume. The × hides the bar until the next phase. Other alerts take priority. Use `.pomo status` to bring it back, `.pomo pause` or `.pomo resume` to control it, and `.pomo stop` to cancel and reset the cycle. The timer and round count live in memory and reset on quit or when you disable Pomodoro. The start sound plays only on a new focus session. The end sound plays when focus finishes naturally. Break completion is visual and silent.

## Reminders

Press Alt+Space, type !remind 15m and press Enter. Add a message if you like, for example !remind 1h Check the export. Use one whole number with s, m, h or d for up to 365 days. !remind 10s is a quick sound test. Run reminders:list to see pending reminders and select one to cancel it.

Scheduling shows a silent confirmation for about four seconds, even during a Pomodoro. When a reminder is due, raybear opens a black reminder bar at the top center of the screen under your pointer. New alerts appear first. Scroll long messages with the wheel or drag the thin scrollbar. Click × to dismiss all visible reminders. There is no Windows banner. Enable Notification sounds in Features to hear the embedded chime. Keep raybear in the tray. The computer must be awake for an on-time alert. Pending reminders are stored as plain text in reminders.json. Missed reminders appear on resume or when you next run raybear.

## Appearance

Open raybear:settings or type the commands directly.

| Command | Behaviour |
| --- | --- |
| appearance:compact | Initially on for new profiles. Toggle for a single search field. Type to reveal up to six rows or press Down to browse. |
| appearance:icons | Native uses app icons, Mono uses outlined initials and monochrome symbols, Tiles uses coloured badges. |
| appearance:running | Toggle accent-colored dots for apps with matching open windows. Visible and minimized windows count. Background-only processes do not. Matching uses the window switcher's name heuristics. |

## Clipboard

Enable history in Settings and press Ctrl+Shift+H to open it. Image capture is separately opt-in for fresh profiles. Toggle clipboard:images to opt out and remove stored images. PNG and bitmap images display thumbnails. Enter pastes the selection into the previous window. Ctrl+C copies it. Image files copied as paths are separate from copied image pixels.

The shared history holds 50 items in memory. Images are limited to 16 megapixels, 24 MiB per PNG and 48 MiB of encoded images total. Images and text may contain sensitive information. Clear history with clipboard:clear.

## System controls

| Command | Action |
| --- | --- |
| sys:cpu | Live total CPU usage sampled every second. Press Enter on the reading to copy it. |
| sys:lock | Lock Windows immediately. |
| sys:sleep | Confirm to request sleep. |
| sys:shutdown | Save your work first. Confirm to request immediate shutdown. |
| sys:restart | Save your work first. Confirm to request immediate restart. |

The confirmation menu starts on Cancel. The system controls depend on the device's Windows power settings and permissions.

## Upgrade from Raymarch

If you enabled launch at sign-in in Raymarch, turn it off there first. Quit Raymarch from its tray menu, extract this ZIP to a permanent folder, and open raybear.exe. On first run, raybear copies missing settings and usage files from %LOCALAPPDATA%\RaymarchWin to %LOCALAPPDATA%\raybear. Your originals stay in place. Use raybear:settings to enable launch at sign-in again if desired.

## New in 0.5

- Application names are compared without case and common duplicate suffixes such as “ - Copy” or “ (2)”. The shortest matching shortcut name wins. No shortcuts or files are deleted. Same-named installations can share a result.
- Search tolerates common typos in application and command names, including swapped letters. Four to six characters allow one edit, seven or more allow two up to 40 characters.
- With Windows enabled, Enter on an app focuses a matching open window or offers a choice when several match. Matching uses process names and title endings, so some apps may launch normally. Ctrl+Enter requests a fresh launch. Single-instance apps may reuse a window.
- Ctrl+Tab inside raybear or windows:switch lists visible, non-cloaked windows, including minimized apps. Type a title or process name. Assign a global shortcut via Ctrl+B on windows:switch if desired.
- **Settings → Features → Now Playing bar** is off by default. Enable it alongside the Spotify extension or Media commands. After a Raybear Spotify search or result, start a track in Spotify desktop within a minute. For media:play_pause, media:next and media:previous the bar watches the current Windows media session for eight seconds. A new or resumed track shows a silent six-second bar with its title, artist and cover if supplied. A music note replaces missing artwork. Reminders take priority. Search alone does not start playback. The Spotify web fallback does not identify itself as Spotify desktop. Unsupported players or disabled Windows media integration can leave the bar silent. No extra credentials are needed. No playback history is saved.
- Spotify, :spotify radiohead, spotify radiohead and play radiohead prefer the installed client. The search commands open results without starting playback. A client without working URI support may open its home screen. The web player is the fallback when no client is found. The :spotify prefix is reserved even in older Links settings.

## Startup troubleshooting

Quit older copies from the tray or Task Manager first. Extract the whole folder and double-click Start.cmd for the startup check. It opens raybear.exe and prints process status and the last startup log. The check never changes your security settings. The log is in %TEMP%\raybear-startup.log. Review paths before sharing. For everyday use double-click raybear.exe. The first panel stays on the taskbar until dismissed. Esc hides it. Opening the same build again calls the running copy back.

An independent C# implementation of the launcher in [Sylvan Franklin’s Raymarch v0.1.338](https://github.com/SylvanFranklin/raymarch/releases/tag/v0.1.338). This is an unofficial Windows build. It does not contain the upstream Swift app or its plug-ins.

## Launch

1. Extract the ZIP to a permanent folder under your user account. Run raybear.exe on Windows 10 or 11 with .NET Framework 4.8. The executable is unsigned. You can review and build the source locally with build.cmd instead.
2. Press Alt+Space to toggle the panel. If Windows rejects that binding, try Ctrl+Alt+Space. Hover over the bear icon in the system tray to see the active binding. Click it to open or right-click for settings and quit.
3. If YASB, PowerToys, AutoHotkey or Raycast intercepts the key, change Launcher in settings.json and restart from the tray. No other launcher configuration is changed.
4. To start hidden at login, open raybear:settings and select Launch at sign-in. Choose Fast or Standard. Select Off before moving or deleting the app.

The default font is bundled Fira Code. Windows supplies system icons. Actual apps and their order depend on your PC.

## Keyboard

| Shortcut | Action |
| --- | --- |
| Alt+Space | Toggle the launcher |
| Up / Down, Page Up / Page Down | Move through results |
| Enter or click | Run the selected result |
| Esc | Go back or hide the panel |
| Backspace in an empty search | Return from a submenu |
| Ctrl+K or right-click | Filter actions for the highlighted result |
| Ctrl+B | Bind a global shortcut to a main catalog entry. Use Ctrl or Alt with a key. Delete clears it, Esc cancels. Avoid common editing shortcuts. |
| Ctrl+C | Copy a result or the selected search text |
| Ctrl+Shift+H | Open clipboard history |
| Ctrl+X on an application | Open Windows installed-app settings for manual removal |

## Things to try after enabling the relevant features

- Type part of an app name. The index includes Start Menu and desktop shortcuts and supported AppsFolder entries. Try raybear:refresh after installing an app.
- Enter (75+25)*1.18 or 15%*750 and press Enter to copy the answer. Arithmetic supports +, -, *, /, ^, parentheses and postfix percent.
- Try :yt radiohead live, :g assam, :gh raybear, :syn vivid or :g music. Press Enter to open a search in your default browser. The selected website receives the search terms. The play prefix opens Spotify search.
- Open files:search to filter local names under Desktop, Documents and Downloads. It scans four levels deep, up to 3,000 files per folder. files:recent and files:downloads show up to 400 items. Downloads assumes the standard user folder.
- Use screenshot:area for Windows snipping. Pick Color freezes the visible desktop until you click a pixel to copy its HEX value or press Esc. Color History lasts until quit.
- Open symbols:emoji for common symbols, or enter U+1F680 there. symbols:windows opens the Windows picker. For paste actions, open the launcher by hotkey from the target field. If focus changes, paste manually.
- windows:procs shows process IDs and memory. windows:ports lists TCP listeners. Enter copies the PID or address. Device and uninstall commands open Windows Settings. Media commands target the active Windows media session. transcribe:dictate invokes Windows voice typing. Enable Tools in Settings → Features for `caffeine:toggle` or `!caffeine`. Use `!caffeine 25m` or `!caffeine 2h` for a timed session (1 second to 24 hours), `!caffeine status` to check it and `!caffeine off` to stop. The silent top bar closes after three seconds. Closing the bar keeps the session running. Disabling Tools or quitting releases the request. Manual sleep still works.
- With the Spotify extension enabled, use `!play Reckoner` or the older `!song Reckoner` to search. With a dot prefix use `.play Reckoner`. Start playback in Spotify if the result opens a search. Existing Quicklinks called play or caffeine take priority. Rename those links if needed.

## Data and settings

Clipboard history starts off. If enabled it retains up to 50 combined items with up to 10,000 characters per text entry in process memory. Some marked formats are skipped. Copied secrets can still appear. Use clipboard:clear or disable history with clipboard:toggle. Copy and paste commands replace the current system clipboard. Windows clipboard history and syncing are separate.

Open raybear:settings or edit %LOCALAPPDATA%\raybear\settings.json while the app is closed. Settings include Launcher, ClipboardKey, Font, History, Shortcuts, Aliases and Links. To add an alias, put "Pick Color": "ink" inside Aliases. Add web searches in Links using an HTTPS URL with {query}. Save and restart. When usage ranking is on, usage.json stores local names or paths, weights and timestamps for launched catalog entries. Reset usage ranking clears them. To remove the app, disable startup, quit from the tray and delete the extracted folder and the local data folder.

## Implementation and limits

The reference files reviewed include AppIndex.swift, UsageStats.swift, Config+DefaultTOML.swift, ClipboardPrivacy.swift, LauncherPanel+Layout.swift, LauncherPanel+Hotkeys.swift and docs/screenshots/apps.png. Core.cs implements match tiers and usage decay. Panel.cs renders the 750 × 474 panel and 11 rows. Launcher.cs manages focus, actions, shortcuts and settings. Commands.cs, Desktop.cs and Native.cs handle Windows integrations.

This release omits the original vault, autofill, Lua plug-in runtime, embeddings, AI playlist selection and local transcription models. It uses Windows tools for devices, voice typing and uninstall. File search is bounded. The symbols catalog is a subset. Settings are JSON and apply after restart.

## Verify or rebuild

Quit the app first. In Command Prompt run build.cmd test in this folder. The script uses the .NET Framework compiler, builds the GUI and runs 477 checks. No NuGet packages are needed. The packaged AnyCPU executable was compiled with Mono against Microsoft .NET Framework 4.8 reference assemblies (Microsoft.NETFramework.ReferenceAssemblies.net48 1.0.3) and the checks ran under Linux. Streaming, Spotify and Google Calendar tests use simulated responses. Live Windows desktop behaviour, Credential Manager and paid provider calls have not been verified.

For a first Windows smoke test, launch Notepad from the panel, open the panel again from Notepad, try a symbol paste, bind a spare shortcut to Pick Color, then quit from the tray and confirm the shortcut is released. Test sign-in launch separately if enabled.
