using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    bool dictionaryOpen;
    string dictionaryWord, dictionaryMessage;
    int senseIndex;
    List<WordLookup.Sense> senses;
    readonly Dictionary<string,List<WordLookup.Sense>> wordCache =
        new Dictionary<string,List<WordLookup.Sense>>(StringComparer.OrdinalIgnoreCase);

    bool BeginDictionary(string q){
        var term=WordLookup.Term(q);
        if(term==null)return false;
        dictionaryOpen=true;dictionaryWord=term;senseIndex=0;senses=null;
        shown=new List<Entry>();selected=offset=0;expanded=false;
        ResizePanel();UpdatePulse();
        if(term.Length==0)dictionaryMessage="Type an English word after :dict";
        else if(term.Length>80 || term=="." || term=="..")dictionaryMessage="Enter a shorter word or phrase.";
        else if(!wordCache.TryGetValue(term,out senses)){
            dictionaryMessage="Looking up the word…";
            LookupWord(term);
        }
        Invalidate();return true;
    }
    async void LookupWord(string term){
        var job=queryJob=new CancellationTokenSource();
        try{
            await Task.Delay(420,job.Token);
            var found=await Task.Run(()=>WordLookup.Fetch(term,job.Token),job.Token);
            if(job.IsCancellationRequested || queryJob!=job || IsDisposed || !dictionaryOpen)return;
            if(found.Count==0)dictionaryMessage="No entry found. Check the spelling or try the base form.";
            else {
                if(wordCache.Count>=100)wordCache.Clear();
                senses=wordCache[term]=found;
            }
        }catch(Exception){
            if(!job.IsCancellationRequested && queryJob==job)
                dictionaryMessage="Dictionary unavailable. Check your connection and press Enter to retry.";
        }finally{
            if(queryJob==job){queryJob=null;if(!IsDisposed && !Disposing)Invalidate();}
            job.Dispose();
        }
    }
    void MoveSense(int delta){
        if(senses==null)return;
        senseIndex=Math.Max(0,Math.Min(senses.Count-1,senseIndex+delta));Invalidate();
    }
    string DictionaryLink(){
        string template;
        if(dictionaryWord.Length==0 || dictionaryWord.Length>80 || !opt.On("Web searches") ||
           !opt.Links.TryGetValue(":dict",out template) || String.IsNullOrEmpty(template))return null;
        return Search.Link(template,dictionaryWord);
    }
    bool DictionaryKey(Keys k){
        switch(k){
        case Keys.Up:case Keys.PageUp: MoveSense(-1);return true;
        case Keys.Down:case Keys.PageDown: MoveSense(1);return true;
        case Keys.Control|Keys.Enter:
            string url=DictionaryLink();
            if(url!=null)try{Start(url);}catch(Exception){System.Media.SystemSounds.Beep.Play();}
            return true;
        case Keys.Enter:
            if(dictionaryWord.Length==0){input.Text=":dict ";input.SelectionStart=input.TextLength;}
            else if(senses==null && queryJob==null)Filter();
            return true;
        case Keys.Control|Keys.C:
            if(input.SelectionLength>0)return false;
            if(senses!=null)Copy(senses[senseIndex].definition,false);
            return true;
        case Keys.Escape:input.Clear();return true;
        case Keys.Tab:case Keys.Control|Keys.K:return true;
        }
        return false;
    }
    Font WordFont(string preferred,string fallback,int size){
        var f=new Font(preferred,Px(size),FontStyle.Regular,GraphicsUnit.Pixel);
        if(f.Name.Equals(preferred,StringComparison.OrdinalIgnoreCase))return f;
        f.Dispose();return new Font(fallback,Px(size),FontStyle.Regular,GraphicsUnit.Pixel);
    }
    void PaintDictionary(Graphics g){
        var s=senses==null?null:senses[senseIndex];
        var ink=Color.FromArgb(34,34,34);var muted=Color.FromArgb(87,84,78);
        using(var paper=new SolidBrush(Color.FromArgb(245,241,235)))
        using(var line=new Pen(Color.FromArgb(205,199,189),Math.Max(1f,scale)))
        using(var title=WordFont("Noto Serif","Georgia",32))
        using(var body=WordFont("Inter","Segoe UI",17))
        using(var example=WordFont("Source Serif 4","Georgia",15)){
            g.FillRectangle(paper,Px(2),Px(50),Width-Px(4),Height-Px(52));
            art.Text(g,"dictionary   /   english",art.Small,muted,28,60,340,24);
            art.Text(g,s==null?"":(senseIndex+1)+" / "+senses.Count,art.Small,muted,634,60,90,24,true);
            art.Text(g,s==null?(dictionaryWord==""?"Dictionary":dictionaryWord):s.Word??dictionaryWord,title,ink,27,86,425,48);
            if(s!=null)art.Text(g,(s.Speech??"")+"    "+s.IPA,example,muted,461,97,264,28);
            g.DrawLine(line,Px(28),Px(145),Px(360),Px(145));
            g.DrawLine(line,Px(390),Px(145),Px(722),Px(145));
            art.Text(g,"✧",body,muted,360,132,30,26,true);
            var flags=TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding;
            bool hasExample=s!=null && !String.IsNullOrWhiteSpace(s.example);
            string meaning=s==null?dictionaryMessage:s.definition;
            if(hasExample && TextRenderer.MeasureText(g,meaning,body,new Size(Px(690),Int32.MaxValue),flags).Height>Px(76))hasExample=false;
            TextRenderer.DrawText(g,meaning,body,new Rectangle(Px(29),Px(162),Px(690),Px(hasExample?76:128)),ink,flags);
            if(hasExample)TextRenderer.DrawText(g,"“"+s.example+"”",example,new Rectangle(Px(29),Px(242),Px(690),Px(48)),muted,flags);
            art.Text(g,"Free Dictionary API  ·  Wiktionary  "+(s==null?"":s.Credit),art.Small,muted,28,291,695,24);
            g.DrawLine(line,Px(28),Px(321),Px(722),Px(321));
            string help=(s!=null && senses.Count>1?"↑ ↓ meanings    ":"")+(s!=null?"Ctrl+C copy    ":"")+
                (DictionaryLink()!=null?"Ctrl+Enter web    ":"")+"Esc back";
            art.Text(g,help,art.Small,ink,28,328,695,32);
        }
    }
}
