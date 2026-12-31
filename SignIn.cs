using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

// User-selected Windows sign-in integration. No service, stored password or elevation.
internal static class SignIn
{
    const int Interactive=3,CreateOrUpdate=6,Logon=9,Exec=0;
    const string Owner="Raybear / current-user sign-in";
    internal static string Shortcut {
        get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"raybear.lnk");}
    }
    internal static void Configure(dynamic task,string user,string exe)
    {
        task.RegistrationInfo.Description=Owner;
        task.Principal.UserId=user;
        task.Principal.LogonType=Interactive;
        task.Principal.RunLevel=0;
        task.Settings.DisallowStartIfOnBatteries=false;
        task.Settings.StopIfGoingOnBatteries=false;
        task.Settings.RunOnlyIfIdle=false;
        task.Settings.RunOnlyIfNetworkAvailable=false;
        task.Settings.StartWhenAvailable=true;
        task.Settings.ExecutionTimeLimit="PT0S";
        task.Settings.MultipleInstances=2;
        task.Settings.Enabled=true;
        dynamic trigger=task.Triggers.Create(Logon);
        trigger.UserId=user;
        trigger.Enabled=true;
        trigger.Delay="PT0S";
        dynamic action=task.Actions.Create(Exec);
        action.Path=exe;
        action.WorkingDirectory=Path.GetDirectoryName(exe);
        action.Arguments="--hidden";
    }
    static object Existing(dynamic folder,string name)
    {
        try{
            dynamic task=folder.GetTask(name);
            if((string)task.Definition.RegistrationInfo.Description!=Owner)
                throw new InvalidOperationException("Task name already in use");
            return task;
        }catch(COMException e){
            if(e.ErrorCode==unchecked((int)0x80070002))return null;
            throw;
        }catch(FileNotFoundException){return null;}
    }
    static bool Targets(dynamic task,string exe)
    {
        foreach(dynamic action in task.Definition.Actions)
            return action.Type==Exec && String.Equals((string)action.Path,exe,StringComparison.OrdinalIgnoreCase)
                && action.Arguments=="--hidden";
        return false;
    }
    static void Standard(string exe)
    {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(Shortcut);
        link.TargetPath=exe;
        link.WorkingDirectory=Path.GetDirectoryName(exe);
        link.Arguments="--hidden";
        link.Save();
    }
    internal static void RemoveOwned(string exe){
        if(File.Exists(Shortcut)){
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(Shortcut);
            if(String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase))File.Delete(Shortcut);
        }
        using(var identity=WindowsIdentity.GetCurrent()){
            string name="Raybear sign-in "+identity.User.Value;
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            dynamic folder=service.GetFolder(@"\");
            dynamic task=Existing(folder,name);
            if(task!=null && Targets(task,exe))folder.DeleteTask(name,0);
        }
    }
    internal static string Apply(string mode,string exe)
    {
        if(mode=="Standard")Standard(exe);
        if(mode=="Off")File.Delete(Shortcut);
        using(var identity=WindowsIdentity.GetCurrent()){
            string user=identity.Name,name="Raybear sign-in "+identity.User.Value;
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            dynamic folder=service.GetFolder("\\");
            dynamic old=Existing(folder,name);
            if(mode=="Fast"){
                dynamic task=service.NewTask(0);
                Configure(task,user,exe);
                folder.RegisterTaskDefinition(name,task,CreateOrUpdate,user,null,Interactive,null);
                dynamic saved=Existing(folder,name);
                if(saved==null || !saved.Enabled ||
                   !Targets(saved,exe))
                    throw new IOException("Sign-in task could not be verified");
                File.Delete(Shortcut);
                return "Fast";
            }
            if(mode=="Off" || mode=="Standard"){
                if(old!=null)folder.DeleteTask(name,0);
                return mode;
            }
            if(old!=null && old.Enabled){
                if(!Targets(old,exe))
                    return "Fast · another copy";
                return File.Exists(Shortcut)?"Fast + shortcut":"Fast";
            }
            return File.Exists(Shortcut)?"Standard":"Off";
        }
    }
}
