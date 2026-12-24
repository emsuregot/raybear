using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Launcher
{
    static readonly string themeDir = Path.Combine(home, "themes");
    void LoadTheme()
    {
        try
        {
            Theme.Seed(themeDir);
            Theme.Current = Theme.Parse(Theme.Read(themeDir, opt.ThemeFile));
        }
        catch (Exception ex)
        {
            Startup.Trace("Theme fallback: " + ex.Message);
            opt.ThemeFile = null;
            Theme.Current = Theme.Parse(Theme.Presets[Theme.DefaultName]);
        }
    }
    void PickTheme()
    {
        Theme.Seed(themeDir);
        Push(ThemeEntries(), "themes   /   choose a palette");
    }
    List<Entry> ThemeEntries()
    {
        var rows = new List<Entry>();
        foreach (var path in Directory.GetFiles(themeDir).Where(f => f.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(f => Path.GetFileName(f) != opt.ThemeFile).ThenBy(f => f))
        {
            string file = Path.GetFileName(path);
            bool active = file == opt.ThemeFile;
            var row = new Entry(Path.GetFileNameWithoutExtension(file), () => ApplyTheme(file),
                                "●", active ? "Active" : "Theme");
            try { row.Swatch = Theme.Parse(Theme.Read(themeDir,file)); row.Tags=row.Swatch.EffectiveFont(opt.Font); }
            catch (Exception) { row.Kind = "Invalid"; }
            rows.Add(row);
        }
        rows.Add(new Entry("Import CSS file", ImportTheme, "+", "Add"));
        rows.Add(new Entry("Open themes folder", () => Start(themeDir), "▣", "Folder"));
        rows.Add(new Entry("Reload themes", () => {
            SetPage(ThemeEntries(), "themes   /   choose a palette", "", 0);
            if (opt.ThemeFile != null) ApplyTheme(opt.ThemeFile);
        }, "↻", "Refresh"));
        return rows;
    }
    void ImportTheme()
    {
        string file;
        bool old = stayOpen;
        stayOpen = true;
        try
        {
            using (var dlg = new OpenFileDialog { Filter = "CSS themes (*.css)|*.css", RestoreDirectory = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                file = Theme.Import(themeDir,dlg.FileName);
            }
        }
        finally { stayOpen = old; input.Focus(); }
        ApplyTheme(file);
    }
    void ApplyTheme(string file)
    {
        var next = Theme.Parse(Theme.Read(themeDir,file));
        var previous = opt.ThemeFile;
        ThemeFonts.Refresh();
        var fresh = new PanelArt(next.EffectiveFont(opt.Font),scale){Pack=opt.IconPack,VisibleRows=art.VisibleRows};
        opt.ThemeFile = file;
        if (!Save(config,opt)) { opt.ThemeFile = previous; fresh.Dispose(); return; }
        var oldArt=art;
        art=fresh;
        input.Font=hint.Font=art.Title;
        oldArt.Dispose();
        Theme.Current = next;
        if(opt.DesktopBar && opt.BarSync)QueueBarReload();
        BackColor = input.BackColor = hint.BackColor = next.Background;
        input.ForeColor = next.Text;
        hint.ForeColor = next.Muted;
        if (chat != null && !chat.IsDisposed) chat.ApplyPalette();
        SetPage(ThemeEntries(), "themes   /   choose a palette", "", 0);
        Invalidate(true);
        input.Focus();
    }
}
