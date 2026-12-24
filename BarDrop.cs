using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    BarDrop drop;
    bool sendingPlayback;
    async void Transport(string method,string key="",long ticks=0)
    {
        if(sendingPlayback || barToken==null || !opt.On("Media"))return;
        sendingPlayback=true;
        var before=barTrack;
        var job=barToken;
        var token=job.Token;
        readers++;
        try{
            bool ok=await Task.Run(()=>new MediaReader(token).Transport(method,key,ticks),token);
            if(job!=barToken)return;
            if(!ok)BarEvent("Playback control unavailable");
            if(ok && method=="TryTogglePlayPauseAsync" && barTrack!=null && barTrack==before){
                barTrack.Playing=!barTrack.Playing;RepaintMedia();
            }
            playbackVersion++;
            RequestMedia();
        }catch(OperationCanceledException){}
        catch(Exception ex){if(job==barToken)BarEvent("Playback control unavailable");System.Diagnostics.Debug.WriteLine(ex.Message);}
        finally{sendingPlayback=false;readers--;ReleaseReaders();}
    }
    void ControlsMenu(){OpenDrop(false,Rectangle.Empty);}
    void BarMusic(){OpenDrop(true,Rectangle.Empty);}
    void OpenDrop(bool music,Rectangle anchor)
    {
        if(anchor.IsEmpty){
            var strip=strips.FirstOrDefault(b=>b.Bounds.Contains(Cursor.Position.X,b.Top)
                && Screen.FromPoint(Cursor.Position).Bounds.Contains(b.Location)) ?? strips.FirstOrDefault();
            if(strip==null){Open(false);if(music)MoreMusic();else MoreControls();return;}
            anchor=strip.WidgetAnchor(music?"Media":"Control");
        }
        if(drop!=null){
            bool same=drop.Music==music && drop.AnchorBox==anchor;
            drop.Close();
            if(same)return;
        }
        Hide();
        var panel=new BarDrop(this,music,anchor);
        drop=panel;
        if(barToken==null && opt.YasbEnabled){
            barToken=new System.Threading.CancellationTokenSource();
            beat=0;barTick.Start();
        }
        panel.FormClosed+=delegate{
            if(drop!=panel)return;
            drop=null;
            if(strips.Count==0 && barToken!=null && opt.YasbEnabled){
                barTick.Stop();StopMedia();
                barToken.Cancel();retired.Add(barToken);barToken=null;ReleaseReaders();
                barAudio.Dispose();
                if(album!=null)album.Dispose();
                album=null;barTrack=null;song=songKey="";
            }
        };
        panel.Show();
        panel.Activate();
        bool listening=mediaTick.Enabled;
        RefreshBar();
        if(listening)RequestMedia();
    }

    sealed class BarDrop:Form
    {
        readonly Launcher app;
        public readonly bool Music;
        public readonly Rectangle AnchorBox;
        readonly float scale;
        readonly int width,height;
        readonly Font small,body,title,icons;
        readonly List<Tuple<Rectangle,Action>> hits=new List<Tuple<Rectangle,Action>>();
        readonly Rectangle[] sliders=new Rectangle[3];
        int brightness=-1,drag=-1,preview;
        Point mouse=new Point(-1,-1);
        static readonly Color Dim=Color.FromArgb(168,168,172),Blue=Color.FromArgb(10,132,255);
        static readonly Color Tile=Color.FromArgb(17,17,17),Over=Color.FromArgb(34,34,34);
        int P(int n){return (int)Math.Round(n*scale);}
        Rectangle R(int x,int y,int w,int h){return new Rectangle(P(x),P(y),P(w),P(h));}
        public BarDrop(Launcher owner,bool music,Rectangle anchor)
        {
            app=owner;Music=music;AnchorBox=anchor;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;StartPosition=FormStartPosition.Manual;
            BackColor=Color.Black;Text=music?"Raybear media":"Raybear Control Center";
            width=music?360:390;height=music?208:owner.opt.On("Media")?444:346;
            var area=Screen.FromRectangle(anchor).WorkingArea;
            Location=new Point(anchor.Left,anchor.Bottom);
            scale=Math.Min(Native.DisplayScale(area),
                Math.Min(area.Width/(float)width,(area.Bottom-anchor.Bottom-8)/(float)height));
            if(scale<.45f)scale=.45f;
            ClientSize=new Size(P(width),P(height));
            Location=BarLayout.Popup(area,anchor,Width,Height,P(6));
            using(var path=PanelArt.Round(0,0,Width,Height,P(34)))Region=new Region(path);
            small=new Font("Segoe UI",P(12),GraphicsUnit.Pixel);
            body=new Font("Segoe UI",P(14),GraphicsUnit.Pixel);
            title=new Font("Segoe UI",P(16),FontStyle.Bold,GraphicsUnit.Pixel);
            icons=new Font("Segoe MDL2 Assets",P(17),GraphicsUnit.Pixel);
        }
        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if(Music)return;
            try{
                brightness=await Task.Run(delegate{
                    using(var q=new ManagementObjectSearcher(@"root\WMI","SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    using(var results=q.Get())
                        foreach(ManagementObject m in results)using(m)return Convert.ToInt32(m["CurrentBrightness"]);
                    return -1;
                });
                if(!IsDisposed)Invalidate();
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        }
        protected override void OnDeactivate(EventArgs e){base.OnDeactivate(e);if(!Disposing && !IsDisposed)Close();}
        protected override bool ProcessCmdKey(ref Message m,Keys k)
        {
            if(k==Keys.Escape){Close();return true;}
            return base.ProcessCmdKey(ref m,k);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && small!=null){small.Dispose();body.Dispose();title.Dispose();icons.Dispose();}
            base.Dispose(disposing);
        }
        void Box(Graphics g,Rectangle r,Color color,int radius,bool border=false)
        {
            if(r.Width<1 || r.Height<1)return;
            using(var path=PanelArt.Round(r.X,r.Y,r.Width,r.Height,Math.Min(P(radius*2),Math.Min(r.Width,r.Height))))
            using(var brush=new SolidBrush(color)){
                g.FillPath(brush,path);
                if(border)using(var pen=new Pen(Color.FromArgb(38,38,38)))g.DrawPath(pen,path);
            }
        }
        void Label(Graphics g,Rectangle r,string s,Font f,Color c,bool center=false)
        {
            TextRenderer.DrawText(g,s,f,r,c,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|
                TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|
                (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        void Button(Graphics g,Rectangle r,string s,Font f,Action click,bool active=false,int radius=18)
        {
            Box(g,r,active?Blue:r.Contains(mouse)?Over:Tile,radius,!active);
            Label(g,r,s,f,Color.White,true);
            hits.Add(Tuple.Create(r,click));
        }
        void Launch(string uri){Close();app.Start(uri);}
        void More(){Close();app.Open(false);if(Music)app.MoreMusic();else app.MoreControls();}
        void Quick(Graphics g,int i,string glyph,string name,Action run,bool on=false)
        {
            int x=16+(i%4)*91,y=14+(i/4)*72;
            var r=R(x,y,85,46);
            Button(g,r,glyph,icons,run,on,12);
            var caption=R(x,y+46,85,22);
            Label(g,caption,name,small,Color.White,true);
            hits.Add(Tuple.Create(caption,run));
        }
        void Slider(Graphics g,int i,string glyph,int value,bool off)
        {
            int y=165+i*41;
            if(drag==i)value=preview;
            var r=R(54,y,228,34);
            sliders[i]=value<0?Rectangle.Empty:r;
            Action toggle=delegate{if(i==0)Launch("ms-settings:display");else app.AudioAction(i==2,null);};
            Button(g,R(16,y,32,32),glyph,icons,toggle,off);
            Box(g,R(54,y+14,228,6),Over,3);
            if(value>=0){
                int w=Math.Min(228,228*value/100);
                Box(g,R(54,y+14,w,6),off?Dim:Blue,3);
                Box(g,R(47+w,y+10,14,14),Color.White,7);
            }
            Label(g,R(286,y,49,34),value<0?"—":value+"%",small,Dim,true);
            Button(g,R(342,y,32,32),"\uE76C",icons,()=>Launch(i==0?"ms-settings:display":"ms-settings:sound"));
        }
        static string Stamp(TimeSpan t){return ((int)t.TotalMinutes)+":"+t.Seconds.ToString("00");}
        void Media(Graphics g,int y)
        {
            var t=app.barTrack;
            int size=Music?80:58;
            var art=R(16,y,size,size);
            Box(g,art,Tile,12);
            if(t!=null && app.album!=null){
                var saved=g.Save();
                using(var path=PanelArt.Round(art.X,art.Y,art.Width,art.Height,P(22)))g.SetClip(path,CombineMode.Intersect);
                g.DrawImage(app.album,art);
                g.Restore(saved);
            }else Label(g,art,"\uE8D6",icons,Dim,true);
            int x=30+size,w=Music?width-x-18:width-x-148;
            Label(g,R(x,y+3,w,24),t!=null?t.Title:app.opt.On("Media")?"No media":"Media disabled",title,Color.White);
            Label(g,R(x,y+28,w,21),t==null?"":t.Artist,body,Dim);
            if(Music){
                if(t!=null){
                    string src=t.Source.Split('!')[0].Split('_')[0];
                    if(PlaybackRule.IsSpotify(t.Source))src="Spotify";
                    if(t.Source.IndexOf("firefox",StringComparison.OrdinalIgnoreCase)>=0)src="Firefox";
                    Label(g,R(x,y+52,w,20),src,small,src=="Spotify"?Color.LightGreen:src=="Firefox"?Color.SandyBrown:Dim);
                    if(t.Duration.TotalSeconds>0){
                        var pos=t.Position<TimeSpan.Zero?TimeSpan.Zero:t.Position>t.Duration?t.Duration:t.Position;
                        Label(g,R(16,107,51,24),Stamp(pos),small,Dim);
                        Label(g,R(298,107,50,24),Stamp(t.Duration),small,Dim,true);
                        var trackArea=R(67,108,226,22);
                        hits.Add(Tuple.Create(trackArea,(Action)delegate{
                            double part=(mouse.X-trackArea.Left)/(double)trackArea.Width;
                            app.Transport("TryChangePlaybackPositionAsync",t.Key,(long)(t.Duration.Ticks*Math.Min(1,Math.Max(0,part))));
                        }));
                        Box(g,R(67,117,226,4),Over,2);
                        Box(g,R(67,117,(int)(226*pos.TotalSeconds/t.Duration.TotalSeconds),4),Color.White,2);
                    }
                }
                Button(g,R(312,155,30,30),"\uE712",icons,More);
            }
            if(!app.opt.On("Media"))return;
            int bx=Music?119:252,by=Music?151:y+12;
            Button(g,R(bx,by,36,36),"\uE892",icons,()=>app.Transport("TrySkipPreviousAsync"));
            Button(g,R(bx+43,by,36,36),t!=null && t.Playing?"\uE769":"\uE768",icons,()=>app.Transport("TryTogglePlayPauseAsync"));
            Button(g,R(bx+86,by,36,36),"\uE893",icons,()=>app.Transport("TrySkipNextAsync"));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;hits.Clear();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            Box(g,new Rectangle(1,1,Width-2,Height-2),Color.Black,17,true);
            if(Music){Media(g,16);return;}
            Quick(g,0,app.micMuted?"\uEC54":"\uE720","Mic mute",()=>app.AudioAction(true,null),app.micMuted);
            Quick(g,1,"\uE701","Network",()=>Launch("ms-settings:network"));
            Quick(g,2,"\uE702","Bluetooth",()=>Launch("ms-settings:bluetooth"));
            Quick(g,3,"\uE708","Focus",()=>Launch("ms-settings:quiethours"));
            Quick(g,4,app.muted?"\uE74F":"\uE767","Mute",()=>app.AudioAction(false,null),app.muted);
            Quick(g,5,"\uE790","Theme",delegate{Close();app.Open(false);app.PickTheme();});
            Quick(g,6,"\uE8C8","Screenshot",delegate{Close();app.Later(()=>Native.Chord(Keys.LWin,Keys.ShiftKey,Keys.S),false);});
            Quick(g,7,"\uE91B","Wallpaper",()=>Launch("ms-settings:personalization-background"));
            Slider(g,0,"\uE706",brightness,false);
            Slider(g,1,app.muted?"\uE74F":"\uE767",app.volumeLevel,app.muted);
            Slider(g,2,app.micMuted?"\uEC54":"\uE720",app.micLevel,app.micMuted);
            Button(g,R(16,292,271,38),"Power plans",body,()=>Launch("powercfg.cpl"),false,12);
            Button(g,R(296,292,78,38),"More",body,More,false,12);
            if(height>346){
                Box(g,R(16,345,358,1),Over,1);
                Media(g,363);
            }
        }
        void PreviewLevel(int x)
        {
            var r=sliders[drag];
            preview=Math.Max(0,Math.Min(100,(int)Math.Round((x-r.Left)*100.0/r.Width)));
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            for(int i=0;i<3;i++)if(sliders[i].Contains(e.Location)){drag=i;Capture=true;PreviewLevel(e.X);return;}
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);mouse=e.Location;
            if(drag>=0)PreviewLevel(e.X);
            Cursor=hits.Any(h=>h.Item1.Contains(mouse))||sliders.Any(r=>r.Contains(mouse))?Cursors.Hand:Cursors.Default;
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);mouse=new Point(-1,-1);Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left)return;
            mouse=e.Location;
            try{
                if(drag>=0){
                    PreviewLevel(e.X);int i=drag;drag=-1;Capture=false;
                    if(i==0){brightness=preview;app.Brightness(preview);}
                    else app.AudioAction(i==2,preview);
                }else{
                    var hit=hits.FirstOrDefault(h=>h.Item1.Contains(e.Location));
                    if(hit!=null)hit.Item2();
                }
            }catch(Exception ex){app.BarEvent(ex.Message);}
            if(!IsDisposed)Invalidate();
        }
    }
}
