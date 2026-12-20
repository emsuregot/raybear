using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Launcher
{
    void ConfigureAI()
    {
        Hide();
        if (aiSettings != null)
        {
            aiSettings.Activate();
            return;
        }
        StopAI();
        var f = new BearForm("AI settings", 630, 476, Icon);
        aiSettings = f;
        f.FormClosed += delegate
        {
            aiSettings = null;
        };
        f.LabelAt("Ollama",24,16,580,38,true);
        f.LabelAt(opt.AIEnabled?"Active   ·   "+opt.EngineName():"AI is off",24,58,580,32);
        f.LabelAt("Model",24,110,580,24);
        var modelField = new ComboBox { DropDownStyle=ComboBoxStyle.DropDown, MaxLength=200,
            FlatStyle=FlatStyle.Flat, BackColor=Theme.Current.Selection, ForeColor=Theme.Current.Text };
        f.Place(modelField,24,141,444,36);
        modelField.Text=opt.SelectedModel();
        var info=f.LabelAt("",24,188,580,48);
        var refresh=f.ButtonAt("Refresh",484,136,120,delegate{});
        bool pulling=false;
        Func<Task> reload=async delegate {
            if(!refresh.Enabled)return;
            refresh.Enabled=false;
            info.Text="Checking installed models…";
            try{
                var names=await Task.Run(()=>LocalModel.Installed());
                if(f.IsDisposed)return;
                string current=modelField.Text;
                modelField.BeginUpdate();
                try{
                    modelField.Items.Clear();
                    modelField.Items.AddRange(names);
                    modelField.Text=current;
                }finally{modelField.EndUpdate();}
                if(!pulling)info.Text=names.Length==0?"No models installed. Type a name and choose Download model.":
                    "Installed models · "+names.Length+"    Pick one or type a model name.";
            }catch(Exception){
                if(!f.IsDisposed && !pulling)info.Text="Start Ollama and click Refresh, or enter a model name.";
            }finally{if(!f.IsDisposed)refresh.Enabled=true;}
        };
        refresh.Click+=async delegate{await reload();};
        f.Shown+=async delegate{await reload();};
        f.ButtonAt("Default",440,248,164,()=>{if(!pulling)modelField.Text=LocalModel.Name;});
        f.LabelAt("Use a local chat model such as llama3.2:3b. Raybear asks Ollama to free its memory after each reply.",24,308,580,70);
        f.ButtonAt("Get Ollama ↗", 24, 248, 157,
                   () =>
                   {
                       try
                       {
                           Process.Start("https://ollama.com/download/windows");
                       }
                       catch
                       {
                           info.Text = "Open ollama.com/download/windows in your browser.";
                       }
                   });
        var pull = f.ButtonAt("Download model", 194, 248, 222,
                              () =>
                              {});
        pull.Click += async (s, e) =>
        {
            string chosen = modelField.Text.Trim();
            if (!LocalModel.ValidName(chosen)) { info.Text = "Enter a valid model name."; return; }
            if (!pull.Enabled)
                return;
            string cli =
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                             "Programs", "Ollama", "ollama.exe");
            if (!File.Exists(cli))
            {
                info.Text = "If Ollama is installed elsewhere, run ollama pull " + chosen + " in PowerShell.";
                return;
            }
            pulling=true; modelField.Enabled=false; pull.Enabled = false;
            info.Text = "Downloading model through Ollama. Check the progress window.";
            try
            {
                var start = new ProcessStartInfo(cli, "pull " + chosen) { UseShellExecute = false };
                start.EnvironmentVariables["OLLAMA_HOST"] = "127.0.0.1:11434";
                using (var p = Process.Start(start))
                {
                    await Task.Run(() => p.WaitForExit());
                    if (f.IsDisposed)return;
                    if(p.ExitCode==0)await reload();
                    if (!f.IsDisposed)
                        info.Text =
                            p.ExitCode == 0
                                ? "Model is ready. Click Use local AI, then press Tab in search."
                                : "Download failed. Open Ollama and check your connection before retrying.";
                }
            }
            catch
            {
                if (!f.IsDisposed)
                    info.Text = "Open Ollama, then run ollama pull " + chosen + " in PowerShell.";
            }
            finally
            {
                if (!f.IsDisposed)
                    {pulling=false;modelField.Enabled=true;pull.Enabled=true;}
            }
        };
        f.ButtonAt("Cloud settings", 24, 404, 158,
                   () =>
                   {
                       f.Close();
                       ConfigureCloud();
                   });
        f.ButtonAt("Turn AI off", 288, 404, 138,
                   () =>
                   {
                       if(!SetLocal(false,null,f))info.Text="Could not save settings.";
                   });
        f.ButtonAt("Use local AI", 438, 404, 166,
                   () =>
                   {
                       if (!LocalModel.ValidName(modelField.Text)) { info.Text = "Enter a valid model name."; return; }
                       if(pulling){info.Text="Wait for the download to finish.";return;}
                       if(!SetLocal(true,modelField.Text.Trim(),f))info.Text="Could not save the model. Check settings permissions.";
                   },
                   true);
        f.Show();
        f.Activate();
    }
    bool SetLocal(bool enabled,string chosen=null,Form dialog=null)
    {
        bool oldLocal=opt.LocalAI,oldEnabled=opt.AIEnabled;
        string oldModel=opt.OllamaModel;
        if(chosen!=null)opt.OllamaModel=chosen;
        if(enabled)opt.LocalAI=true;
        opt.AIEnabled=enabled;
        if(!Save(config,opt)){
            opt.LocalAI=oldLocal;opt.AIEnabled=oldEnabled;opt.OllamaModel=oldModel;
            return false;
        }
        if(dialog!=null)dialog.Close();
        StopAI();
        UpdateSwitch();
        Open(false);
        Notice(enabled?"Local AI on · "+opt.SelectedModel():"AI off",false);
        return true;
    }
}
