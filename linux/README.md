# Raybear for Linux Mint Xfce · 0.1.0 preview

Linux companion to Raybear Windows 1.0.0. Targets Mint Xfce on X11 with a desktop session bus. Written in Python 3 and GTK 3. No Wine, account, network service or background updater required. This is an unsigned local package. Install only a copy you trust.

## Install

Open a terminal in the folder containing the package and run

    sudo apt install ./raybear_0.1.0-1_all.deb
    raybear

Run Raybear as your regular user. You can also launch it from the Mint menu. Escape hides it. Running raybear again toggles the same launcher. It stays in memory until you quit or log out.

In Settings → Keyboard → Application Shortcuts, add the command /usr/bin/raybear and press Alt+Space. If XFCE has assigned that key to its window menu, choose Super+Space or change that binding under Window Manager → Keyboard. Raybear never edits global shortcuts. Sign-in is optional under Raybear settings. The shortcut can launch Raybear on demand even with sign-in off.

## First check

1. Type firefox or another installed app. Select with Up/Down and open with Enter. Apps are read from visible desktop entries. Programs without desktop entries won't appear. GIO monitors changes.
2. Open Raybear again. Type settings. Turn Sounds on if desired. Choose Themes, select Monochrome and press Escape to go back.
3. Enter .pomo auto 10s 5s 15s for a short test. Open again and enter .remind 5s Water. Check the top popup, then .pomo status. End the test with .pomo stop.
4. Run .quit to stop Raybear. If a timer is running, select the confirmation row. Quitting or logging out discards all timers. Timers use elapsed time while awake. No wake alarms or offline reminders.

## Commands

- Type a period or keybinds for the command list. Type more to narrow it.
- .remind 15m Stretch accepts seconds, minutes or hours. .timers lists the next seven reminders. Select one to cancel. Countdown values are snapshots.
- .pomo starts 25 minutes of focus followed by a five-minute break. .pomo auto runs four focus sessions with three short breaks and one final long break. Use .pomo auto 50m 10m 20m for custom lengths. .pomo pause, .pomo resume, .pomo status and .pomo stop control it.
- .settings opens preferences. Ranking, sounds, compact rows, media and launch at sign-in are off by default. Disabling ranking clears counts. Sounds use paplay (pulseaudio-utils). Enable media controls and install playerctl to use .play-pause, .next and .previous for the default compatible player.
- .quit exits. A terminal command, raybear --quit, immediately ends the process including running timers.

## Personalize

Open ~/.config/raybear/settings.json in a text editor while Raybear is hidden. Keep other fields intact. Replace the links object with this example and change prefix if you wish.

    "links": {
      "blog": "https://jeffnet.blog",
      "g": "https://www.google.com/search?q={query}"
    }

Reopen the launcher and try .blog or .g linux mint. Link names are single words. The browser receives the query only when you open the link. Data is stored locally as plain text. Never store passwords in links.

Copy a CSS file from /usr/share/raybear/samples to ~/.config/raybear/themes under a new name. Raybear supports the seven #RRGGBB color variables and the first font in --font-family, not arbitrary CSS rules. Select the file in Themes. Changes reload when reopening the launcher.

## Build and removal

From this source folder on Mint, install python3-gi, gir1.2-gtk-3.0 and dpkg. Run /usr/bin/python3 -B test.py then sh build.sh. The .deb is written beside this folder. To preview the UI from source run /usr/bin/python3 raybear.py in your desktop session. The sign-in entry expects the installed /usr/bin/raybear.

Disable Launch at sign-in, quit Raybear and run sudo apt remove raybear. Settings remain in ~/.config/raybear. To clean up a stale login entry remove only ~/.config/autostart/raybear.desktop.

This preview does not include the Windows desktop bar, clipboard history, Ollama chat, Spotify song search, Calendar, Obsidian or automatic updates. Windows packages and signing keys are independent. Linux desktop integration requires testing on the target PC.
