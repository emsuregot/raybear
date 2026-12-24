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
                    int size=checked((int)stream.Length);
                    buffer=Marshal.AllocCoTaskMem(size);
                    var chunk=new byte[16384];
                    for(int start=0;start<size;){
                        int n=stream.Read(chunk,0,Math.Min(chunk.Length,size-start));
                        if(n==0)throw new EndOfStreamException();
                        Marshal.Copy(chunk,0,IntPtr.Add(buffer,start),n);
                        start+=n;
                    }
                    uint count=0;
                    AddFontMemResourceEx(buffer,(uint)size,IntPtr.Zero,ref count);
                    embedded.AddMemoryFont(buffer,size);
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
    static readonly System.Collections.Generic.HashSet<string> missing=
        new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public static void Refresh(){missing.Clear();}
    public static Font Face(string requested,float pixels)
    {
        string[] list;
        try {list=ParseFamilies(requested);}catch(FormatException){list=new[]{"Fira Code"};}
        foreach(string name in list.Concat(new[]{"Fira Code","Consolas","monospace"}))
        {
            if(name.Equals("monospace",StringComparison.OrdinalIgnoreCase))return new Font(FontFamily.GenericMonospace,pixels,GraphicsUnit.Pixel);
            if(name.Equals("sans-serif",StringComparison.OrdinalIgnoreCase))return new Font(FontFamily.GenericSansSerif,pixels,GraphicsUnit.Pixel);
            if(name.Equals("serif",StringComparison.OrdinalIgnoreCase))return new Font(FontFamily.GenericSerif,pixels,GraphicsUnit.Pixel);
            if(!missing.Contains(name)){
                try {
                    var face=new Font(name,pixels,GraphicsUnit.Pixel);
                    if(face.Name.Equals(name,StringComparison.OrdinalIgnoreCase))return face;
                    face.Dispose();
                }catch(ArgumentException){}
                missing.Add(name);
            }
            if(name.Equals("Fira Code",StringComparison.OrdinalIgnoreCase))
            {
                try{var f=Embedded(pixels);if(f!=null)return f;}catch(Exception){/* use installed fallback */}
            }
        }
        return new Font(FontFamily.GenericMonospace,pixels,GraphicsUnit.Pixel);

    }
}
