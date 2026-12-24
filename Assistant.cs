using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

partial class Launcher
{
    ChatPanel chat;
    Form aiSettings;
    ToolStripMenuItem aiSwitch;
    void AICommands()
    {
        Add("ai:settings", "\uE713", ConfigureAI, "cloud model api key provider");
        Add("ai:toggle", "\uE7E8", ToggleAI, "enable disable cloud");
        Add("!ai", "\uE8BD", () => Ask("", false), "ask cloud chat");
        Add("ai:setup", "\uE896", ConfigureAI, "local ollama download qwen");
        Add("ai:local", "\uE8BD", () => SetLocal(true), "offline qwen");
        UpdateSwitch();
    }
    void UpdateSwitch()
    {
        if(shortcut!=null)BindKeys();
        aiSwitch.Text = opt.AIEnabled ? "Turn AI off" : "Turn AI on · " + opt.EngineName();
    }
    void StopAI()
    {
        if (chat != null && !chat.IsDisposed)
            chat.Close();
        chat = null;
    }
    void ToggleAI()
    {
        if (!opt.AIEnabled && !opt.LocalAI)
        {
            var p = CloudProvider.Get(opt.AIProvider);
            if (p == null || String.IsNullOrEmpty(BearKey.Read(p)))
            {
                ConfigureAI();
                return;
            }
        }
        opt.AIEnabled = !opt.AIEnabled;
        if (!opt.AIEnabled)
            StopAI();
        if (aiSettings != null)
            aiSettings.Close();
        UpdateSwitch();
        if (Save(config, opt))
        {
            if (Visible)
                Open(false);
            Notice(opt.AIEnabled ? "AI on · " + opt.EngineName() : "AI off",false);
        }
    }
    void ConfigureCloud()
    {
        Hide();
        if (aiSettings != null)
        {
            aiSettings.Activate();
            return;
        }
        StopAI();
        var f = new BearForm("Cloud AI settings", 630, 478, Icon);
        aiSettings = f;
        f.FormClosed += delegate
        {
            aiSettings = null;
        };
        f.LabelAt("Cloud AI", 22, 16, 580, 34, true);
        var enabled = new CheckBox { Text = "Enable cloud AI", Checked = !opt.LocalAI && opt.AIEnabled };
        f.Place(enabled, 24, 58, 310, 28);
        f.LabelAt("Only submitted messages go to the selected provider. API charges may apply.", 24, 91, 584,
                  42);
        f.LabelAt("Provider", 24, 138, 180, 22);
        f.LabelAt("Model ID", 224, 138, 380, 22);
        var providers = new ComboBox { FlatStyle=FlatStyle.Flat,BackColor=Theme.Current.Selection,ForeColor=Theme.Current.Text,DropDownStyle = ComboBoxStyle.DropDownList };
        providers.Items.AddRange(CloudProvider.All);
        f.Place(providers, 24, 165, 184, 32);
        var model = f.Field(224, 165, 380, 30, false);
        var key = f.Field(24, 236, 580, 30, false);
        key.UseSystemPasswordChar = true;
        key.MaxLength = 1200;
        var keyStatus = f.LabelAt("API key", 24, 207, 580, 24);
        var note = f.LabelAt("Keys are stored per provider in Windows Credential Manager.", 24, 326, 580, 61);
        Action refresh = () =>
        {
            var p = (CloudProvider)providers.SelectedItem;
            key.Clear();
            try
            {
                keyStatus.Text = BearKey.Read(p) == "" ? "API key · enter a key below"
                                                       : "API key saved · leave blank to keep it";
            }
            catch
            {
                note.Text = "Unable to access Windows Credential Manager.";
            }
        };
        providers.SelectedIndexChanged += delegate
        {
            var p = (CloudProvider)providers.SelectedItem;
            model.Text = p.Name == opt.AIProvider ? opt.AIModel : p.Model;
            refresh();
        };
        providers.SelectedItem = CloudProvider.Get(opt.AIProvider) ?? CloudProvider.All[0];
        f.ButtonAt("Get API key ↗", 24, 279, 158,
                   () =>
                   {
                       try
                       {
                           Process.Start(((CloudProvider)providers.SelectedItem).Keys);
                       }
                       catch
                       {
                           note.Text = "Could not open browser.";
                       }
                   });
        f.ButtonAt("Delete key", 193, 279, 132,
                   () =>
                   {
                       var p = (CloudProvider)providers.SelectedItem;
                       if (MessageBox.Show(f, "Remove the saved " + p.Name + " key from this PC?", "raybear",
                                           MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                           MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                           return;
                       try
                       {
                           BearKey.Delete(p);
                           if (!opt.LocalAI && p.Name == opt.AIProvider)
                           {
                               opt.AIEnabled = false;
                               Save(config, opt);
                               UpdateSwitch();
                           }
                           enabled.Checked = false;
                           refresh();
                           note.Text = "Key removed from this PC.";
                       }
                       catch
                       {
                           note.Text = "Unable to delete the key.";
                       }
                   });
        f.ButtonAt("Cancel", 325, 409, 121, () => f.Close());
        f.ButtonAt("Save settings", 456, 409, 148,
                   () =>
                   {
                       var p = (CloudProvider)providers.SelectedItem;
                       try
                       {
                           var secret = key.Text.Trim();
                           if (model.Text.Trim().Length == 0)
                           {
                               note.Text = "Enter a model ID.";
                               return;
                           }
                           if (secret.Length > 0)
                           {
                               BearKey.Write(p, secret);
                               clips.RemoveAll(x => x.Png == null && x.Text.Trim() == secret);
                               key.Clear();
                           }
                           if (enabled.Checked && BearKey.Read(p) == "")
                           {
                               note.Text = "Enter your " + p.Name + " API key to enable cloud AI.";
                               return;
                           }
                           opt.LocalAI = false;
                           opt.AIEnabled = enabled.Checked;
                           opt.AIProvider = p.Name;
                           opt.AIModel = model.Text.Trim();
                           UpdateSwitch();
                           if (!Save(config, opt))
                           {
                               note.Text = "Could not save settings. Check local file permissions.";
                               return;
                           }
                           f.Close();
                           Open(false);
                           Notice(opt.AIEnabled ? "Cloud AI on · " + p.Name : "Cloud AI off",false);
                       }
                       catch (ArgumentException ex)
                       {
                           note.Text = ex.Message;
                       }
                       catch
                       {
                           note.Text = "Could not store the key. Check Windows Credential Manager.";
                       }
                   },
                   true);
        f.Show();
        f.Activate();
    }
    bool AIQuery(string q)
    {
        var cmd = BearCloud.Command(q);
        if (cmd == null)
            return false;
        shown.Clear();
        if (!opt.AIEnabled)
        {
            shown.Add(new Entry("AI is off · Open AI settings", ConfigureAI, "\uE713", "Settings"));
            return true;
        }
        var text = q.Substring(q.Split(new[] { ' ', '\t' }, 2)[0].Length).Trim();
        string task;
        if (BearCloud.Tools.TryGetValue(cmd, out task))
        {
            shown.Add(
                new Entry(opt.Display(cmd) + " · Review " + (text == "" ? "clipboard text" : "text") + " before sending",
                          () =>
                          {
                              string value = text == "" ? Clipboard.GetText() : text;
                              if (String.IsNullOrWhiteSpace(value))
                              {
                                  Notice("Copy some text first");
                                  return;
                              }
                              Ask(task + "\r\n\r\n" + value, false);
                          },
                          "\uE8BD", "Preview"));
        }
        else
            shown.Add(new Entry(text == "" ? "Ask " + opt.EngineName()
                                           : "Send to " + opt.EngineName() + " · " + text,
                                () => Ask(text, text != ""), "\uE8BD", opt.LocalAI ? "Local" : "Cloud"));
        return true;
    }
    void Ask(string text, bool send)
    {
        if (!opt.AIEnabled || aiSettings != null)
        {
            ConfigureAI();
            return;
        }
        if (text.Length > 32000)
        {
            Notice("Select less than 32,000 characters");
            return;
        }
        if (chat != null && chat.Busy)
        {
            Hide();
            chat.Activate();
            return;
        }
        Hide();
        if (chat == null || chat.IsDisposed)
        {
            chat = new ChatPanel(opt, Icon, ConfigureAI, ToggleAI);
            chat.ReplyReady=delegate{BarEvent("AI reply ready");};
            chat.FormClosed += delegate
            {
                chat = null;
            };
            chat.Show();
        }
        chat.Activate();
        chat.Compose(text, send);
    }
}
class BearForm : Form
{
    readonly float dpi;
    int Px(int n)
    {
        return (int)Math.Round(dpi * n);
    }
    public BearForm(string title, int w, int h, Icon icon)
    {
        Text = "raybear   /   " + title;
        Icon = icon;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;
        BackColor = Theme.Current.Background;
        ForeColor = Theme.Current.Text;

        AutoScaleMode = AutoScaleMode.None;
        dpi = Native.DisplayScale(Screen.FromPoint(Cursor.Position).WorkingArea);
        Font=ThemeFonts.Face(Theme.Current.EffectiveFont("Fira Code"),Px(14));
        ClientSize = new Size(Px(w), Px(h));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        if (Height > area.Height || Width > area.Width)
        {
            AutoScroll = true;
            AutoScrollMinSize = ClientSize;
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        }
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
        KeyPreview = true;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == Keys.Escape)
        {
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref m, k);
    }
    public void Place(Control c, int x, int y, int width, int height)
    {
        c.SetBounds(Px(x), Px(y), Px(width), Px(height));
        Controls.Add(c);
    }
    public Label LabelAt(string s, int x, int y, int w, int h, bool heading = false)
    {
        var c = new Label { AutoEllipsis=true, Text = s, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false,
                            ForeColor = heading ? ForeColor : Theme.Current.Muted };
        if (heading)
            c.Font = ThemeFonts.Face(Theme.Current.EffectiveFont("Fira Code"), Px(20));
        Place(c, x, y, w, h);
        return c;
    }
    public TextBox Field(int x, int y, int w, int h, bool multi)
    {
        var c = new TextBox { Multiline = multi,
                              AutoSize = false,
                              BorderStyle = BorderStyle.FixedSingle,
                              BackColor = Theme.Current.Selection,
                              ForeColor = ForeColor,
                              ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None,
                              Font = Font,
                              MaxLength = 32000 };
        Place(c, x, y, w, h);
        return c;
    }
    public Button ButtonAt(string s, int x, int y, int width, Action run, bool primary = false)
    {
        var c = new Button { Text = s, FlatStyle = FlatStyle.Flat,
                             BackColor = primary ? Theme.Current.Accent : Theme.Current.Selection,
                             ForeColor = primary ? Theme.Current.Background : Theme.Current.Text };
        c.FlatAppearance.BorderSize = 0;
        c.Click += delegate
        {
            run();
        };
        Place(c, x, y, width, 38);
        return c;
    }
}
class ChatPanel : Form
{
    internal Action ReplyReady;
    readonly Options opt;
    readonly Action settings, off;
    readonly ChatArt art;
    readonly ToolTip tips = new ToolTip { InitialDelay = 320, ReshowDelay = 100 };
    readonly TextBox draft = new TextBox();
    readonly PictureBox bear = new PictureBox { BackColor = Theme.Current.Background, TabStop = false,
        SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Resting bear" };
    readonly Stream bearStream;
    readonly ChatScrollBar scroll;
    readonly RichTextBox transcript = new RichTextBox();
    readonly Label placeholder = new Label();
    readonly float zoom;
    List<BearCloud.Turn> history = new List<BearCloud.Turn>();
    CancellationTokenSource active;
    string last = "";
    public bool Busy
    {
        get {
            return active != null;
        }
    }
    int Px(int n)
    {
        return (int)Math.Round(n * zoom);
    }
    Rectangle Area(int x, int y, int w, int h)
    {
        return Rectangle.FromLTRB(Px(x), Px(y), Px(x + w), Px(y + h));
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    public ChatPanel(Options options, Icon icon, Action configure, Action disable)
    {
        opt = options;
        settings = configure;
        off = disable;
        Text = "raybear  ·  AI Chat";
        Icon = icon;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        BackColor = ChatArt.Bg;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        zoom = Math.Min(Native.DisplayScale(area), Math.Min((area.Width - 20f) / ChatArt.W, (area.Height - 20f) / ChatArt.H));
        art = new ChatArt(opt.Font) { Local = opt.LocalAI,
                            Model = opt.LocalAI ? opt.SelectedModel() : opt.AIProvider + " / " + opt.AIModel };
        ClientSize = new Size(Px(ChatArt.W), Px(ChatArt.H));
        startTop = area.Top + Math.Min(Px(139), Math.Max(0, area.Height - Px(ChatArt.H)) / 2);
        Location = new Point(area.Left + (area.Width - Width) / 2, startTop);
        transcript.ReadOnly = true;
        transcript.DetectUrls = false;
        transcript.BackColor = Theme.Current.Background;
        transcript.ForeColor = ChatArt.Text;
        transcript.BorderStyle = BorderStyle.None;
        transcript.Visible = true;
        transcript.MaxLength = Int32.MaxValue;
        transcript.Font = ChatArt.Face(Px(15),opt.Font);
        transcript.AccessibleName = "Conversation";
        draft.Multiline = true;
        draft.AcceptsReturn = true;
        draft.BorderStyle = BorderStyle.None;
        draft.MaxLength = 32000;
        draft.Font = ChatArt.Face(Px(16),opt.Font);
        draft.WordWrap = true;
        draft.ForeColor = ChatArt.Text;
        draft.BackColor = Theme.Current.Background;
        draft.AccessibleName = "Ask raybear";
        placeholder.BackColor = Theme.Current.Background;
        placeholder.ForeColor = ChatArt.Muted;
        placeholder.Font = draft.Font;
        placeholder.TextAlign = ContentAlignment.MiddleLeft;
        placeholder.Text = "Ask anything…";
        placeholder.Click += delegate
        {
            draft.Focus();
        };
        scroll = new ChatScrollBar(this, transcript);
        bearStream = typeof(ChatPanel).Assembly.GetManifestResourceStream("bear.gif");
        if (bearStream != null)
        {
            bear.Image = Image.FromStream(bearStream);
            if (!Effects)
            {
                var still = new Bitmap(bear.Image);
                bear.Image.Dispose();
                bear.Image = still;
            }
            bear.Click += delegate { draft.Focus(); };
            Controls.Add(bear);
            bear.BringToFront();
        }
        Controls.Add(draft);
        Controls.Add(placeholder);
        placeholder.BringToFront();
        draft.TextChanged += delegate
        {
            art.Ready = draft.Text.Trim().Length > 0;
            placeholder.Visible = draft.TextLength == 0;
            if (!Busy && art.Empty)
                art.Status = "";
            LayoutBar();
            Invalidate();
        };
        draft.GotFocus += delegate
        {
            art.Focused = true;
            Animate();
        };
        draft.LostFocus += delegate
        {
            art.Focused = false;
            Animate();
        };
        motion.Tick += delegate
        {
            Frame();
        };
        Shown += delegate
        {
            draft.Focus();
            clock.Restart();
            Animate();
        };
        FormClosing += delegate
        {
            if (Busy)
                active.Cancel();
            history.Clear();
            last = "";
        };
        FormClosed += delegate
        {
            var artwork = bear.Image;
            bear.Image = null;
            if (artwork != null) artwork.Dispose();
            if (bearStream != null) bearStream.Dispose();
            motion.Dispose();
            var menuFont=actions.Font;
            actions.Dispose();
            menuFont.Dispose();
            transcript.Font.Dispose();
            draft.Font.Dispose();
            tips.Dispose();
            art.Dispose();
        };
        actions.ShowImageMargin = false;
        actions.BackColor = Theme.Current.Background;
        actions.ForeColor = ChatArt.Text;
        actions.Renderer = new MenuStyle();
        actions.Font = ChatArt.Face(Px(13),opt.Font);
        foreach (var i in new[] { 0, 9, 4, 5, 6, 1, 2, 3 })
        {
            var row = actions.Items.Add(Names[i]);
            row.Tag = i;
            row.Click += delegate
            {
                ActionAt(i);
            };
        }
        actions.Opening += delegate
        {
            foreach (ToolStripItem item in actions.Items)
            {
                int k = (int)item.Tag;
                item.Enabled = k == 9 ? art.HasReply : k == 0 ? !Busy : k >= 4 && k <= 6 ? art.Empty : true;
            }
        };
        LayoutBar();
        using (var frame = PanelArt.Round(0, 0, Width, Height, Px(27))) Region = new Region(frame);
        Shown += delegate { RefreshWindowAppearance(); };
        if (Effects)
            Opacity = 0;
    }
    sealed class MenuStyle : ToolStripProfessionalRenderer
    {
        public MenuStyle()
        {
            RoundedEdges = false;
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using (var brush = new SolidBrush(e.Item.Selected ? Theme.Current.Selection : Theme.Current.Background))
                e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            e.Graphics.DrawRectangle(Pens.DimGray, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }
    readonly string[] Names = { "New chat    Ctrl+N",
                                "AI settings    Ctrl+,",
                                "Turn AI off",
                                "Close    Esc",
                                "Rewrite    Ctrl+1",
                                "Summarise    Ctrl+2",
                                "Explain code    Ctrl+3",
                                "Send    Enter",
                                "Settings",
                                "Copy reply    Ctrl+Shift+C",
                                "Actions    Ctrl+K" };
    readonly ContextMenuStrip actions = new ContextMenuStrip();
    readonly System.Windows.Forms.Timer motion = new System.Windows.Forms.Timer { Interval = 16 };
    readonly Stopwatch clock = new Stopwatch();
    readonly bool Effects = SystemInformation.IsMenuAnimationEnabled;
    int startTop;
    double closingAt = -1, doneAt = -1;
    bool opening = true;
    void LayoutBar()
    {
        int width = Px(645);
        if (draft.Width != width) draft.Width = width;
        int lines = Math.Max(1, Math.Min(4, 1 + draft.GetLineFromCharIndex(draft.TextLength)));
        int top = Px(ChatArt.H - 33) - draft.Font.Height / 2 - (lines-1)*draft.Font.Height;
        art.Divider = ChatArt.H - ChatArt.Bar - (int)Math.Round((lines-1)*draft.Font.Height / zoom);
        draft.SetBounds(Px(24), top, width, lines*draft.Font.Height + 3);
        placeholder.SetBounds(Px(28), top, Px(630), draft.Font.Height+1);
        bear.Bounds = Area((ChatArt.W - 160)/2, (ChatArt.Header + art.Divider - 104)/2, 160, 104);
        scroll.Arrange(Area(24, 72, 715, art.Divider - 88), Px(14));
    }
    double lastFrame;
    void Animate()
    {
        if (!IsDisposed && !Disposing && !motion.Enabled){
            lastFrame=clock.Elapsed.TotalMilliseconds;
            motion.Start();
        }
    }
    void Dismiss()
    {
        if (!Effects || opening)
        {
            Close();
            return;
        }
        if (closingAt < 0)
        {
            closingAt = clock.Elapsed.TotalMilliseconds;
            startTop = Top;
            Animate();
        }
    }
    void Frame()
    {
        double t = clock.Elapsed.TotalMilliseconds;
        art.Time = Effects ? t / 1000 : 0;
        if (closingAt >= 0)
        {
            double k = Math.Min(1, (t - closingAt) / 125);
            if (k >= 1)
            {
                motion.Stop();
                Close();
                return;
            }
            Opacity = WindowAppearance.Alpha(opt) * (1 - k * k);
            Top = startTop + (int)Math.Round(k*k*Px(7));
            return;
        }
        if (opening)
        {
            double k = Effects ? BarLayout.Reveal(t / 185,false) : 1;
            Opacity = WindowAppearance.Alpha(opt) * k;
            Top = startTop + (int)Math.Round((1-k)*Px(10));
            opening = k < 1;
        }
        double focus = art.Focused ? 1 : 0;
        art.Focus = Effects ? art.Focus + (focus - art.Focus)*BarLayout.FocusBlend(t-lastFrame) : focus;
        lastFrame=t;
        if(Math.Abs(art.Focus-focus)<.01)art.Focus=focus;
        if (doneAt >= 0 && t >= doneAt)
        {
            art.Status = "";
            doneAt = -1;
        }
        if (art.Busy && !opening && Math.Abs(art.Focus-focus) < .01)
            Invalidate(Area(14, 10, 38, 36));
        else
            Invalidate();
        if (!opening && Math.Abs(art.Focus - focus) < .01 && !(art.Busy && Effects) &&
            doneAt < 0)
            motion.Stop();
    }
    void ActionAt(int n)
    {
        switch (n)
        {
        case 0:
            if (Busy)
                return;
            transcript.Clear();
            draft.Clear();
            last = "";
            history.Clear();
            art.Empty = true;
            bear.Visible = true;
            art.HasReply = false;
            art.Status = "";
            placeholder.Text = "Ask anything…";
            draft.Focus();
            break;
        case 1:
        case 8:
            settings();
            return;
        case 2:
            off();
            return;
        case 10:
            actions.Show(this, new Point(Px(575), Px(55)));
            return;
        case 3:
            Dismiss();
            return;
        case 4:
        case 5:
        case 6:
            if (!art.Empty)
                return;
            string template = ChatArt.Prompts[n - 4];
            foreach (var prefix in ChatArt.Prompts)
                if (draft.Text.StartsWith(prefix))
                {
                    draft.Text = draft.Text.Substring(prefix.Length);
                    break;
                }
            Compose(template + draft.Text, false);
            break;
        case 7:
            if (Busy)
                active.Cancel();
            else
                Send();
            break;
        case 9:
            if (last != "")
                try
                {
                    Clipboard.SetText(last);
                    art.Status = "Copied";
                    doneAt = clock.Elapsed.TotalMilliseconds + 1300;
                    Animate();
                }
                catch
                {
                    art.Status = "Clipboard unavailable";
                }
            break;
        }
        Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == Keys.Escape)
        {
            if (Busy)
                active.Cancel();
            else
                Dismiss();
            return true;
        }
        if (k == (Keys.Control | Keys.K))
        {
            ActionAt(10);
            return true;
        }
        if (k == Keys.Enter || k == (Keys.Control | Keys.Enter))
        {
            if (!Busy)
                Send();
            return true;
        }
        if (k == (Keys.Control | Keys.N))
        {
            ActionAt(0);
            return true;
        }
        if (k == (Keys.Control | Keys.Oemcomma))
        {
            ActionAt(1);
            return true;
        }
        if (k == (Keys.Control | Keys.Shift | Keys.C))
        {
            ActionAt(9);
            return true;
        }
        if (k == (Keys.Control | Keys.D1) || k == (Keys.Control | Keys.D2) || k == (Keys.Control | Keys.D3))
        {
            ActionAt(4 + (int)(k & Keys.KeyCode) - (int)Keys.D1);
            return true;
        }
        return base.ProcessCmdKey(ref m, k);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (art == null || zoom <= 0)
            return;
        int hit = art.Hit((int)(e.X / zoom), (int)(e.Y / zoom));
        if (hit == art.Hover)
            return;
        art.Hover = hit;
        Cursor = hit < 0 ? Cursors.Default : Cursors.Hand;
        tips.SetToolTip(this, hit < 0 ? "" : hit == 7 && Busy ? "Stop   Esc" : Names[hit]);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        if (art != null && !IsDisposed)
        {
            art.Hover = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        int x = (int)(e.X / zoom), y = (int)(e.Y / zoom);
        int hit = art.Hit(x, y);
        if (hit >= 0)
        {
            ActionAt(hit);
            return;
        }
        if (y < ChatArt.Header)
        {
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
        }
        else
            draft.Focus();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (art == null || zoom <= 0)
            return;
        e.Graphics.ScaleTransform(zoom, zoom);
        art.Draw(e.Graphics);
    }
    public void RefreshWindowAppearance() { WindowAppearance.Apply(this, opt); }
    public void ApplyPalette()
    {
        BackColor = draft.BackColor = placeholder.BackColor = transcript.BackColor =
            actions.BackColor = bear.BackColor = ChatArt.Bg;
        draft.ForeColor = transcript.ForeColor = actions.ForeColor = ChatArt.Text;
        placeholder.ForeColor = ChatArt.Muted;
        var oldBody=transcript.Font; var oldDraft=draft.Font; var oldMenu=actions.Font;
        transcript.Font=ChatArt.Face(Px(15),opt.Font);
        draft.Font=ChatArt.Face(Px(16),opt.Font);
        placeholder.Font=draft.Font;
        actions.Font=ChatArt.Face(Px(13),opt.Font);
        oldBody.Dispose(); oldDraft.Dispose(); oldMenu.Dispose();
        art.ApplyFont(opt.Font);
        LayoutBar();
        scroll.ApplyPalette();
        Invalidate(true);
    }
    void AppendRole(string name)
    {
        transcript.Select(transcript.TextLength, 0);
        transcript.SelectionColor = Theme.Current.Accent;
        transcript.AppendText(name + "\n");
        transcript.SelectionColor = ChatArt.Text;
    }
    public void Compose(string text, bool send)
    {
        if (text != "")
        {
            draft.Text = text;
            draft.SelectionStart = draft.TextLength;
        }
        draft.Focus();
        if (send)
            Send();
    }
    async void Send()
    {
        string question = draft.Text.Trim();
        if (Busy || !opt.AIEnabled || question == "")
            return;
        var p = CloudProvider.Get(opt.AIProvider);
        bool local = opt.LocalAI;
        var model = local ? opt.SelectedModel() : opt.AIModel;
        var turns = new List<BearCloud.Turn>(history) { new BearCloud.Turn("user", question) };
        var cancel = active = new CancellationTokenSource();
        var token = cancel.Token;
        cancel.CancelAfter(TimeSpan.FromMinutes(3));
        var reply = new System.Text.StringBuilder();
        string previousReply = last;
        string engine = opt.EngineName();
        art.Empty = false;
        bear.Visible = false;
        art.Busy = true;
        art.HasReply = false;
        doneAt = -1;
        art.Streaming = false;
        Animate();
        int previousLength = transcript.TextLength;
        bool wasEmpty = transcript.TextLength == 0;
        draft.Clear();
        scroll.Append(delegate
        {
            if (!wasEmpty) transcript.AppendText("\n\n");
            AppendRole("You");
            transcript.AppendText(question + "\n\n");
            AppendRole(engine);
        }, true);
        draft.ReadOnly = true;
        placeholder.Text = "Thinking…";
        last = "";
        art.Status = "";
        Invalidate();
        Action<string> append = fragment =>
        {
            if (token.IsCancellationRequested)
                return;
            lock (reply) reply.Append(fragment);
        };
        var paint = new System.Windows.Forms.Timer { Interval = 50 };
        int written = 0;
        Action<bool> flush = final =>
        {
            string delta;
            lock (reply)
            {
                delta = ChatText.Read(reply, ref written, final);
            }
            if (delta.Length > 0)
            {
                scroll.Append(delegate { transcript.AppendText(delta); }, false);
                if (!art.Streaming)
                {
                    art.Streaming = true;
                    placeholder.Text = "Writing…";
                    Invalidate(Area(0, 0, ChatArt.W, ChatArt.Header));
                }
            }
        };
        paint.Tick += delegate
        {
            if (!IsDisposed && !Disposing && !token.IsCancellationRequested)
                flush(false);
        };
        paint.Start();
        try
        {
            await Task.Run(
                () =>
                {
                    if (local)
                        LocalModel.Send(opt.AIEnabled, turns, append, token, model);
                    else
                        BearCloud.Send(opt.AIEnabled, p, model, turns, append, token);
                },
                token);
            if (IsDisposed || Disposing)
                return;
            token.ThrowIfCancellationRequested();
            paint.Stop();
            flush(true);
            last = reply.ToString();
            turns.Add(new BearCloud.Turn("assistant", last));
            while (turns.Count > 12 || turns.Sum(t => t.content.Length) > 64000)
                turns.RemoveRange(0, 2);
            history = turns;
            art.Status = "";
            art.HasReply = true;
            if (!token.IsCancellationRequested && !String.IsNullOrWhiteSpace(last)) {
                if(opt.Sounds)NotificationSound.Play();
                if(ReplyReady!=null)ReplyReady();
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                art.Status = token.IsCancellationRequested ? "Stopped or timed out."
                             : ex is InvalidDataException || ex is InvalidOperationException
                                 ? ex.Message
                                 : "Could not complete the request. Check AI settings.";
                scroll.Append(delegate { transcript.Select(previousLength,transcript.TextLength-previousLength); transcript.SelectedText=""; }, true);
                art.Empty = wasEmpty;
                bear.Visible = wasEmpty;
                last = previousReply;
                art.HasReply = last != "";
                draft.Text = question;
                draft.SelectionStart = draft.TextLength;
            }
        }
        finally
        {
            paint.Stop();
            paint.Dispose();
            active = null;
            cancel.Dispose();
            if (!IsDisposed && !Disposing)
            {
                draft.ReadOnly = false;
                art.Busy = false;
                art.Streaming = false;
                Animate();
                placeholder.Text = art.Empty ? "Ask anything…" : "Ask a follow-up…";
                Invalidate();
                draft.Focus();
            }
        }
    }
}
