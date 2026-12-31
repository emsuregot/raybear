using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class VaultPicker
{
    // Windows IFileOpenDialog with FOS_PICKFOLDERS. Slots follow IFileDialog.
    [ComImport,Guid("D57C7288-D4AD-4768-BE02-9D969532D960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Picker {
        [PreserveSig]int Show(IntPtr parent);
        void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise();
        void SetOptions(uint flags);void GetOptions(out uint flags);
        void SetDefaultFolder();void SetFolder();void GetFolder();void GetCurrentSelection();
        void SetFileName();void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string text);
        void SetOkButtonLabel();void SetFileNameLabel();void GetResult(out Item item);
    }
    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void BindToHandler();void GetParent();
        void GetDisplayName(uint kind,[MarshalAs(UnmanagedType.LPWStr)]out string value);
    }
    static string Browse(IntPtr owner){
        var dlg=(Picker)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
        Item folder=null;
        try{
            uint flags;dlg.GetOptions(out flags);dlg.SetOptions(flags|0x20u|0x40u|0x800u);
            dlg.SetTitle("Choose your Obsidian vault root");
            int hr=dlg.Show(owner);if(hr==unchecked((int)0x800704C7))return null;
            Marshal.ThrowExceptionForHR(hr);
            dlg.GetResult(out folder);string path;folder.GetDisplayName(0x80058000,out path);return path;
        }finally{if(folder!=null)Marshal.ReleaseComObject(folder);Marshal.ReleaseComObject(dlg);}
    }
    public static string Choose(Form owner,string initial){
        using(var form=new Form{Text="Raybear  /  Obsidian",ClientSize=new Size(568,165),
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=Theme.Current.Background,
            ForeColor=Theme.Current.Text,AutoScaleMode=AutoScaleMode.Font}){
            var label=new Label{Text="Paste the vault folder that contains .obsidian",AutoSize=true,Left=18,Top=18};
            var box=new TextBox{Left=20,Top=45,Width=432,Text=initial??"",MaxLength=1024};
            var info=new Label{Left=18,Top=78,Width=530,Height=32,ForeColor=Theme.Current.Accent};
            var browse=new Button{Text="Browse…",Left=462,Top=43,Width=86};
            var save=new Button{Text="Use vault",Left=448,Top=117,Width=100};
            var cancel=new Button{Text="Cancel",Left=348,Top=117,Width=90,DialogResult=DialogResult.Cancel};
            foreach(var button in new[]{browse,save,cancel})button.FlatStyle=FlatStyle.Flat;
            browse.Click+=delegate{try{var path=Browse(form.Handle);if(path!=null)box.Text=path;}
                catch(Exception){info.Text="Paste the full folder path in the field above.";}};
            save.Click+=delegate{try{box.Text=Bridge.Root(box.Text);form.DialogResult=DialogResult.OK;}
                catch(Exception ex){info.Text=ex.Message;box.Focus();}};
            form.Controls.AddRange(new Control[]{box,label,browse,info,save,cancel});
            form.AcceptButton=save;form.CancelButton=cancel;
            return form.ShowDialog(owner)==DialogResult.OK?box.Text:null;
        }
    }
}
