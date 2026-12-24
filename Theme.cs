using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

public sealed class Theme
{
    public const string DefaultName = "Sage.css";
    static readonly string[] Names = { "background", "text", "muted", "accent", "selection", "border", "scrollbar" };
    static readonly string[] Defaults = { "000000", "EDEDEB", "ADB5B0", "87B094", "192B21", "303A34", "536D5C" };
    public static readonly Dictionary<string,string> Presets = new Dictionary<string,string> {
        { DefaultName, Css(Defaults) },
        { "Midnight.css", ":root { --font-family: Fira Code, Consolas, monospace; --background: #000000; --text: #CDD6F4; --muted: #A6ADC8; --accent: #94E2D5; --selection: #1E1E2E; --border: #313244; --scrollbar: #585B70; }" },
        { "Classic.css", Css("000000", "D3C6AA", "859289", "00A6FF", "4D4B42", "39464A", "545454") },
        { "Ember.css", Css("000000", "F3E9DD", "B6A498", "F2AF80", "36261F", "45352D", "85614C") },
        { "Iris.css", Css("000000", "ECEAF2", "AAA5BA", "B4A4EF", "28233B", "39324A", "72668C") }
    };
    static string Css(params string[] colors)
    {
        return ":root {\r\n" + String.Join("", Names.Select((n,i) => "  --"+n+": #"+colors[i]+";\r\n")) + "}\r\n";
    }
    public static Theme Current = Parse(Presets[DefaultName]);
    public Color Background, Text, Muted, Accent, Selection, Border, Scrollbar;
    public string FontFamily;
    public string EffectiveFont(string setting){return String.IsNullOrWhiteSpace(FontFamily)?setting:FontFamily;}
    public static Theme Parse(string css)
    {
        if (css == null || css.Length > 65536) throw new FormatException("Theme must be under 64 KB");
        string clean = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline, TimeSpan.FromMilliseconds(200));
        var root = Regex.Match(clean, @"^\s*:root\s*\{([^{}]*)\}\s*$");
        if (!root.Success) throw new FormatException("Use one :root block with Raybear theme variables");
        var values = (string[])Defaults.Clone();
        bool found = false;
        string font=null;
        foreach (var item in root.Groups[1].Value.Split(';'))
        {
            if (String.IsNullOrWhiteSpace(item)) continue;
            var fontMatch=Regex.Match(item,@"^\s*(?:--font-family|font-family)\s*:\s*(.*?)\s*$");
            if(fontMatch.Success){
                font=String.Join(", ",ThemeFonts.ParseFamilies(fontMatch.Groups[1].Value));
                found=true;continue;
            }
            var m = Regex.Match(item, @"^\s*--([a-z-]+)\s*:\s*#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})\s*$");
            if (!m.Success) throw new FormatException("Expected --name: #RRGGBB in CSS");
            int index = Array.IndexOf(Names, m.Groups[1].Value);
            if (index < 0) throw new FormatException("Unknown variable --" + m.Groups[1].Value);
            string hex = m.Groups[2].Value;
            values[index] = hex.Length == 3 ? String.Concat(hex.Select(c => new string(c,2))) : hex;
            found = true;
        }
        if (!found) throw new FormatException("Empty theme");
        var v = values.Select(h => Color.FromArgb(unchecked((int)0xff000000) | Convert.ToInt32(h,16))).ToArray();
        if (v[0].GetBrightness() > .5f) throw new FormatException("Choose a dark background");
        if (v[1].ToArgb() == v[0].ToArgb() || v[1].ToArgb() == v[4].ToArgb())
            throw new FormatException("Text must be visible on both backgrounds");
        return new Theme { FontFamily=font, Background=v[0], Text=v[1], Muted=v[2], Accent=v[3], Selection=v[4], Border=v[5], Scrollbar=v[6] };
    }
    public static void Seed(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (var pair in Presets)
        {
            string file = Path.Combine(dir, pair.Key);
            if (!File.Exists(file)) File.WriteAllText(file, pair.Value);
        }
    }
    public static string Read(string dir, string name)
    {
        if (String.IsNullOrWhiteSpace(name) || name.IndexOfAny(new char[]{'/', '\\', ':'}) >= 0 ||
            !name.EndsWith(".css", StringComparison.OrdinalIgnoreCase)) throw new FormatException("Choose a CSS file");
        string file = Path.Combine(dir,name);
        if (new FileInfo(file).Length > 65536) throw new FormatException("Theme exceeds 64 KB");
        return File.ReadAllText(file);
    }
    public static string Import(string dir, string file)
    {
        var name = Path.GetFileName(file);
        var css = Read(Path.GetDirectoryName(file),name);
        Parse(css);
        string stem = Path.GetFileNameWithoutExtension(name);
        int n = 2;
        while (File.Exists(Path.Combine(dir,name))) name = stem + " (" + n++ + ").css";
        using (var output = new StreamWriter(new FileStream(Path.Combine(dir,name), FileMode.CreateNew)))
            output.Write(css);
        return name;
    }
}
