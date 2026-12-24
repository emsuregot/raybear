using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
static class Native
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(int styleEx,string cls,string name,uint style,int x,int y,
        int w,int h,IntPtr owner,IntPtr menu,IntPtr instance,IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
    static bool perDisplay;
    internal static void InitDisplay()
    {
        try{
            perDisplay=SetProcessDpiAwarenessContext(new IntPtr(-4)) ||
                       SetProcessDpiAwarenessContext(new IntPtr(-3));
        }catch(EntryPointNotFoundException){}
        if(!perDisplay)SetProcessDPIAware();
    }
    // A not-yet-positioned WinForms handle can belong to the wrong monitor.
    // Use a hidden, non-activating native window at the target only when necessary.
    internal static float DisplayScale(Rectangle area,IntPtr current=default(IntPtr))
    {
        if(perDisplay){
            IntPtr probe=IntPtr.Zero;
            try{
                if(current==IntPtr.Zero || !Screen.FromHandle(current).Bounds.Contains(area.Left+area.Width/2,area.Top+area.Height/2)){
                    probe=CreateWindowEx(0x08000080,"STATIC","",0x80000000u,
                        area.Left+area.Width/2,area.Top+area.Height/2,1,1,
                        IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
                    current=probe;
                }
                if(current!=IntPtr.Zero){
                    uint dpi=GetDpiForWindow(current);
                    if(dpi>0)return dpi/96f;
                }
            }catch(EntryPointNotFoundException){}
            finally{if(probe!=IntPtr.Zero)DestroyWindow(probe);}
        }
        using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f;
    }
    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint flags, uint key);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")]
    public static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
    [DllImport("kernel32.dll")]
    public static extern uint SetThreadExecutionState(uint flags);
    public static void Chord(params Keys[] keys)
    {
        foreach (Keys k in keys)
            keybd_event((byte)k, 0, 0, UIntPtr.Zero);
        foreach (Keys k in keys.Reverse())
            keybd_event((byte)k, 0, 2, UIntPtr.Zero);
    }
    public static bool Bind(IntPtr h, int id, string combo)
    {
        uint mod = 0x4000;
        Keys key = Keys.None;
        foreach (string s in combo.ToLowerInvariant().Split('+'))
        {
            switch (s.Trim())
            {
            case "ctrl":
                mod |= 2;
                break;
            case "alt":
                mod |= 1;
                break;
            case "shift":
                mod |= 4;
                break;
            case "win":
                mod |= 8;
                break;
            default:
                if (!Enum.TryParse<Keys>(s.Trim(), true, out key))
                    return false;
                break;
            }
        }
        return mod != 0x4000 && key != Keys.None && RegisterHotKey(h, id, mod, (uint)key);
    }
}
