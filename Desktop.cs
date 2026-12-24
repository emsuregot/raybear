using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using System.Windows.Forms;

partial class Launcher
{
    sealed class DesktopWindow
    {
        public IntPtr Handle;
        public uint Pid;
        public string Title, App;
    }
    delegate bool WindowCallback(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hwnd, StringBuilder title, int length);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetStyle(IntPtr hwnd, int index);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    List<DesktopWindow> WindowsList()
    {
        var result = new List<DesktopWindow>();
        var names=new Dictionary<uint,string>();
        var text=new StringBuilder(1024);
        int self; using(var current=Process.GetCurrentProcess())self=current.Id;
        EnumWindows(
            (h, data) =>
            {
                try
                {
                    if (!IsWindowVisible(h) || (GetStyle(h, -20) & 0x80) != 0)
                        return true;
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid == self || pid == 0)
                        return true;
                    int cloaked;
                    if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0)
                        return true;
                    text.Clear();
                    if(GetWindowText(h,text,text.Capacity)==0)return true;
                    string title=text.ToString(),name;
                    if(title=="Program Manager")return true;
                    if(!names.TryGetValue(pid,out name)){
                        using(var p=Process.GetProcessById((int)pid))name=p.ProcessName;
                        names[pid]=name;
                    }
                    result.Add(new DesktopWindow{Handle=h,Title=title,Pid=pid,App=name});
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
                return true;
            },
            IntPtr.Zero);
        return result;
    }
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool PostMessage(IntPtr window,uint message,IntPtr parameter,IntPtr data);
    void ToggleTask(DesktopWindow w)
    {
        uint pid;
        GetWindowThreadProcessId(w.Handle,out pid);
        if(pid!=w.Pid || !IsWindowVisible(w.Handle))return;
        int command=BarLayout.WindowCommand(IsIconic(w.Handle),Native.GetForegroundWindow()==w.Handle);
        // Ask the window to perform its own shell minimize or restore transition.
        if(command!=0 && !PostMessage(w.Handle,0x0112,(IntPtr)command,IntPtr.Zero)){
            BarEvent("Window command blocked");return;
        }
        if(command!=0xF020)Native.SetForegroundWindow(w.Handle);
        front=Native.GetForegroundWindow();
        foreach(var strip in strips)strip.Invalidate();
    }
    void FocusWindow(DesktopWindow w)
    {
        uint pid;
        GetWindowThreadProcessId(w.Handle, out pid);
        if (pid != w.Pid || !IsWindowVisible(w.Handle))
        {
            Notice("Window closed · refresh the list");
            return;
        }
        if (IsIconic(w.Handle))
            ShowWindowAsync(w.Handle, 9);
        if (Native.SetForegroundWindow(w.Handle) || Native.GetForegroundWindow() == w.Handle)
            Hide();
        else
            Notice("Windows could not focus this window · try Alt+Tab");
    }
    void Switcher()
    {
        var items = WindowsList()
                        .Select(w => new Entry(w.Title, () => FocusWindow(w), "\uE7F4", "Window", w.App))
                        .ToList();
        Push(items, "switch windows");
    }
    void LaunchApp(Entry e, bool fresh)
    {
        if (!fresh && opt.On("Windows"))
        {
            var matches = WindowsList().Where(w => Catalog.SameApp(e.Name, w.App, w.Title)).ToList();
            if (matches.Count == 1)
            {
                FocusWindow(matches[0]);
                return;
            }
            if (matches.Count > 1)
            {
                Push(matches.Select(w => new Entry(w.Title, () => FocusWindow(w), "\uE7F4", "Window", w.App))
                         .ToList(),
                     "switch · " + e.Name);
                return;
            }
        }
        e.Run();
    }
    // Use the registered desktop protocol first, then installed clients without a handler.
    void Spotify(string term, string target = null)
    {
        if((target!=null || term!="") && !MusicOn)return;
        if(term=="" && target==null) OpenSpotify(term,target);
        else PlayWithBar(true,()=>OpenSpotify(term,target));
    }
    void OpenSpotify(string term, string target)
    {
        string uri = target ?? Catalog.SpotifyUri(term);
        string[] candidates = {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify",
                         "Spotify.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spotify",
                         "Spotify.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Spotify",
                         "Spotify.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Spotify",
                         "Spotify.exe")
        };
        var exe = candidates.FirstOrDefault(File.Exists);
        var indexed =
            root.FirstOrDefault(e => e.Kind == "Application" &&
                                     (e.Name.Equals("Spotify", StringComparison.OrdinalIgnoreCase) ||
                                      e.Name.Equals("Spotify Music", StringComparison.OrdinalIgnoreCase)));
        bool protocol = false;
        using (var key = Registry.ClassesRoot.OpenSubKey("spotify"))
        {
            protocol = key != null && key.GetValue("URL Protocol") != null;
        }
        string package = spotifyPackage;
        if (!protocol && exe == null && indexed == null && package == null)
            package = FindSpotify(StoreApps());
        if (protocol || package != null)
        {
            try
            {
                Start(uri);
                return;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1155 && ex.NativeErrorCode != 2 && ex.NativeErrorCode != 3)
                    throw;
            }
        }
        if (exe != null)
        {
            Start(exe, term == "" ? "" : uri);
            return;
        }
        if (indexed != null)
        {
            indexed.Run();
            return;
        }
        if (package != null)
        {
            Start("explorer.exe", "shell:AppsFolder" + (char)92 + package);
            return;
        }
        Start(target == null ? Catalog.SpotifyWeb(term) : "https://open.spotify.com/"+target.Substring(8).Replace(':','/'));
    }
    string spotifyPackage;
    static string FindSpotify(Dictionary<string, string> apps)
    {
        return apps.Values.FirstOrDefault(
            id => id.StartsWith("SpotifyAB.SpotifyMusic_", StringComparison.OrdinalIgnoreCase));
    }
    void ImportPreferences()
    {
        string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                  "RaymarchWin");
        foreach (string dest in new[] { config, stats })
        {
            var src = Path.Combine(old, Path.GetFileName(dest));
            if (File.Exists(dest) || !File.Exists(src))
                continue;
            try
            {
                var data = File.ReadAllText(src);
                foreach (var command in new[] { "settings", "refresh", "quit" })
                    data = data.Replace("\"raymarch:" + command + "\"", "\"raybear:" + command + "\"");
                File.WriteAllText(dest, data);
            }
            catch (IOException)
            {
                Startup.Trace("Could not import " + Path.GetFileName(dest));
            }
            catch (UnauthorizedAccessException)
            {
                Startup.Trace("Could not read earlier preferences");
            }
        }
    }
}
