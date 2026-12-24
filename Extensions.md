# Raybear 0.20.0 · Extensions

On a new profile, press **Ctrl+,** in Raybear to enable the features you want. Under **Command prefix**, choose a symbol or type your own, then press Enter. With a dot prefix, use `.todo` wherever this guide shows `!todo`. Open `keybinds` to see your actual prefix. Ctrl+D hides or restores a command in search.

Quit Raybear from the Windows tray and extract the ZIP. Run raybear.exe. Keep the previous copy as a backup. If you use launch at sign-in, replace the EXE in its existing location with the new copy. Settings and your Google connection use the same Windows profile as 0.14.

Open **Alt + Space** → **raybear:extensions** or **raybear:settings** → **Extensions**. Turn on the main switch. Choose an extension to configure it. These are built-in integrations. Disable pauses them. Remove forgets their local connection while leaving the integration available to set up again.

## Google Calendar

Your 0.14 connection should carry over. If prompted, reconnect using the same Google Desktop JSON. For a fresh setup see Google-Calendar-Setup.md.

| Type and press Enter | What happens |
| --- | --- |
| `!todo Study 9-13` | Creates a primary calendar event for today at 09:00–13:00 after the launcher preview. |
| `!todo tomorrow Gym 17:30-18:30` | Schedules tomorrow. You can also put YYYY-MM-DD before the title. |
| `!today` | Lists today’s events, including earlier events and all-day entries. |
| `!tomorrow` | Lists tomorrow’s events. |
| `!week` | Shows seven days starting today. |
| `!agenda` | Lists the next 90 calendar days starting today. |
| `!agenda exam` | Searches Google Calendar over that period. A search term also works after !today, !tomorrow and !week. |
| `!free` | Shows remaining openings today between 09:00 and 21:00. |
| `!free tomorrow` or `!free 2027-01-02` | Finds openings for a specific day in the same window. |

Only the primary calendar is checked. Raybear uses Windows local time, includes recurring occurrences, merges overlaps and ignores cancelled, declined or transparent events when calculating free time. A busy all-day event blocks the full day. Select a free slot, replace the highlighted Title and press Enter to book it.

Select an event from a schedule to edit or delete it. Changes to a repeating event apply to the selected occurrence. You can change the title of an all-day event. Timed events also support start and end edits. Delete requires confirmation and starts on Cancel. Changes affect your real Google Calendar and may notify guests. Refresh the list after a conflict. Remove the connection in Raybear to forget local authorization, or revoke permission separately at https://myaccount.google.com/connections.

## Obsidian

1. Choose **Obsidian → Choose Obsidian vault folder**. Pick your existing vault root, the folder containing .obsidian. Use the default config folder name.
2. Run `!note Lecture ideas | Review electromagnetic induction` to create Lecture ideas.md in the vault root with a heading and body. The body is optional. The file is created locally even with Obsidian closed. Existing notes are never overwritten.
3. Run `!notes` or `!notes Lecture` to search Markdown filenames in the vault. Select a result to open it in Obsidian. Search returns up to 500 matches. Dot folders and linked folders are skipped.
4. Run `!daily` to open or create today’s journal note using Obsidian’s Daily notes core plugin. Enable it in Obsidian and use a unique vault folder name.

Only the vault path and preference are saved by Raybear. The extension writes no notes outside your chosen folder. Your own vault sync settings still apply. Removing the connection leaves your notes intact.

## Spotify

### Background playback

Open **Settings → Extensions → Spotify**, enable **Background playback** and select **Connect for playback**. Sign in once to allow playback control. Existing search-only connections need this new permission. Spotify Premium and an active Spotify Connect device are required. Select this computer in Spotify and start a song once before minimizing it. If your phone or speaker is active, playback goes there instead.

With a dot prefix, enter **.play Reckoner** and press Enter to play the top result. Use **Choose a track** to pick a specific match. The **.song** alias works the same way. Raybear sends the request directly to Spotify and does not launch an app or browser on playback failure. **Open Spotify search** is an explicit foreground action. Album and playlist commands keep their existing behavior.

The switch starts off. Turning it off restores foreground search. It does not revoke authorization. For a search-only connection, reconnect with the switch off. To revoke the grant, use [Spotify account apps](https://www.spotify.com/account/apps/).

Use `!spotify Radiohead` or `play Radiohead` to search in Spotify. The installed client takes priority with a web fallback. Opening a result does not guarantee playback. The existing media controls use Windows media keys.

For categories, try `!play Reckoner` (also `!song Reckoner`), `!album In Rainbows` or `!playlist study`. Without a connection these offer general Spotify search. To get up to ten filtered matches inside Raybear, connect the optional Spotify Web API integration.

1. Sign into https://developer.spotify.com/dashboard and create a personal Web API app. Spotify requires Premium for the personal app owner. Availability and limits depend on your account.
2. Register the loopback redirect URI `http://127.0.0.1:8000/` including the trailing slash. Save it. The actual temporary loopback port varies with PKCE.
3. In **Extensions → Spotify → Connect Spotify**, enter only the public Client ID. Keep your client secret private. Finish sign-in in the browser.
4. Run a category command, press Enter and choose a result. You can still choose normal app search. If Spotify returns an access or quota error, use normal app search or check the developer dashboard.

The Spotify and Calendar credentials are stored separately using Windows current-user data protection in %LOCALAPPDATA%\\raybear\\extensions. Keep these files private. Removing Spotify deletes its local connection and disables the extension. You can revoke access at https://www.spotify.com/account/apps/. Ordinary Windows app launching and system media keys remain available.

## Verification

210 checks ran on Linux with .NET Framework reference assemblies, temporary local notes and simulated service responses. Live Windows UI, OAuth and API calls still need verification. No real calendar events or personal notes were altered during testing.

[Spotify redirects](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri) · [Obsidian URI](https://help.obsidian.md/Extending+Obsidian/Obsidian+URI) · [Calendar API](https://developers.google.com/workspace/calendar/api/v3/reference/events/list)
