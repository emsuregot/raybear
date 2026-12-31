using System;
using System.Collections.Generic;
using System.Linq;

public partial class Options
{
    public bool LowCpu,YasbEnabled;
    internal int AppFallbackDelay(){return LowCpu?180000:30000;}
 }
internal static class PopupLayout {
    internal static double FocusBlend(double elapsedMs)
    {
        return 1-Math.Pow(.68,Math.Max(0,elapsedMs)/16.0);
    }
    internal static double Reveal(double t,bool hiding)
    {
        t=Math.Max(0,Math.Min(1,t));
        return hiding?1-t*t:1-Math.Pow(1-t,3);
    }
    internal static int WindowCommand(bool minimized,bool foreground)
    {
        return minimized?0xF120:foreground?0xF020:0;
    }
    internal static System.Drawing.Rectangle FitCover(int width,int height,int size)
    {
        double scale=(double)size/Math.Max(width,height);
        int w=Math.Max(1,(int)Math.Round(width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
        return new System.Drawing.Rectangle((size-w)/2,(size-h)/2,w,h);
    }
}
internal static class YasbConfig
{
    const string Begin="  # Raybear widget begin";
    const string End="  # Raybear widget end";
    const string Slot="\"raybear_link\", ";
    public static string Block(string exe,string nl)
    {
        if(String.IsNullOrEmpty(exe) || exe.IndexOfAny(new[]{'\r','\n','"','%','&','|','<','>','^','{','}'})>=0)
            throw new FormatException("Choose a simple Raybear installation path");
        string command="exec \""+exe.Replace("'","''")+"\" --yasb-";
        return String.Join(nl,new[]{
            Begin,"  raybear_link:","    type: \"yasb.custom.CustomWidget\"","    options:",
            "      label: \"raybear\"","      class_name: \"raybear-widget\"","      callbacks:",
            "        on_left: '"+command+"open'","        on_middle: '"+command+"media'",
            "        on_right: '"+command+"control'",End,""});
    }
    // Modify only the single inline left list and the top-level widget mapping.
    public static string Change(string source,string exe,bool remove)
    {
        string nl=source.Contains("\r\n")?"\r\n":"\n";
        var lines=source.Split(new[]{nl},StringSplitOptions.None).ToList();
        int mapping=lines.IndexOf("widgets:");
        var targets=lines.Take(Math.Max(0,mapping)).Select((line,i)=>new {line,i})
            .Where(a=>a.line.StartsWith("      left: [") && a.line.TrimEnd().EndsWith("]")).ToArray();
        if(mapping<1 || lines.LastIndexOf("widgets:")!=mapping || targets.Length!=1 ||
            !lines.Take(mapping).Contains("    widgets:") || !lines.Take(mapping).Contains("bars:"))
            throw new FormatException("Unsupported layout. Use Copy widget YAML for manual setup.");
        int pos=targets[0].i;
        int at=lines[pos].IndexOf('[')+1;
        if(!remove){
            if(source.Contains("raybear_link") || source.Contains(Begin) || source.Contains(End))
                throw new FormatException("Raybear widget already present");
            if(lines[pos].Substring(at).TrimStart().StartsWith("]"))
                throw new FormatException("Use Copy widget YAML for an empty left list");
            lines[pos]=lines[pos].Insert(at,Slot);
            lines.Insert(mapping+1,Block(exe,nl).TrimEnd('\r','\n'));
        }else{
            int first=lines.IndexOf(Begin),last=lines.IndexOf(End);
            if(first!=mapping+1 || last!=first+10 || !lines[pos].Substring(at).StartsWith(Slot))
                throw new FormatException("Widget moved or edited. Remove it manually.");
            string installed=String.Join(nl,lines.GetRange(first,11))+nl;
            var m=System.Text.RegularExpressions.Regex.Match(lines[first+7],"exec \"([^\"]+)\" --yasb-open");
            if(!m.Success || installed!=Block(m.Groups[1].Value.Replace("''","'"),nl))
                throw new FormatException("Widget edited. Remove it manually.");
            lines.RemoveRange(first,11);
            lines[pos]=lines[pos].Remove(at,Slot.Length);
        }
        return String.Join(nl,lines.ToArray());
    }
}
