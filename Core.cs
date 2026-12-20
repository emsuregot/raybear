using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

public partial class Options
{
    public string Launcher = "Alt+Space", ClipboardKey = "Ctrl+Shift+H", Font = "Fira Code";
    public string ThemeFile = Theme.DefaultName;
    public bool ExtensionsEnabled = true;
    public string ObsidianVault = "";
    public bool ObsidianEnabled = false;
    public bool SpotifyEnabled = true;
    public bool History = false;
    public bool Transparent = false;
    public string Backdrop = "None";
    public bool LocalAI = true;
    public string OllamaModel = LocalModel.Name;
    public string SelectedModel() { return LocalModel.ValidName(OllamaModel) ? OllamaModel.Trim() : LocalModel.Name; }
    public string EngineName()
    {
        return LocalAI ? "Local / " + SelectedModel() : AIProvider;
    }
    public bool AIEnabled = false;
    public string AIProvider = "OpenAI", AIModel = "gpt-4.1-mini";
    public bool Compact = false, Indicators = true, Images = true;
    public string IconPack = "Native";
    public Dictionary<string, string> Shortcuts = new Dictionary<string, string>();
    public Dictionary<string, string> Aliases = new Dictionary<string, string>();
    public Dictionary<string, string> Links =
        new Dictionary<string, string> { { ":g", "https://www.google.com/search?q={query}" },
                                         { ":yt", "https://www.youtube.com/results?search_query={query}" },
                                         { ":gh", "https://github.com/search?q={query}" },
                                         { ":dict", "https://www.merriam-webster.com/dictionary/{query}" },
                                         { ":syn", "https://www.thesaurus.com/browse/{query}" },
                                         { ":spotify", "https://open.spotify.com/search/{query}" } };
}
public class Hit
{
    public double Weight;
    public long Time;
    public double Value(long now)
    {
        return Weight * Math.Pow(.5, Math.Max(0, now - Time) / (3.0 * TimeSpan.TicksPerDay));
    }
}
public class Entry
{
    public string Name, Kind, Glyph, Path, Data, Tags, Key = "";
    public Action Run;
    public bool Running;
    public Theme Swatch;
    public Entry GuideTarget;
    public string CommandId;
    public bool GuideCopy;
    public string GuideId;
    public ClipItem Clip;
    string indexedName,searchName,typoName;
    string[] words;
    internal string SearchName {
        get {
            if(indexedName!=Name){
                indexedName=Name;
                searchName=Search.Clean(Name);
                typoName=null; words=null;
            }
            return searchName;
        }
    }
    internal int TypoScore(string query){
        if(typoName==null)typoName=Name.ToLowerInvariant().Replace(':',' ');
        return Catalog.TypoIndexed(query,typoName,ref words);
    }
    public Entry(string name, Action run, string glyph = "›", string kind = "Command", string tags = "")
    {
        Name = name;
        Run = run;
        Kind = kind;
        Glyph = glyph;
        Tags = tags;
    }
    public string Id
    {
        get {
            return CommandId ?? Path ?? Name;
        }
    }
}
public static class Search
{
    internal static string Clean(string s)
    {
        return s.ToLowerInvariant()
            .Replace(':', ' ')
            .Replace('-', ' ')
            .Replace('_', ' ')
            .Replace('.', ' ')
            .Replace('/', ' ');
    }
    public static int Score(string query, string name)
    {
        string q=Clean(query).Trim();
        return Match(q,Clean(name)," "+q,q.Contains(" ")?q.Split(' '):null);
    }
    static int Match(string q,string n,string spaced,string[] words)
    {
        if (q == "")
            return 0;
        if (n == q)
            return 5000;
        if (n.StartsWith(q, StringComparison.Ordinal))
            return 4000;
        if (n.Contains(spaced))
            return 3000;
        if (n.Contains(q))
            return 2000;
        int pos = 0;
        foreach (char c in q)
        {
            if (c == ' ')
                continue;
            pos = n.IndexOf(c, pos);
            if (pos < 0)
                {
                    if(words==null)return -1;
                    foreach(var word in words)if(!n.Contains(word))return -1;
                    return 300;
                }
            pos++;
        }
        return 1100 - Math.Min(100, pos);
    }
    public static List<Entry> Rank(IEnumerable<Entry> source, string q, Dictionary<string, Hit> usage,
                                   Options cfg)
    {
        if(q.Length==0 && usage.Count==0)return source.ToList();
        string normalized=Clean(q).Trim(), spaced=" "+normalized;
        string[] words=normalized.Contains(" ")?normalized.Split(' '):null;
        string typo=Catalog.TypoQuery(q);
        long now = DateTime.UtcNow.Ticks;
        var list = source
                       .Select(e =>
                               {
                                   int s = Match(normalized,e.SearchName,spaced,words);
                                   if (s < 0 && typo!=null && (e.Kind == "Application" || e.Kind == "Command"))
                                       s = e.TypoScore(typo);
                                   string alias;
                                   if (q.Length > 0 && cfg.Aliases.TryGetValue(e.Id, out alias))
                                       s = Math.Max(s, Score(q, alias));
                                   if (s < 0 && e.Tags != "")
                                       s = Math.Min(900, Score(q, e.Tags));
                                   Hit h;
                                   if (s >= 0 && usage.TryGetValue(e.Id, out h) && h != null)
                                   {
                                       double v = h.Value(now);
                                       s += (int)(900 * v / (v + 2));
                                   }
                                   return new { e, s };
                               })
                       .Where(x => x.s >= 0)
                       .OrderByDescending(x => x.s)
                       .ThenBy(x => q == "" ? 0 : x.e.Name.Length);
        return list.Select(x => x.e).ToList();
    }
    public static string Link(string template, string query)
    {
        string url = template.Replace("{query}", Uri.EscapeDataString(query));
        Uri u;
        return Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http")
                   ? u.AbsoluteUri
                   : null;
    }
}
// A small arithmetic grammar keeps input separate from shell and scripting languages.
public class Calculation
{
    string s;
    int p;
    bool Take(char c)
    {
        if (p >= s.Length || s[p] != c)
            return false;
        p++;
        return true;
    }
    double Sum()
    {
        double v = Product();
        while (true)
        {
            if (Take('+'))
                v += Product();
            else if (Take('-'))
                v -= Product();
            else
                return v;
        }
    }
    double Product()
    {
        double v = Power();
        while (true)
        {
            if (Take('*'))
                v *= Power();
            else if (Take('/'))
                v /= Power();
            else
                return v;
        }
    }
    double Power()
    {
        if (Take('-'))
            return -Power();
        double v;
        if (Take('('))
        {
            v = Sum();
            if (!Take(')'))
                throw new FormatException();
        }
        else
        {
            int start = p;
            while (p < s.Length && ("0123456789.".Contains(s[p])))
                p++;
            v = double.Parse(s.Substring(start, p - start), CultureInfo.InvariantCulture);
        }
        if (Take('%'))
            v /= 100;
        return Take('^') ? Math.Pow(v, Power()) : v;
    }
    public static string Try(string input)
    {
        if (input.Length > 180 || !Regex.IsMatch(input, @"^[0-9 +*/().%^\-]+$") ||
            input.IndexOfAny("+-*/^%".ToCharArray()) < 0)
            return null;
        try
        {
            var parser = new Calculation { s = input.Replace(" ", "") };
            double v = parser.Sum();
            return parser.p == parser.s.Length && !double.IsInfinity(v) && !double.IsNaN(v)
                       ? v.ToString("G14", CultureInfo.InvariantCulture)
                       : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}

public static class Catalog
{
    public static string Label(string name)
    {
        var n = Regex.Replace(name.Trim(), @"\s+", " ");
        n = Regex.Replace(n, @"(?:\s+-\s+(?:copy|shortcut)(?:\s*\(\d+\))?|\s+\(\d+\))+$", "",
                          RegexOptions.IgnoreCase);
        if (n.Equals("Spotify Music", StringComparison.OrdinalIgnoreCase))
            return "Spotify";
        return n.Length == 0 ? name : n;
    }
    public static IEnumerable<string> Unique(IEnumerable<string> files)
    {
        return files
            .GroupBy(f => Label(System.IO.Path.GetFileNameWithoutExtension(f)),
                     StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(f => System.IO.Path.GetFileNameWithoutExtension(f).Length).First());
    }
    public static string SpotifyUri(string term)
    {
        return term.Length == 0 ? "spotify:" : "spotify:search:" + Uri.EscapeDataString(term);
    }
    public static string SpotifyWeb(string term)
    {
        return "https://open.spotify.com/" + (term.Length == 0 ? "" : "search/" + Uri.EscapeDataString(term));
    }
    // Bounded optimal string alignment distance, including adjacent transpositions.
    [ThreadStatic] static int[][] scratch;
    static int Distance(string a, string b, int limit)
    {
        if (Math.Abs(a.Length - b.Length) > limit)
            return limit + 1;
        // Input queries are limited to 40 characters plus two edits.
        if(scratch==null)scratch=new[]{new int[43],new int[43],new int[43]};
        int[] prev2=scratch[0],prev=scratch[1],next=scratch[2];
        for (int j = 0; j <= b.Length; j++)
            prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            next[0] = i;
            int best = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int score = Math.Min(Math.Min(prev[j] + 1, next[j - 1] + 1), prev[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 2] == b[j - 1] && a[i - 1] == b[j - 2])
                    score = Math.Min(score, prev2[j - 2] + 1);
                best = Math.Min(best, next[j] = score);
            }
            if (best > limit)
                return limit + 1;
            var old = prev2;
            prev2 = prev;
            prev = next;
            next = old;
        }
        return prev[b.Length];
    }
    public static int Typo(string query, string name)
    {
        string q=TypoQuery(query);
        if(q==null)return -1;
        string[] words=null;
        return TypoIndexed(q,name.ToLowerInvariant().Replace(':',' '),ref words);
    }
    internal static string TypoQuery(string query)
    {
        if(query.Length<4 || query.Length>40 || !query.Any(char.IsLetter))return null;
        return query.ToLowerInvariant().Replace(':',' ');
    }
    internal static int TypoIndexed(string q,string n,ref string[] words)
    {
        int limit=q.Length>=7?2:1;
        int d = Distance(q, n, limit);
        if (d <= limit)
            return 1750 - 200 * d;
        if(n.IndexOf(' ')<0)return -1;
        if(words==null)words=n.Split(' ');
        foreach (string word in words)
            if (Distance(q, word, limit) <= limit)
                return 1200;
        return -1;
    }
    public static bool SameApp(string name, string process, string title)
    {
        string n = Label(name).ToLowerInvariant(), p = process.ToLowerInvariant();
        if (n == "visual studio code")
            return p == "code";
        if (n == "mozilla firefox")
            return p == "firefox";
        if (n == "google chrome")
            return p == "chrome";
        if (n == "microsoft edge")
            return p == "msedge";
        if (n == "zen browser")
            return p == "zen";
        if (n == "spotify music")
            return p == "spotify";
        if (n.Replace(" ", "") == p.Replace(" ", ""))
            return true;
        return n.Length >= 4 && (title.EndsWith(" - " + n, StringComparison.OrdinalIgnoreCase) ||
                                 title.EndsWith(" — " + n, StringComparison.OrdinalIgnoreCase));
    }
}

public class BearReminder
{
    public long Due;
    public string Message;
    public static BearReminder Parse(string query, DateTime now)
    {
        var m = Regex.Match(query.Trim(), @"^!remind\s+([1-9]\d{0,7})\s*([smhd])(?:\s+(.+))?$",
                            RegexOptions.IgnoreCase);
        if (!m.Success)
            return null;
        var unit = m.Groups[2].Value.ToLowerInvariant();
        long seconds = long.Parse(m.Groups[1].Value) * (unit == "d"   ? 86400
                                                        : unit == "h" ? 3600
                                                        : unit == "m" ? 60
                                                                      : 1);
        if (seconds > 365 * 86400)
            return null;
        return new BearReminder { Due = now.AddSeconds(seconds).Ticks,
                                  Message = m.Groups[3].Success
                                                ? m.Groups[3].Value
                                                : m.Groups[1].Value + unit + " timer finished" };
    }
    public string LocalTime()
    {
        return new DateTime(Due, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM · HH:mm:ss");
    }
}
public static class Metrics
{
    public static double Cpu(ulong idle, ulong total)
    {
        return total == 0 ? 0 : 100.0 * (total - Math.Min(total, idle)) / total;
    }
    public static int Rows(bool compact, bool emptyRoot, int count)
    {
        return !compact ? 11 : emptyRoot ? 0 : Math.Max(1, Math.Min(6, count));
    }
}
public class ClipItem
{
    public string Text;
    public byte[] Png;
    public System.Drawing.Bitmap Thumb;
    public DateTime Time = DateTime.Now;
    public static ClipItem FromImage(System.Drawing.Image img)
    {
        if (img.Width * (long)img.Height > 16777216)
            return null;
        using (var stream = new System.IO.MemoryStream())
        {
            img.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            if (stream.Length > 24 * 1024 * 1024)
                return null;
            double factor = 48.0 / Math.Max(img.Width, img.Height);
            return new ClipItem { Text = "Image · " + img.Width + " × " + img.Height, Png = stream.ToArray(),
                                  Thumb =
                                      new System.Drawing.Bitmap(img, Math.Max(1, (int)(img.Width * factor)),
                                                                Math.Max(1, (int)(img.Height * factor))) };
        }
    }
    public void Release()
    {
        if (Thumb != null)
            Thumb.Dispose();
        Thumb = null;
        Png = null;
    }
}
