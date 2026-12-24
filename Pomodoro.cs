using System;
using System.Diagnostics;

partial class Launcher
{
    readonly Stopwatch pomoTime=Stopwatch.StartNew();
    PomoClock pomo=new PomoClock();
    ReminderPopup pomoBar;
    readonly PomoPeek peek=new PomoPeek();
    System.Windows.Forms.Timer peekTimer;
    void OpenPomoPeek()
    {
        if(pomoBar!=null && pomoBar.IsLeaving)pomoBar.Close();
        peek.Open(pomoTime.ElapsedMilliseconds);
        if(peekTimer==null) {
            peekTimer=new System.Windows.Forms.Timer { Interval=PomoPeek.Lifetime };
            peekTimer.Tick+=delegate {
                peekTimer.Stop();
                peek.Clear();
                if(pomoBar==null)return;
                if(pomoBar.Visible)pomoBar.Dismiss();
                else pomoBar.Close();
            };
        }
        peekTimer.Stop();
        peekTimer.Start();
    }

    bool PomoQuery(string cmd)
    {
        string[] words=cmd.Split(new[]{' ','\t'},2);
        if(!words[0].Equals("!pomo",StringComparison.OrdinalIgnoreCase) &&
           !words[0].Equals("!focus",StringComparison.OrdinalIgnoreCase))return false;
        string arg=words.Length==1?"":words[1].Trim().ToLowerInvariant();
        shown.Clear();
        string prefix=opt.Prefix+"pomo ";
        if(pomo.Active) {
            if(arg=="" || arg=="status" || arg=="show")
                shown.Add(new Entry("Show Pomodoro · "+PomoText(),ShowPomo,"◷","Pomodoro"));
            if(arg=="" || arg==(pomo.Paused?"resume":"pause"))
                shown.Add(new Entry(pomo.Paused?"Resume timer":"Pause timer",TogglePomo,"◷","Pomodoro"));
            if(arg=="" || arg=="stop")
                shown.Add(new Entry("Stop Pomodoro",delegate{StopPomo();Hide();},"×","Pomodoro"));
            if(shown.Count==0)shown.Add(new Entry("Timer active · "+prefix+"stop to cancel",ShowPomo));
        } else {
            bool auto;
            var values=PomoClock.Parse(arg=="start"?"":arg,out auto);
            if(values!=null)
                shown.Add(new Entry(auto
                    ? "Auto · 4 × "+PomoFormat(values[0])+"  /  "+PomoFormat(values[1])+"  /  "+PomoFormat(values[2])
                    : "Start focus · "+PomoFormat(values[0])+"  /  break · "+
                      PomoFormat(!pomo.Automatic && (pomo.Rounds+1)%4==0?values[2]:values[1]),delegate{
                    if(pomo.Active || !opt.Pomodoro)return;
                    pomo.Start(pomoTime.ElapsedMilliseconds,values[0],values[1],values[2],auto);
                    BarEvent("Focus started");
                    ShowPomo();
                    if(opt.Sounds)NotificationSound.Pomodoro(true);
                },"◷","Pomodoro"));
            else if(arg=="status" || arg=="show")
                shown.Add(new Entry(pomo.Finished?"Break complete":"No active timer",()=>CommandDraft(prefix)));
            else shown.Add(new Entry("Try "+prefix+"25m 5m 15m",()=>CommandDraft(prefix)));
        }
        return true;
    }
    static string PomoFormat(int seconds) { return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00"); }
    string PomoText()
    {
        return pomo.Finished?(pomo.Automatic?"Set complete":"Break complete"):PomoFormat(pomo.Seconds(pomoTime.ElapsedMilliseconds))+
            (pomo.Paused?"  ·  Paused":"");
    }
    void ShowPomo()
    {
        Hide();
        OpenPomoPeek();
        UpdatePulse();
        RefreshPomo();
    }
    void TogglePomo()
    {
        if(!pomo.Active)return;
        pomo.Toggle(pomoTime.ElapsedMilliseconds);
        ShowPomo();
    }
    void StopPomo()
    {
        peek.Clear();
        if(peekTimer!=null){peekTimer.Stop();peekTimer.Dispose();peekTimer=null;}
        pomo=new PomoClock();
        if(pomoBar!=null)pomoBar.Close();
        UpdatePulse();
    }
    void TickPomo()
    {
        if(!pomo.Active || pomo.Paused)return;
        int change=pomo.Tick(pomoTime.ElapsedMilliseconds);
        if(change!=0) {
            OpenPomoPeek();
            BarEvent(pomo.Finished?"Break complete":pomo.Resting?"Break started":"Focus started");
            if(opt.Sounds && (change==1 || change==3))NotificationSound.Pomodoro(change==3);
            UpdatePulse();
        }
        RefreshPomo();
    }
    void RefreshPomo()
    {
        if(IsDisposed || Disposing || !opt.Pomodoro)return;
        if(confirmation!=null || activeReminder!=null || playingBar!=null || caffeineBar!=null) {
            if(pomoBar!=null)pomoBar.Hide();
            return;
        }
        if(!peek.Visible(pomoTime.ElapsedMilliseconds) || (!pomo.Active && !pomo.Finished))return;
        if(pomoBar==null) {
            pomoBar=new ReminderPopup(PomoText(),Icon,Theme.Current.EffectiveFont(opt.Font),pomoClick:TogglePomo);
            pomoBar.FormClosed+=delegate {
                pomoBar=null;
                peek.Clear();
                if(peekTimer!=null)peekTimer.Stop();
            };
        }
        string phase=pomo.Finished?"Done":pomo.Resting?(pomo.Rounds%4==0?"Long break":"Break"):"Focus";
        int round=pomo.Rounds+(pomo.Active && !pomo.Resting?1:0);
        float progress=pomo.Finished?1:1-pomo.Remaining(pomoTime.ElapsedMilliseconds)/(1000f*pomo.Duration);
        pomoBar.SetPomodoro(phase+" · "+round+(pomo.Automatic?"/4":""),PomoText(),progress);
        if(!pomoBar.Visible)pomoBar.Show();
    }
}
