using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;

partial class Launcher
{
    static readonly string[] actionsYasb={"open","media","control"};
    static string SignalName(string action){return @"Local\Raybear.Yasb."+action;}
    readonly List<EventWaitHandle> signals=new List<EventWaitHandle>();
    readonly List<RegisteredWaitHandle> waits=new List<RegisteredWaitHandle>();
    internal static int SignalYasb(string argument)
    {
        string action=argument.Substring("--yasb-".Length);
        if(!actionsYasb.Contains(action))return 2;
        try{using(var ev=EventWaitHandle.OpenExisting(SignalName(action)))return ev.Set()?0:1;}
        catch(WaitHandleCannotBeOpenedException){return 1;}
        catch(UnauthorizedAccessException){return 1;}
    }
    void ReleaseYasb()
    {
        foreach(var wait in waits)wait.Unregister(null);
        waits.Clear();
        foreach(var ev in signals)ev.Dispose();
        signals.Clear();
    }
    void BindYasb()
    {
        ReleaseYasb();
        if(!opt.YasbEnabled)return;
        try{
            foreach(string name in actionsYasb){
                string action=name;
                var ev=new EventWaitHandle(false,EventResetMode.AutoReset,SignalName(action));
                signals.Add(ev);
                waits.Add(ThreadPool.RegisterWaitForSingleObject(ev,delegate(object state,bool timeout){
                    try{BeginInvoke(new Action(()=>YasbClick(action)));}
                    catch(InvalidOperationException){}
                },null,Timeout.Infinite,false));
            }
        }catch(Exception ex){ReleaseYasb();Notice("YASB connection unavailable · "+ex.Message);}
    }
    void YasbClick(string action)
    {
        if(IsDisposed || Disposing || !opt.YasbEnabled)return;
        if(action=="open"){Open(false);return;}
        if(action=="media" && !opt.On("Media"))return;
        var point=Cursor.Position;
        var screen=Screen.FromPoint(point);
        int bottom=screen.WorkingArea.Top;
        if(bottom<=screen.Bounds.Top)bottom=point.Y+12;
        if(drop!=null && drop.Music==(action=="media")){drop.Close();return;}
        OpenDrop(action=="media",new Rectangle(point.X-1,bottom-1,1,1));
    }
    void ConfigureYasb(bool remove)
    {
        bool old=stayOpen;stayOpen=true;
        try{
            using(var dlg=new OpenFileDialog{Title="Choose your YASB configuration",Filter="YASB configuration|*.yaml;*.yml",
                InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".config","yasb")}){
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                string file=dlg.FileName;
                if(new FileInfo(file).Length>1048576)throw new FormatException("Configuration exceeds 1 MB");
                byte[] bytes=File.ReadAllBytes(file);
                bool bom=bytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble());
                var utf=new UTF8Encoding(bom,true);
                string source=utf.GetString(bytes,bom?3:0,bytes.Length-(bom?3:0));
                string result=YasbConfig.Change(source,Application.ExecutablePath,remove);
                string backup=file+".raybear-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".bak";
                string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                if(MessageBox.Show(this,(remove?"Remove the Raybear button from ":"Add a Raybear button to ")+file+
                    "?\n\nBackup\n"+backup,"Raybear · YASB",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                try{
                    File.WriteAllText(temp,result,utf);
                    if(!File.ReadAllBytes(file).SequenceEqual(bytes))throw new IOException("Configuration changed. Please retry.");
                    File.Replace(temp,file,backup);
                }finally{if(File.Exists(temp))File.Delete(temp);}
                Notice(remove?"YASB widget removed":"YASB widget added · reload YASB if needed",false);
            }
        }catch(Exception ex){Notice(ex.Message,false);}
        finally{stayOpen=old;}
    }
}
