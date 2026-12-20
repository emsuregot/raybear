using System;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.IO;

public static class ThemeFonts
{
    static PrivateFontCollection embedded;
    static IntPtr buffer;
    [DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr data,uint length,IntPtr reserved,ref uint count);

    static Font Embedded(float pixels)
    {
        if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return null;
        if(embedded==null)
        {
            embedded=new PrivateFontCollection();
            using(Stream stream=typeof(ThemeFonts).Assembly.GetManifestResourceStream("FiraCode-Regular.ttf"))
                if(stream!=null)
                {
                    using(var memory=new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        byte[] data=memory.ToArray();
                        buffer=Marshal.AllocCoTaskMem(data.Length);
                        Marshal.Copy(data,0,buffer,data.Length);
                        uint count=0;
                        AddFontMemResourceEx(buffer,(uint)data.Length,IntPtr.Zero,ref count);
                        embedded.AddMemoryFont(buffer,data.Length);
                    }
                }
        }
        return embedded.Families.Length>0?new Font(embedded.Families[0],pixels,GraphicsUnit.Pixel):null;
    }
    public static string[] ParseFamilies(string value)
    {
        if(String.IsNullOrWhiteSpace(value)||value.Length>512)throw new FormatException("Enter a font family or fallback list");
        var names=value.Split(',').Select(s=>{
            s=s.Trim();
            if(s.Length>=2 && ((s[0]=='"' && s[s.Length-1]=='"') || (s[0]=='\'' && s[s.Length-1]=='\'')))s=s.Substring(1,s.Length-2).Trim();
            if(s.Length==0 || s.Length>100 || s.Any(c=>!(Char.IsLetterOrDigit(c)||c==' '||c=='-'||c=='_'||c=='.')))
                throw new FormatException("Use installed font family names, separated by commas");
            return s;
        }).ToArray();
        if(names.Length>8)throw new FormatException("Use up to eight font families");
        return names;
    }
    static string[] installed;
    public static void Refresh(){installed=null;}
    static string[] InstalledNames()
    {
        if(installed!=null)return installed;
        var families=FontFamily.Families;
        try{
            installed=families.Where(f=>f.IsStyleAvailable(FontStyle.Regular)).Select(f=>f.Name).ToArray();
            return installed;
        }finally{foreach(var f in families)f.Dispose();}
    }
    public static Font Face(string requested,float pixels)
    {
        string[] list;
        try {list=ParseFamilies(requested);}catch(FormatException){list=new[]{"Fira Code"};}
        var families=InstalledNames();
        foreach(string name in list.Concat(new[]{"Fira Code","Consolas","monospace"}))
        {
            if(name.Equals("monospace",StringComparison.OrdinalIgnoreCase))return new Font(FontFamily.GenericMonospace,pixels,GraphicsUnit.Pixel);
            if(name.Equals("sans-serif",StringComparison.OrdinalIgnoreCase))return new Font(FontFamily.GenericSansSerif,pixels,GraphicsUnit.Pixel);
            if(name.Equals("serif",StringComparison.OrdinalIgnoreCase))return new Font(FontFamily.GenericSerif,pixels,GraphicsUnit.Pixel);
            var family=families.FirstOrDefault(f=>f.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(family!=null)return new Font(family,pixels,GraphicsUnit.Pixel);
            if(name.Equals("Fira Code",StringComparison.OrdinalIgnoreCase))
            {
                try{var f=Embedded(pixels);if(f!=null)return f;}catch(Exception){/* use installed fallback */}
            }
        }
        return new Font(FontFamily.GenericMonospace,pixels,GraphicsUnit.Pixel);

    }
}
