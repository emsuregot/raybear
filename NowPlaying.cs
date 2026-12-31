using System;
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

// Resolve Windows Runtime contracts on demand so the portable .NET Framework
// build works without a Windows SDK or a background helper process.
internal sealed class MediaReader
{
    const string Media = "Windows.Media.Control.GlobalSystemMediaTransportControlsSession";
    const string Streams = "Windows.Storage.Streams.";
    readonly CancellationToken token;
    readonly object manager;
    readonly Type managerType, sessionType, info;
    static Type Contract(string name)
    {
        return Type.GetType(name + ", " + name.Substring(0,name.LastIndexOf('.')) +
            ", ContentType=WindowsRuntime", true);
    }
    public MediaReader(CancellationToken cancel)
    {
        token = cancel;
        info = Contract("Windows.Foundation.IAsyncInfo");
        managerType = Contract(Media+"Manager");
        sessionType = Contract(Media);
        manager = Result(managerType,null,"RequestAsync");
    }
    static object Get(Type type, object obj, string key)
    {
        return type.GetProperty(key).GetValue(obj,null);
    }
    object Result(Type owner, object target, string method, params object[] args)
    {
        token.ThrowIfCancellationRequested();
        MethodInfo call = owner.GetMethod(method);
        object op = call.Invoke(target,args);
        var watch = Stopwatch.StartNew();
        while (Convert.ToInt32(Get(info,op,"Status")) == 0)
        {
            if (token.IsCancellationRequested || watch.ElapsedMilliseconds > 2000)
            {
                info.GetMethod("Cancel").Invoke(op,null);
                token.ThrowIfCancellationRequested();
                throw new TimeoutException();
            }
            token.WaitHandle.WaitOne(15);
        }
        return call.ReturnType.GetMethod("GetResults").Invoke(op,null);
    }
    public sealed class Track
    {
        public string Key, Title, Artist, Source;
        public bool Playing;
        public TimeSpan Position,Duration;
        public object Properties;
    }
    public Track Read(bool spotify,bool bar=false,bool timelineNeeded=true)
    {
        token.ThrowIfCancellationRequested();
        var sessions = spotify ? (IEnumerable)managerType.GetMethod("GetSessions").Invoke(manager,null)
            : new object[] { managerType.GetMethod("GetCurrentSession").Invoke(manager,null) };
        foreach(object session in sessions)
        {
            if(session==null) continue;
            string source = (string)Get(sessionType,session,"SourceAppUserModelId");
            if(spotify && !PlaybackRule.IsSpotify(source)) continue;
            var playback = sessionType.GetMethod("GetPlaybackInfo").Invoke(session,null);
            if(playback==null)continue;
            string status=Get(Contract(Media+"PlaybackInfo"),playback,"PlaybackStatus").ToString();
            if(status!="Playing" && !(bar && status=="Paused"))continue;
            var properties = Result(sessionType,session,"TryGetMediaPropertiesAsync");
            if(properties==null) continue;
            Type type = Contract(Media+"MediaProperties");
            string title = PlaybackRule.Line((string)Get(type,properties,"Title"));
            if(title.Length==0) continue;
            string artist = PlaybackRule.Line((string)Get(type,properties,"Artist"));
            if(artist.Length==0) artist = PlaybackRule.Line((string)Get(type,properties,"AlbumArtist"));
            var track=new Track { Source=source??"", Playing=status=="Playing", Title=title, Artist=artist, Properties=properties,
                Key=source+"\n"+title+"\n"+artist };
            if(bar && timelineNeeded)try {
                var timeline=sessionType.GetMethod("GetTimelineProperties").Invoke(session,null);
                var tt=Contract(Media+"TimelineProperties");
                track.Position=(TimeSpan)Get(tt,timeline,"Position");
                track.Duration=(TimeSpan)Get(tt,timeline,"EndTime");
                if(track.Playing){
                    var updated=(DateTimeOffset)Get(tt,timeline,"LastUpdatedTime");
                    var delta=DateTimeOffset.UtcNow-updated;
                    if(delta>TimeSpan.Zero && delta<track.Duration)track.Position+=delta;
                }
            }catch(Exception ex){Debug.WriteLine(ex.Message);}
            return track;
        }
        return null;
    }
    public bool Transport(string method,string expectedKey,long ticks)
    {
        var session=managerType.GetMethod("GetCurrentSession").Invoke(manager,null);
        if(session==null)return false;
        if(method=="TryChangePlaybackPositionAsync"){
            var track=Read(false,true);
            if(track==null || track.Key!=expectedKey)return false;
            return (bool)Result(sessionType,session,method,ticks);
        }
        return (bool)Result(sessionType,session,method);
    }
    public Bitmap Artwork(Track track)
    {
        object stream=null, reader=null;
        try
        {
            object thumb = Get(Contract(Media+"MediaProperties"),track.Properties,"Thumbnail");
            if(thumb==null) return null;
            stream = Result(Contract(Streams+"IRandomAccessStreamReference"),thumb,"OpenReadAsync");
            ulong size = (ulong)Get(Contract(Streams+"IRandomAccessStream"),stream,"Size");
            if(size==0 || size>4194304) return null;
            var type = Contract(Streams+"DataReader");
            reader = type.GetConstructor(new[]{Contract(Streams+"IInputStream")}).Invoke(new[]{stream});
            uint length = (uint)Result(type,reader,"LoadAsync",(uint)size);
            if(length!=size) return null;
            byte[] bytes=new byte[length];
            type.GetMethod("ReadBytes").Invoke(reader,new object[]{bytes});
            using(var ms=new MemoryStream(bytes))
            using(var image=Image.FromStream(ms))
            {
                if(image.Width>4096 || image.Height>4096) return null;
                int side=Math.Min(384,Math.Max(image.Width,image.Height));
                var tile=new Bitmap(side,side);
                try{
                    using(var g=Graphics.FromImage(tile)){
                        g.Clear(Color.FromArgb(16,16,16));
                        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(image,PopupLayout.FitCover(image.Width,image.Height,side));
                    }
                    return tile;
                }catch{tile.Dispose();throw;}
            }
        }
        catch(Exception ex) { Debug.WriteLine(ex.Message); return null; }
        finally
        {
            if(reader is IDisposable) ((IDisposable)reader).Dispose();
            else if(stream is IDisposable) ((IDisposable)stream).Dispose();
        }
    }
}

partial class Launcher
{
    CancellationTokenSource playingJob;
    ReminderPopup playingBar;
    void StopPlayingBar()
    {
        if(playingJob!=null) playingJob.Cancel();
        if(playingBar!=null && !playingBar.IsDisposed) playingBar.Close();
        playingBar=null;
    }

    // Capture the previous song before launching a URI. A search by itself
    // is never evidence of playback. No requests run when the feature is off.
    async void PlayWithBar(bool spotify, Action launch)
    {
        if(!opt.NowPlaying) { launch(); return; }
        StopPlayingBar();
        var job = playingJob = new CancellationTokenSource();
        var token = job.Token;
        Bitmap art=null;
        try
        {
            MediaReader reader=null;
            string before=null;
            var baseline=Task.Run(delegate {
                try {
                    var media=new MediaReader(token);
                    var previous=media.Read(spotify);
                    before=previous==null ? null : previous.Key;
                    reader=media;
                } catch(Exception ex) { Debug.WriteLine(ex.Message); }
            });
            bool ready = await Task.WhenAny(baseline,Task.Delay(300))==baseline;
            if(IsDisposed || Disposing) return;
            if(!token.IsCancellationRequested || !spotify) {
                try { launch(); } catch(Exception ex) { Notice(ex.Message); return; }
            }
            if(!ready) { job.Cancel(); await baseline; return; }
            if(reader==null || token.IsCancellationRequested) return;
            var watch=Stopwatch.StartNew();
            string candidate=null;
            while(watch.Elapsed.TotalSeconds < (spotify ? 60 : 8))
            {
                await Task.Delay(spotify ? 700 : 350,token);
                var song = await Task.Run(()=>reader.Read(spotify),token);
                if(song==null) { candidate=null; continue; }
                if(!PlaybackRule.Confirmed(before,candidate,song.Key)) { candidate=song.Key; continue; }
                art = await Task.Run(()=>reader.Artwork(song),token);
                if(token.IsCancellationRequested || IsDisposed || !opt.NowPlaying || confirmation!=null || activeReminder!=null || caffeineBar!=null) return;
                var popup = new ReminderPopup(song.Title, Icon, Theme.Current.EffectiveFont(opt.Font),song.Artist,art);
                art=null;
                playingBar=popup;
                popup.FormClosed+=delegate { if(playingBar==popup){playingBar=null;RefreshPomo();} };
                RefreshPomo(); popup.Show();
                try {
                    for(int i=0;i<6 && !popup.IsDisposed;i++) {
                        await Task.Delay(1000,token);
                        if(popup.IsDisposed) return;
                        var current=await Task.Run(()=>reader.Read(spotify),token);
                        if(current==null || current.Key!=song.Key) break;
                    }
                } finally { if(!popup.IsDisposed) popup.Dismiss(); }
                return;
            }
        }
        catch(OperationCanceledException) {}
        catch(Exception ex) { Debug.WriteLine(ex.Message); }
        finally {
            if(art!=null) art.Dispose();
            if(playingJob==job) playingJob=null;
            job.Dispose();
        }
    }
}
