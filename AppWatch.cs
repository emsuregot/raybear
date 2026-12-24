using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

// Owns all filesystem subscriptions. Callback runs on the pool, never on the UI thread.
internal sealed class AppWatch : IDisposable
{
    internal static readonly Environment.SpecialFolder[] Roots={
        Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms,
        Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory
    };
    internal static bool Recursive(Environment.SpecialFolder folder)
    {
        return folder==Environment.SpecialFolder.Programs || folder==Environment.SpecialFolder.CommonPrograms;
    }
    internal static bool Launchable(string path)
    {
        var ext=Path.GetExtension(path);
        return (String.Equals(ext,".lnk",StringComparison.OrdinalIgnoreCase) ||
            String.Equals(ext,".exe",StringComparison.OrdinalIgnoreCase) ||
            String.Equals(ext,".appref-ms",StringComparison.OrdinalIgnoreCase)) &&
            Path.GetFileName(path).IndexOf("uninstall",StringComparison.OrdinalIgnoreCase)<0;
    }

    readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
    readonly object gate=new object();
    readonly Timer timer;
    readonly Action refresh;
    bool disposed,followUp;
    long due;
    readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
    internal AppWatch(Action refresh)
    {
        this.refresh=refresh;
        timer=new Timer(Fire,null,Timeout.Infinite,Timeout.Infinite);
    }
    internal void Start()
    {
        foreach(var folder in Roots){
            string path=Environment.GetFolderPath(folder);
            Watch(path,Recursive(folder),false);
        }
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(local.Length>0)Watch(Path.Combine(local,"Packages"),false,true);
    }
    internal void Watch(string path,bool recursive,bool packages)
    {
        if(String.IsNullOrEmpty(path) || !Directory.Exists(path))return;
        FileSystemWatcher w=null;
        try{
            w=new FileSystemWatcher(path,"*");
            w.IncludeSubdirectories=recursive;
            w.NotifyFilter=packages?NotifyFilters.DirectoryName:
                NotifyFilters.FileName|NotifyFilters.LastWrite|(recursive?NotifyFilters.DirectoryName:0);
            FileSystemEventHandler change=(sender,e)=>{
                if(packages || Launchable(e.FullPath) || (recursive && e.ChangeType!=WatcherChangeTypes.Changed))
                    Signal(packages);
            };
            w.Created+=change;w.Deleted+=change;
            if(!packages)w.Changed+=change;
            w.Renamed+=(sender,e)=>{
                if(packages || recursive || Launchable(e.OldFullPath) || Launchable(e.FullPath))Signal(packages);
            };
            w.Error+=(sender,e)=>Signal(true);
            w.EnableRaisingEvents=true;
            watchers.Add(w);
        }catch(Exception ex){
            if(w!=null)w.Dispose();
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }
    internal void Signal(bool package)
    {
        lock(gate){
            if(disposed)return;
            // Package registration can finish after the directory appears.
            followUp|=package;
            due=clock.ElapsedMilliseconds+850;
            timer.Change(850,Timeout.Infinite);
        }
    }
    void Fire(object state)
    {
        lock(gate){
            if(disposed)return;
            long wait=due-clock.ElapsedMilliseconds;
            if(wait>0){timer.Change((int)wait,Timeout.Infinite);return;}
            if(followUp){
                followUp=false;
                due=clock.ElapsedMilliseconds+6000;
                timer.Change(6000,Timeout.Infinite);
            }
        }
        refresh();
    }
    public void Dispose()
    {
        lock(gate){
            if(disposed)return;
            disposed=true;timer.Dispose();
        }
        foreach(var w in watchers)w.Dispose();
        watchers.Clear();
    }
}
