using System;
using System.Threading.Tasks;

partial class Launcher
{
    long caffeineUntil;
    ReminderPopup caffeineBar;

    string CaffeineStatus()
    {
        if(!awake)return "Normal sleep settings";
        if(caffeineUntil==0)return "Awake until off or quit";
        var remaining=TimeSpan.FromTicks(Math.Max(0,caffeineUntil-DateTime.UtcNow.Ticks));
        return "Awake for "+(int)remaining.TotalHours+"h "+remaining.Minutes+"m "+remaining.Seconds+"s";
    }
    bool CaffeineQuery(string cmd)
    {
        var parts=cmd.Split(new[]{' ','\t'},2);
        if(!parts[0].Equals("!caffeine",StringComparison.OrdinalIgnoreCase))return false;
        shown.Clear();
        string arg=parts.Length==1?"":parts[1].Trim().ToLowerInvariant();
        int seconds=CaffeineSeconds.Parse(arg);
        if(arg=="status")
            shown.Add(new Entry(CaffeineStatus(),ShowCaffeineBar,"\uE945","Caffeine"));
        else if(seconds>0 || arg=="" || arg=="on" || arg=="off")
        {
            bool enable=arg==""?!awake:arg!="off";
            string action=seconds>0?"Keep awake for "+arg:enable?"Keep awake until off or quit":"Restore normal sleep";
            shown.Add(new Entry(action,()=>ChangeCaffeine(enable,seconds),"\uE945","Caffeine"));
        }
        else shown.Add(new Entry("Use on, off, status or 1s to 24h",()=>CommandDraft(opt.Prefix+"caffeine ")));
        return true;
    }
    void ChangeCaffeine(bool enable,int seconds)
    {
        // Set and clear the request on the same UI thread, including expiry.
        if(Native.SetThreadExecutionState(enable ? 0x80000003u : 0x80000000u)==0)
        {
            if(!enable && awake)caffeineUntil=DateTime.UtcNow.AddMinutes(1).Ticks;
            UpdatePulse();
            Notice("Windows could not change the sleep request");
            return;
        }
        if(awake!=enable)BarEvent(enable?"Caffeine · On":"Caffeine · Off");
        awake=enable;
        caffeineUntil=enable && seconds>0 ? DateTime.UtcNow.AddSeconds(seconds).Ticks : 0;
        UpdatePulse();
        ShowCaffeineBar();
    }
    void CloseCaffeineBar()
    {
        if(caffeineBar!=null && !caffeineBar.IsDisposed)caffeineBar.Close();
        caffeineBar=null;
    }
    async void ShowCaffeineBar()
    {
        CloseCaffeineBar();
        if(confirmation!=null || activeReminder!=null)return;
        if(playingBar!=null)playingBar.Close();
        var popup=new ReminderPopup(CaffeineStatus(),Icon,Theme.Current.EffectiveFont(opt.Font),
            caffeineLabel:awake?"Caffeine · On":"Caffeine · Off");
        caffeineBar=popup;
        popup.FormClosed+=delegate { if(caffeineBar==popup){caffeineBar=null;RefreshPomo();} };
        RefreshPomo(); popup.Show();
        await Task.Delay(3000);
        if(!popup.IsDisposed && caffeineBar==popup)popup.Dismiss();
    }
}
