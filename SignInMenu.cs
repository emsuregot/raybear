using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;

partial class Launcher
{
    const string SignInPage="launch at sign-in   /   Esc back";
    bool signInBusy;
    void SignInMenu()
    {
        Push(new List<Entry>(),SignInPage);
        ChangeSignIn(null);
    }
    List<Entry> SignInRows(string state)
    {
        return new List<Entry>{
            new Entry("Fast · at logon, including on battery",()=>ChangeSignIn("Fast"),"↗",state=="Fast"?"Active":"Select"),
            new Entry("Standard · Windows Startup folder",()=>ChangeSignIn("Standard"),"↗",state=="Standard"?"Active":"Select"),
            new Entry("Off",()=>ChangeSignIn("Off"),"×",state=="Off"?"Active":"Select"),
            new Entry(state,()=>ChangeSignIn(null),"↻","Refresh"),
            new Entry("View startup timing",()=>Start("notepad.exe","\""+Path.Combine(Path.GetTempPath(),"raybear-startup.log")+"\""),"◷","Log")
        };
    }
    async void ChangeSignIn(string mode)
    {
        if(signInBusy){SetPage(SignInRows("Working…"),SignInPage,"",0);return;}
        signInBusy=true;
        string exe=Application.ExecutablePath,state;
        int row=mode==null?0:selected;
        if(mode==null)SetPage(SignInRows("Checking…"),SignInPage,"",0);
        try{
            state=await Task.Run(()=>SignIn.Apply(mode,exe));
            if(mode!=null && opt.Sounds)NotificationSound.Toggle(mode!="Off");
        }catch(Exception ex){
            Startup.Trace("Sign-in "+mode+" "+ex.Message);
            state=File.Exists(SignIn.Shortcut)?"Shortcut present · task unverified":"Task unverified · see log";
            if(mode=="Fast")state="Fast setup failed · try Standard or view log";
        }finally{signInBusy=false;}
        if(!IsDisposed && !Disposing && Visible && page==SignInPage)
            SetPage(SignInRows(state),SignInPage,"",row);
    }
}
