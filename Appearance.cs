using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Native compositor effects are best-effort; opaque child controls may limit blur.
static class WindowAppearance
{
    [StructLayout(LayoutKind.Sequential)] struct Accent { public int State, Flags, Color, Animation; }
    [StructLayout(LayoutKind.Sequential)] struct Attribute { public int Id; public IntPtr Data; public int Size; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref Attribute data);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [StructLayout(LayoutKind.Sequential)] struct Margins { public int Left, Right, Top, Bottom; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
    public static double Alpha(Options o) { return o.Transparent ? .86 : 1; }
    public static bool Apply(Form f, Options o)
    {
        f.Opacity = Alpha(o);
        if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
        bool acrylic = o.Transparent && o.Backdrop == "Acrylic", mica = o.Transparent && o.Backdrop == "Mica";
        try {
            int backdrop = mica ? 2 : 1;
            int result = DwmSetWindowAttribute(f.Handle, 38, ref backdrop, 4);
            var margins = new Margins { Left = mica && result == 0 ? -1 : 0 };
            DwmExtendFrameIntoClientArea(f.Handle, ref margins);
            var accent = new Accent { State = acrylic ? 4 : 0, Color = unchecked((int)0x99000000) };
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Accent)));
            try {
                Marshal.StructureToPtr(accent, p, false);
                var data = new Attribute { Id = 19, Data = p, Size = Marshal.SizeOf(typeof(Accent)) };
                int ok = SetWindowCompositionAttribute(f.Handle, ref data);
                return acrylic ? ok != 0 : !mica || result == 0;
            } finally { Marshal.FreeHGlobal(p); }
        } catch (Exception) { return false; }
    }
}
partial class Launcher
{
    void AppearanceSettings()
    {
        Push(AppearanceRows(), "appearance · window effects");
    }
    List<Entry> AppearanceRows()
    {
        var rows = new List<Entry>();
        rows.Add(new Entry("Transparency · " + (opt.Transparent ? "on" : "off"), () => {
            opt.Transparent = !opt.Transparent; UpdateAppearance(); }, "\uE790"));
        foreach (string mode in new[] { "None", "Acrylic", "Mica" }) {
            string choice = mode;
            rows.Add(new Entry(choice + (opt.Backdrop == choice ? " · selected" : ""), () => {
                opt.Backdrop = choice; if (choice != "None") opt.Transparent = true; UpdateAppearance(); }, "\uE790"));
        }
        return rows;
    }
    void UpdateAppearance()
    {
        Save(config, opt);
        bool supported = WindowAppearance.Apply(this, opt);
        if(opt.DesktopBar && opt.BarEffects)QueueBarReload();
        if (chat != null && !chat.IsDisposed) chat.RefreshWindowAppearance();
        SetPage(AppearanceRows(), "appearance · window effects", "", 0);
        if (!supported && opt.Transparent && opt.Backdrop != "None") Notice("Backdrop unavailable · using transparency",false);
    }
}
