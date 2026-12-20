# Google Calendar for Raybear 0.20.0

On a new profile, press **Ctrl+,** in Raybear to enable the features you want. Under **Command prefix**, choose a symbol or type your own, then press Enter. With a dot prefix, use `.todo` wherever this guide shows `!todo`. Open `keybinds` to see your actual prefix. Ctrl+D hides or restores a command in search.

Create a timed event on your primary Google Calendar with one command. This extension starts disconnected and is independent of Raybear AI. It needs an internet connection. It creates Calendar events. See Extensions.md for agenda, editing and free time.

## 1. Set up Google access

This build uses your own Google Cloud desktop client. No developer account credentials come with the ZIP. Skip to step 2 if you already have a desktop OAuth JSON for a project with Calendar enabled.

1. In [Google Cloud](https://console.cloud.google.com/projectcreate), create or choose a project. Keep that project selected throughout setup.
2. Open [Google Calendar API](https://console.cloud.google.com/apis/library/calendar-json.googleapis.com) and click **Enable**.
3. Open [Google Auth Platform](https://console.cloud.google.com/auth/overview). If prompted, click **Get started**, supply an app name such as Raybear Personal, your support email and contact address, and complete the setup. For a personal Gmail account select **External**.
4. Under [Audience](https://console.cloud.google.com/auth/audience), add your own Google email as a **Test user** if the app is in Testing. Under [Data Access](https://console.cloud.google.com/auth/scopes), add the scope `https://www.googleapis.com/auth/calendar.events.owned` and save.
5. Go to [Clients](https://console.cloud.google.com/auth/clients) → **Create client** → **Desktop app**. Name it Raybear Windows, create it and download the client JSON. Keep this file private. Use a desktop client, not a web client, API key or service account.

## 2. Connect Raybear

1. Quit the old tray copy, extract the ZIP, run raybear.exe and press Alt+Space.
2. Search for `raybear:extensions`, or open `raybear:settings` → **Extensions**.
3. Choose **Google Calendar** → **Connect · choose Google Desktop JSON**. Select the JSON file.
4. In the browser, review the requested permission and choose the account whose primary calendar you want to use. Approve only if you recognize the project and requested access. The callback uses a temporary local loopback port. Finish within three minutes.
5. Wait for the Raybear connected notice or check that Google Calendar shows **On**. Connecting alone creates no events.

## 3. Add an event

Type a command in the launcher. Verify the date and time shown in the result. Press Enter once. The success notification follows a response from Google. Check **Open Google Calendar** to verify the event.

| Example | Result |
| --- | --- |
| `!todo task 9-13` | Today, 09:00 to 13:00, titled task |
| `!todo tomorrow Finish edit 14:30-16` | Tomorrow, 14:30 to 16:00 |
| `!todo 2027-01-02 Read 20-21:15` | January 2, 2027, 20:00 to 21:15 |

Raybear uses the Windows local time zone and sends an explicit offset for each time. A bare time range always means today, even if the start time has passed. Use 24-hour time. End must be later than start, up to 24:00. Overnight ranges and ambiguous or skipped daylight-saving times are unsupported. The event follows your Google Calendar defaults. Use !agenda to edit or delete it.

## Pause or remove

- **All extensions** pauses extension commands globally. The individual preferences remain saved.
- **Disable Google Calendar** pauses only Calendar. Enable it again without reimporting the file while authorization remains valid.
- **Remove Google Calendar from Raybear** → **Delete local connection** removes the locally stored client configuration and refresh token. The built-in connector remains available to reconnect. Existing Google events and your original downloaded JSON stay intact.
- To revoke account access at Google, visit [Google account connections](https://myaccount.google.com/connections) and remove the permission for your project.

## Privacy and troubleshooting

Google's requested scope allows viewing, creating, changing and deleting events on calendars you own. This version can read, insert, edit and delete events on the primary calendar at your request. The submitted event title and times go to Google. The extension uses browser sign-in with PKCE and stores the connection using Windows current-user data protection in `%LOCALAPPDATA%\raybear\extensions\google-calendar.dat`. Do not share this file or the downloaded JSON.

If Google refuses access, check the project's API status, OAuth audience and test user. External apps in Testing generally require reconnection after seven days for this scope. If a request times out, check Calendar before retrying. An identical immediate retry uses the same event ID for two minutes in the same session. Closing the app, reconnecting or creating a different event resets this protection. Cancelling cannot retract a request already received by Google.

The connector was checked with simulated responses. A live Google sign-in and event creation on Windows still need verification.

[Google setup guide](https://developers.google.com/workspace/calendar/api/quickstart/python) · [Google Calendar permissions](https://developers.google.com/workspace/calendar/api/auth) · [Desktop OAuth](https://developers.google.com/identity/protocols/oauth2/native-app)
