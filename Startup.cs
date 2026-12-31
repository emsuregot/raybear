using System;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Linq;

static class Startup
{
    static string log;
    static readonly System.Diagnostics.Stopwatch elapsed=System.Diagnostics.Stopwatch.StartNew();
    static bool reporting;
    internal static void Trace(string message)
    {
        try
        {
            File.AppendAllText(log,
                               DateTime.Now.ToString("HH:mm:ss.fff") + "  +" + elapsed.ElapsedMilliseconds + " ms  " + message + Environment.NewLine);
        }
        catch
        {
        }
    }
    static void Report(Exception ex)
    {
        if (reporting)
            return;
        reporting = true;
        Trace(ex.GetType().FullName + " " + ex.Message + Environment.NewLine + ex.StackTrace);
        MessageBox.Show(ex.GetBaseException().Message + "\n\nLog location\n" + log,
                        "raybear startup or runtime error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        reporting = false;
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            elapsed.Restart();
            log = Path.Combine(Path.GetTempPath(), "raybear-startup.log");
            if(args.Length==1 && args[0].StartsWith("--yasb-",StringComparison.Ordinal))return Launcher.SignalYasb(args[0]);
            if(args.Length>0 && args[0]=="--finish")return Launcher.FinishHelper(args);
            if(args.Length>0 && (args[0]=="--setup-config" || args[0]=="--setup-state" || args[0]=="--setup-remove"))
                return Setup.Run(args);
            Native.InitDisplay();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Report(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Report((Exception)e.ExceptionObject);
            using (var single = new Mutex(false, "Local\\raybearV1"))
            {
                bool acquired;
                try
                {
                    acquired = single.WaitOne(args.Contains("--restart") ? 5000 : 0);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }
                if (!acquired)
                {
                    if(args.Contains("--hidden"))return 0;
                    using (var signal = EventWaitHandle.OpenExisting("Local\\raybearShowV2"))
                    {
                        signal.Set();
                    }
                    return 0;
                }
                try
                {
                    using (var show =
                               new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\raybearShowV2"))
                    {
                        try
                        {
                            File.WriteAllText(log,  "raybear "+ReleaseInfo.Version+"  " + DateTime.Now + Environment.NewLine);
                        }
                        catch
                        {
                        }
                        Trace("Starting .NET " + Environment.Version);
                        Run(show);
                        Trace("Closed");
                    }
                }
                finally
                {
                    single.ReleaseMutex();
                }
            }
            return 0;
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            MessageBox.Show("Another raybear is running. Quit it from the tray or close raybear.exe in " +
                                "Task Manager, then open this copy again.",
                            "raybear");
            return 2;
        }
        catch (Exception ex)
        {
            Report(ex);
            return 1;
        }
    }
    static void Run(EventWaitHandle show)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Trace("Creating launcher");
        using (var ui = new Launcher())
        {
            var listener =
                ThreadPool.RegisterWaitForSingleObject(show,
                                                       (s, timeout) =>
                                                       {
                                                           try
                                                           {
                                                               ui.BeginInvoke(new Action(ui.Reopen));
                                                           }
                                                           catch (InvalidOperationException)
                                                           {
                                                           }
                                                       },
                                                       null, Timeout.Infinite, false);
            try
            {
                Application.Run(ui);
                ui.FinishUpdate();
            }
            finally
            {
                listener.Unregister(null);
            }
        }
    }
}
