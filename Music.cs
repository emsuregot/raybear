using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;

partial class Launcher
{
    readonly string musicFile=Path.Combine(home,"extensions","spotify.dat");
    CancellationTokenSource musicCancel;
    bool musicBusy { get { return musicCancel!=null; } }
    bool MusicOn {get{return opt.ExtensionsEnabled && opt.SpotifyEnabled;}}
    void MusicMenu(){Push(MusicRows(),"Spotify");}
    bool PlaybackReady(){
        try{return File.Exists(musicFile) && SpotifyAccess.Load(musicFile).canPlay;}
        catch{return false;}
    }
    void ToggleBackground(){
        opt.SpotifyBackground=!opt.SpotifyBackground;
        if(!Save(config,opt))opt.SpotifyBackground=!opt.SpotifyBackground;
        SetPage(MusicRows(),"Spotify","",selected);
    }
    void MusicEnable(bool enabled)
    {
        bool old=opt.SpotifyEnabled;opt.SpotifyEnabled=enabled;
        if(!Save(config,opt))opt.SpotifyEnabled=old;
        if(!MusicOn) StopPlayingBar();
        BindKeys();SetPage(MusicRows(),"Spotify","",0);
    }
    List<Entry> MusicRows()
    {
        var list=new List<Entry>();bool connected=File.Exists(musicFile);
        if(musicBusy){list.Add(new Entry("Cancel Spotify request",delegate{if(musicBusy)musicCancel.Cancel();}));return list;}
        if(!opt.ExtensionsEnabled)list.Add(new Entry("All extensions off · go back to enable",GoBack));
        else list.Add(new Entry(MusicOn?"Disable Spotify":"Enable Spotify",()=>MusicEnable(!opt.SpotifyEnabled)));
        if(MusicOn)
        {
            list.Add(new Entry("Background playback · "+opt.Display("!play"),ToggleBackground,"♫",opt.SpotifyBackground?"On":"Off"));
            if(opt.SpotifyBackground && !PlaybackReady())
                list.Add(new Entry("Connect for playback · Premium required",ConnectMusic,"♫","Allow"));
            list.Add(new Entry("Search in Spotify",()=>CommandDraft(opt.Display("!spotify ")),"♫","App"));
            foreach(var v in new[]{"!play ","!album ","!playlist "})
            {
                string cmd=opt.Display(v);
                list.Add(new Entry(cmd,()=>CommandDraft(cmd),"♫",connected?"Raybear":"App"));
            }
            list.Add(new Entry((connected?"Reconnect":"Connect")+" Spotify · in-app results",ConnectMusic,"♫"));
            list.Add(new Entry("Spotify developer dashboard",()=>Start("https://developer.spotify.com/dashboard"),"↗"));
        }
        list.Add(new Entry("Remove Spotify connection and disable",delegate {
            if(musicBusy)return;
            File.Delete(musicFile+".tmp");File.Delete(musicFile);grantedPlayback=null;MusicEnable(false);
        },"×"));
        return list;
    }
    async void ConnectMusic()
    {
        if(!MusicOn || musicBusy)return;
        string id=null;bool old=stayOpen;stayOpen=true;
        try{
            using(var f=new BearForm("Spotify search",540,235,Icon)){
                f.LabelAt("Spotify Web API client ID",20,10,500,36,true);
                f.LabelAt("Register http://127.0.0.1:8000/ as the redirect URI.",20,56,500,25);
                var box=f.Field(20,90,500,34,false);
                try{if(File.Exists(musicFile))box.Text=SpotifyAccess.Load(musicFile).client;}catch{}
                if(opt.SpotifyBackground)f.Text="Spotify playback · Premium required";
                var msg=f.LabelAt("Only paste the public Client ID here.",20,125,500,30);
                f.ButtonAt("Connect",390,168,130,delegate{
                    if(!Regex.IsMatch(box.Text.Trim(),"^[a-fA-F0-9]{32}$")){msg.Text="Enter the 32-character Client ID.";return;}
                    id=box.Text.Trim();f.Close();
                },true);
                f.ShowDialog(this);
            }
        }finally{stayOpen=old;}
        if(id==null)return;
        var job=musicCancel=new CancellationTokenSource();
        Hide();string message;
        try{
            await Task.Run(()=>new SpotifyAccess{client=id,canPlay=opt.SpotifyBackground}.Connect(musicFile,job.Token));
            grantedPlayback=null;
            message="Spotify connected · try "+opt.Prefix+"play Radiohead";
        }
        catch(Exception ex){message=ApiError(ex);}
        finally {musicCancel=null;job.Dispose();}
        if(!IsDisposed){
            if(Visible && page=="Spotify")SetPage(MusicRows(),"Spotify","",0);
            else if(Visible && source==root && opt.SpotifyBackground)Filter();
            Notice(message);
        }
    }
    bool MusicQuery(string q)
    {
        var parts=q.Split(new[]{' ','\t'},2);string cmd=parts[0].ToLowerInvariant();
        if(cmd=="!song")cmd="!play";
        if(!new[]{"!play","!album","!playlist","!spotify"}.Contains(cmd))return false;
        shown.Clear();
        if(!MusicOn || musicBusy){shown.Add(new Entry(musicBusy?"Spotify busy · manage":"Enable Spotify",MusicMenu));return true;}
        string kind=cmd=="!play"?"track":cmd.Substring(1);
        string term=parts.Length==2?parts[1].Trim():"";
        if(term==""){shown.Add(new Entry("Type a search after "+opt.Display(cmd),()=>CommandDraft(opt.Display(cmd)+" ")));return true;}
        if(kind=="track" && opt.SpotifyBackground){
            if(!File.Exists(musicFile) || !PlaybackReadyCached())
                shown.Add(new Entry("Connect for background playback · Premium",ConnectMusic,"♫","Spotify"));
            else {
                shown.Add(new Entry("Play top match · "+term,()=>BackgroundTrack(term,null),"♫","Background"));
                shown.Add(new Entry("Choose a track · "+term,()=>FindMusic(kind,term),"♫","Spotify"));
            }
            shown.Add(new Entry("Open Spotify search · "+term,()=>Spotify(term),"♫","App"));
            return true;
        }
        if(kind!="spotify" && File.Exists(musicFile))
            shown.Add(new Entry("Find "+kind+"s · "+term,()=>FindMusic(kind,term),"♫","Spotify"));
        shown.Add(new Entry("Open Spotify search · "+term,()=>Spotify(term),"♫","App"));
        if(kind!="spotify" && !File.Exists(musicFile))shown.Add(new Entry("Connect for filtered results inside Raybear",MusicMenu));
        return true;
    }
    bool? grantedPlayback;
    bool PlaybackReadyCached(){
        if(!grantedPlayback.HasValue)grantedPlayback=PlaybackReady();
        return grantedPlayback.Value;
    }
    void BackgroundTrack(string term,string id){
        if(!MusicOn || musicBusy || !opt.SpotifyBackground)return;
        Hide();
        PlayWithBar(true,()=>SendTrack(term,id));
    }
    async void SendTrack(string term,string id){
        if(!MusicOn || musicBusy || !opt.SpotifyBackground || IsDisposed)return;
        var job=musicCancel=new CancellationTokenSource();
        string error=null;
        try{
            bool found=await Task.Run(()=>SpotifyAccess.Load(musicFile).Play(musicFile,term,id,job.Token));
            if(!found)error="No matching Spotify track";
        }catch(UnauthorizedAccessException){error="Reconnect Spotify to allow playback";}
        catch(OperationCanceledException){return;}
        catch(System.Net.WebException ex){
            var reply=ex.Response as System.Net.HttpWebResponse;
            int code=reply==null?0:(int)reply.StatusCode;
            if(code==404 || code==403 || code==401){
                reply.Dispose();
                error=code==404?"No active device · start Spotify on your PC and try again":
                      code==403?"Spotify denied playback · check Premium and device access":
                      "Reconnect Spotify in Extensions";
            }else error=ApiError(ex);
        }catch(Exception){error="Spotify playback failed · check connection";}
        finally{musicCancel=null;job.Dispose();}
        if(!IsDisposed && !Disposing){
            if(error!=null){StopPlayingBar();Notice(error);}
            if(Visible && page=="Spotify")SetPage(MusicRows(),"Spotify","",0);
            else if(Visible && source==root && shown.Count==1 && shown[0].Name=="Spotify busy · manage")Filter();
        }
    }
    async void FindMusic(string kind,string term)
    {
        if(!MusicOn || musicBusy)return;
        var job=musicCancel=new CancellationTokenSource();
        var pending=new List<Entry>{new Entry("Searching Spotify · Enter to cancel",delegate{if(musicCancel==job)job.Cancel();})};
        Push(pending,"Spotify search");
        var rows=new List<Entry>();
        try{
            var hits=await Task.Run(()=>SpotifyAccess.Load(musicFile).Search(musicFile,kind,term,job.Token));
            job.Token.ThrowIfCancellationRequested();
            foreach(var hit in hits){
                string uri="spotify:"+kind+":"+hit.id;
                if(kind=="track" && opt.SpotifyBackground)
                    rows.Add(new Entry(hit.Label,()=>BackgroundTrack(term,hit.id),"♫","Background"));
                else rows.Add(new Entry(hit.Label,()=>Spotify(term,uri),"♫",kind));
            }
            if(rows.Count==0)rows.Add(new Entry("No matches",GoBack));
        }catch(Exception ex){rows.Add(new Entry(ApiError(ex),MusicMenu));}
        finally{musicCancel=null;job.Dispose();}
        rows.Add(new Entry("Open Spotify search · "+term,()=>Spotify(term),"♫","App"));
        if(!IsDisposed && source==pending)SetPage(rows,"Spotify · "+kind,input.Text,0);
    }
}
