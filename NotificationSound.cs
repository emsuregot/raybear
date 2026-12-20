using System;
using System.Media;

internal static class NotificationSound
{
    // Called on the UI thread. Keep the loaded sample alive for asynchronous playback.
    static SoundPlayer player, start, end, toggleOn, toggleOff;
    internal static void Toggle(bool enabled)
    {
        if(enabled)PlayClip(ref toggleOn,"toggle-on.wav");
        else PlayClip(ref toggleOff,"toggle-off.wav");
    }
    internal static void Pomodoro(bool focus)
    {
        if(focus)PlayClip(ref start,"pomodoro-start.wav");
        else PlayClip(ref end,"pomodoro-end.wav");
    }

    internal static void Release()
    {
        if(toggleOn!=null){toggleOn.Dispose();toggleOn=null;}
        if(toggleOff!=null){toggleOff.Dispose();toggleOff=null;}
        if(start!=null){start.Dispose();start=null;}
        if(end!=null){end.Dispose();end=null;}
        if (player == null) return;
        player.Stop();
        player.Dispose();
        player = null;
    }

    internal static void Play() { PlayClip(ref player,"reminder.wav"); }
    static void PlayClip(ref SoundPlayer player,string resource)
    {
        try
        {
            if (player == null)
            {
                var stream = typeof(NotificationSound).Assembly.GetManifestResourceStream(resource);
                if (stream == null) return;
                var loaded = new SoundPlayer(stream);
                loaded.Load();
                player = loaded;
            }
            player.Play();
        }
        catch (Exception ex)
        {
            // Audio failure must never discard a completed reply or suppress the reminder.
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }
}
