using System;
using System.Media;

internal static class NotificationSound
{
    // Called on the UI thread. Keep the loaded sample alive for asynchronous playback.
    static SoundPlayer player;

    internal static void Release()
    {
        if (player == null) return;
        player.Stop();
        player.Dispose();
        player = null;
    }

    internal static void Play()
    {
        try
        {
            if (player == null)
            {
                var stream = typeof(NotificationSound).Assembly.GetManifestResourceStream("reminder.wav");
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
