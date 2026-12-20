using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
static class Native
{
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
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
