# Install Raybear 1.2.0

## Recommended for Windows 10 and 11

1. Quit Raybear from its tray icon if it is already running. Leave your vault and settings where they are.
2. Run Raybear-Setup.exe from a trusted source. This installer is unsigned. It requires .NET Framework 4.8 and uses your Windows account without an administrator prompt.
3. Choose Install. On a new profile Raybear starts at sign-in, enables automatic updates and adds a Start menu shortcut. A desktop shortcut is optional. On upgrades, review the previous choices shown by setup, especially Automatic updates.
4. Leave Open Raybear now checked and finish. Press Alt + Space, type an app name and press Enter. Use Ctrl + comma for settings.

The installed executable lives in %LOCALAPPDATA%\Programs\Raybear. The separate profile in %LOCALAPPDATA%\raybear is shared with portable versions. Setup does not delete a portable copy. Avoid running both. When migrating, check that any pinned taskbar shortcut targets the installed copy. Setup makes a settings.json.before-setup.bak copy before changing your existing update preference.

To remove an installed copy, quit the tray app and uninstall Raybear in Windows Settings → Apps. The profile, vault and Obsidian plugins remain. For optional Obsidian setup see HESTIA.md. Use Install or repair Hestia bridge to update an already installed bridge when needed.

## Portable ZIP

## First launch

1. Open the publisher’s GitHub repository, go to Releases and choose the latest stable release. Under Assets, download **Raybear-Windows.zip**. The GitHub source archives are for developers.
2. Right-click the ZIP and choose Extract All. Put the extracted files in a permanent folder you can write to, such as `%LOCALAPPDATA%\Programs\Raybear`. Keep the filename `raybear.exe`. The tray icon, font and sounds are embedded. You can also use the release EXE alone.
3. If upgrading an older copy, quit Raybear from its tray icon first. Replace the old EXE at the same path so existing startup shortcuts continue to work.
4. Open **raybear.exe**. This build uses .NET Framework 4.8 on Windows 10/11. No administrator access, Ollama installation or Google account is required for app search. The EXE has no Windows Authenticode signature. Only use a publisher and download location you trust.
5. Press **Alt+Space**, type an application and press Enter. If the shortcut is occupied, try **Ctrl+Alt+Space** or click the tray icon. Press **Ctrl+,** inside the launcher to open Settings. Type `keybinds` for the full command list.

A clean profile opens in search-only mode. To run at login, choose **Settings → Launch at sign-in**. To update from a build older than 0.20 or a developer preview, install the first publisher release manually once.

## Fast sign-in

Keep raybear.exe in a permanent folder. Press **Alt+Space → settings → Launch at sign-in** and select **Fast** once. A fresh installation starts with sign-in off. Existing shortcuts stay unchanged until you choose a mode.

- **Fast** asks Windows Task Scheduler to start this copy hidden at your own interactive logon, on battery or mains, with zero configured delay. It uses your normal account without elevation or a saved password. After verifying the task, Raybear removes its old Startup shortcut.
- **Standard** uses the Startup folder. Use it if your Windows policy blocks scheduled tasks.
- **Off** removes Raybear's sign-in registrations. Select it before uninstalling. After moving the EXE, select your preferred mode again.

Sign out and back in. Try Alt+Space as soon as the desktop appears. Under **Launch at sign-in → View startup timing**, compare the first timestamp with **Hotkey registration** and **Desktop apps ready**. Elapsed times begin when Raybear runs. They exclude time Windows spent waiting to launch it. The log is replaced on each run.

At hidden sign-in, app search starts first. Optional content indexing and update checks are scheduled later. Opening search can trigger indexing earlier. Windows controls actual launch timing.

## Quicklinks

In **Settings → Quicklinks**, turn Quicklinks on. Choose **Add Quicklink** or type a command in the launcher. These examples assume the default prefix `!`. If yours is a dot, substitute `.` throughout.

| Type and press Enter | Result |
| --- | --- |
| `!add blog https://jeffnet.blog` | Save a shortcut called blog |
| `!blog` | Open the site in your default browser |
| `!add yt https://www.youtube.com/results?search_query={query}` | Create a YouTube search shortcut |
| `!yt` | Open the website homepage |
| `!yt Radiohead live` | Search for Radiohead live |

To choose a different landing page, edit Website URL separately from Search URL. Only web addresses beginning with HTTP or HTTPS are accepted. Use a short name without spaces. Existing commands are reserved. For example, use `!wiki` for a notes site because `!notes` belongs to Obsidian. URLs and names are stored in plain text in settings. Avoid links containing passwords or tokens.

Choose a saved entry in Quicklinks to edit its name, URL, search template or emoji, or delete it with confirmation. In the main launcher, select a saved shortcut and press **Ctrl+B** to bind a global key. Press Delete while assigning to clear the binding. Disabling Quicklinks keeps the list and unregisters those shortcuts.

## Updates

In a publisher build, open **Settings → Updates**. Enable **Automatic updates** for checks on launch and every 12 hours while Raybear runs. You can also check manually. Raybear connects to GitHub for release information and downloads a newer verified EXE in the background. Click **Restart and install** to use it immediately. Finish your chat first. With automatic updates enabled, the pending update also installs when you quit normally. Just hiding the window leaves Raybear running.

If the menu says publisher setup is required, you have a development build. Install the publisher's GitHub release once. If an update fails, check your connection, write access to the installation folder and the release page. The previous executable is kept as `raybear.exe.previous` after a successful replacement. For recovery, quit Raybear, move the new EXE aside and rename the backup to `raybear.exe`. Disable automatic updates if you need to stay on the previous build.

## Data and removal

Settings, themes, reminders and extension connections live under `%LOCALAPPDATA%\raybear`. Each person connects their own accounts. Use the extension settings to disconnect accounts and the cloud settings to remove saved keys. For portable copies only, turn off launch at sign-in, quit the tray app and remove the portable folder. Keep the separate data folder if you plan to reinstall.