# Raybear and YASB · 0.21.6

Raybear can run on its own, use its native desktop bar, or provide one optional button inside YASB. Both the integration and the native bar start off. The button uses YASB's CustomWidget callbacks. It needs a running Raybear instance in the same Windows session. It runs no background polling commands.

## Switching bars

Use Settings → Desktop bar. YASB · start / stop enables the button connection and launches an installed YASB if needed. Enable desktop bar stops YASB before enabling the Raybear strip. You can turn both off. If an older configuration enabled both, Raybear prioritizes YASB. No automatic YAML changes are part of switching.

Raybear uses yasbc.exe start and stop. It can also start yasb.exe directly when the controller is missing. If needed use Choose yasbc.exe to select the controller from your YASB installation. Run both programs at the same privilege. Raybear checks for yasb.exe in the current Windows session. It does not forcibly terminate processes.

Raybear reapplies the selected bar on startup and checks for delayed YASB launches during the first 45 seconds with the native bar enabled. It leaves startup registrations alone. For reliable switching, use Raybear as the only sign-in launcher and switch through its settings. Later changes made outside Raybear may require toggling the selection again. Launching with --no-bar skips automatic bar startup.

## Connect your existing bar

1. Quit older Raybear instances. Extract Raybear to a stable folder and run raybear.exe. Keep YASB running. Both applications should run as the same Windows user at normal privilege.
2. Open Raybear Settings → Desktop bar. Turn on YASB · start / stop. This releases the native bar and its default Alt+M binding. If your button already works and raybear.exe is at the same path, skip step 3.
3. Select Add Raybear button to YASB. Choose the active config.yaml, typically in %USERPROFILE%\\.config\\yasb. Confirm the file and backup path. Raybear makes a timestamped .bak next to the file and inserts raybear_link at the start of the left widget list. The original stylesheet and other widgets are left alone. Reload YASB if necessary.
4. Left-click raybear for search, middle-click for playback and right-click for Control Center. Playback requires Raybear Settings → Features → Media. The two panels open below the top bar on the pointer's display. Close with Escape. Raybear's own desktop bar can stay off.
5. Optionally enable Launch at sign-in in Raybear. If Raybear is closed the button does nothing. If you move the executable, remove the old button and add it again.

## Disconnect

Turn YASB off in Raybear to stop the external bar and disable button actions. To delete the widget, select Remove Raybear button from YASB, choose the same file and confirm. The removal tool preserves unrelated changes. If you edited or moved the generated block, remove the raybear_link reference and marked block manually. Review the timestamped backup before restoring it so you keep later edits.

## Manual option

Automatic editing targets the single inline left list and top-level widgets mapping used in your supplied layout. For other layouts, choose Copy widget YAML. Paste the block under the top-level widgets key and add "raybear_link" to your chosen bar's left or right list. Use an installation path without shell punctuation. If you want fewer actions, set the unwanted callbacks to "do_nothing". Manually changed blocks require manual removal.

## Short app labels

The native Raybear bar automatically displays short app names. For the external YASB bar, back up the live config.yaml and replace only the active_window block under widgets with YASB-Active-Window.yaml. Keep your existing raybear_link and media blocks. Reload YASB if needed. The snippet uses the process name and your existing rewrite format. A version that ignores rewrites may display the executable suffix. The selection of a Raybear media style has no effect on YASB itself.

Keep raybear.exe in the same location so your existing button continues to work.
