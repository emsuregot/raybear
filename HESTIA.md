# Raybear 1.2.0 · Windows

1. Quit the old Raybear from its tray icon. Keep a copy of its EXE and back up %LOCALAPPDATA%\raybear\settings.json if you might switch back.
2. Extract the ZIP. Replace raybear.exe at its existing location and run it. This is an unsigned .NET Framework 4.8 Windows build. It has no built-in desktop Bar. External YASB stays independent.
3. Press Alt+Space, type F once and pause. Check that F appears fully and File Explorer can be opened. Try it immediately after starting and at your normal Windows scaling.
4. Press Ctrl+, in Raybear. Choose Settings → Command prefix and set a dot if needed. Older configurations may use ! instead. Enabled Obsidian commands take priority over web Quicklinks. Rename any matching web shortcut you still want to use.
5. Open Settings → Extensions, enable All extensions, then Obsidian → Choose or paste vault path. Paste the full path to the folder containing .obsidian and select Use vault. Check this separately on each PC.
6. In that same menu select Install or repair Hestia bridge and confirm. It installs the embedded files, leaving Git settings and your notes untouched. Existing changed bridge files are backed up under %LOCALAPPDATA%\raybear\bridge-backups.
7. Restart Obsidian and enable Raybear Hestia in Settings → Community plugins. Also enable Git for .sync and JEFFNET Publisher for .publish.
8. Return to Raybear → Settings → Extensions → Obsidian → Test connection. Watch for a message inside Obsidian with your vault name and the state of both commands. If the bridge was already enabled when updated, restart Obsidian before testing it. The test is read-only with respect to notes and Git. It uses a temporary local reply file in %LOCALAPPDATA%\raybear.
9. Use .sync and confirm the action inside Obsidian. A successful bridge handoff opens the confirmation. Check Git in Obsidian for the actual sync result.

## Commands

Type a command and select a result with Enter. Use your chosen prefix.

| Input | Result |
| --- | --- |
| .obsidian | Open your vault |
| .note Physics \| Review induction | Create Physics.md in the vault root and open it |
| .blog My camera \| Opening paragraph | Create a local draft with publish set to post in JEFFNET/Blogs |
| .clip | Save clipboard text as a timestamped Markdown file in Inbox |
| .clip My snippet | Save clipboard text under your chosen name |
| .inbox | Browse Inbox including its subfolders |
| .daily | Open today's daily note using the Daily notes core plugin |
| .notes physics | Find notes by filename |
| .find physics | Search paths and Markdown text |
| .find #camera | Find inline tags and common frontmatter tags |
| .recent | Show recently modified Markdown files |
| .random | Suggest one note and press Enter to open |
| .drafts | List files marked draft true in YAML |
| .theatron Title \| https://youtu.be/example | Save a video link draft in JEFFNET/Notes/Theatron |
| .bibliotheca Title \| https://example.org | Save a link draft in JEFFNET/Notes/Bibliotheca |
| .sync | Review a Git commit and sync in Obsidian using the optional bridge |
| .publish | Open the JEFFNET dashboard using the optional bridge |

For either link command, you can also enter just a URL or copy the URL and type the command plus a title. These save links and metadata. They do not download articles or transcribe videos. New files are never overwritten. Review the title, template and other publishing properties in Obsidian before publishing. Raybear creates draft files locally and never publishes them itself. Your usual Git autosync may still sync local files.

Search is on demand and can show private local notes on screen. It reads up to 65,536 characters per Markdown file for content or drafts and displays up to 500 matches. Hidden files, dot folders, linked subfolders and Excalidraw source files are skipped. Drafts use a top-level draft: true line between --- delimiters. Use a local vault with the default .obsidian config folder.

## Manual bridge installation if needed

Copy the entire raybear-hestia folder into your vault's .obsidian/plugins folder. Check that .obsidian/plugins/raybear-hestia/main.js and manifest.json are directly inside this folder. Restart Obsidian and enable Raybear Hestia in Community plugins. Keep your existing JEFFNET Publisher and Git installations. Only .sync, .publish and Test connection need the bridge. You can skip manual installation if you used the built-in installer.

The bridge accepts two actions for the selected local vault. It checks the vault path and asks you to confirm a Git sync, which can push changes according to your Git plugin settings. Cancel unexpected requests. Dashboard access never publishes. If a command is unavailable, check that the corresponding plugin is enabled. No GitHub credentials go into Raybear.
