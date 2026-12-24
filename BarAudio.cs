using System;
using System.Runtime.InteropServices;

// Default capture and render endpoints. All access is on the bar's UI thread.
internal sealed partial class BarAudio : IDisposable
{
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices {
        void EnumAudioEndpoints(int flow,int mask,out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow,int role,out Device device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid id,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object result);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint {
        void Register(IntPtr callback);
        void Unregister(IntPtr callback);
        void Channels(out uint n);
        void SetDb(float db,IntPtr context);
        void SetLevel(float level,IntPtr context);
        void GetDb(out float db);
        void GetLevel(out float value);
        void SetChannel(uint n,float v,IntPtr c);
        void SetChannelLevel(uint n,float v,IntPtr c);
        void GetChannel(uint n,out float v);
        void GetChannelLevel(uint n,out float v);
        void Mute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);
        void Muted([MarshalAs(UnmanagedType.Bool)]out bool mute);
    }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Meter { void GetPeakValue(out float value); }

    Endpoint speaker,mic;
    Meter meter;
    static void Drop(object o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
    static T Open<T>(bool capture) where T:class
    {
        Devices dev=null; Device ep=null;
        try {
            dev=(Devices)new Enumerator();
            dev.GetDefaultAudioEndpoint(capture?1:0,1,out ep);
            object result; Guid id=typeof(T).GUID;
            ep.Activate(ref id,23,IntPtr.Zero,out result);
            return (T)result;
        } finally { Drop(ep);Drop(dev); }
    }
    public void Dispose()
    {
        Drop(speaker);Drop(mic);Drop(meter);
        speaker=mic=null;meter=null;
    }
    public int Read(bool capture,out bool muted)
    {
        muted=false;
        try {
            var e=capture?(mic??(mic=Open<Endpoint>(true))):(speaker??(speaker=Open<Endpoint>(false)));
            float v;e.GetLevel(out v); e.Muted(out muted);
            return (int)Math.Round(v*100);
        } catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);return -1;}
    }
    public float Peak()
    {
        try {
            if(meter==null)meter=Open<Meter>(false);
            float n;meter.GetPeakValue(out n);return Math.Max(0,Math.Min(1,n));
        } catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);return 0;}
    }
    public static string Change(bool capture,int? volume)
    {
        var e=Open<Endpoint>(capture);
        try {
            if(volume.HasValue) {
                e.SetLevel(Math.Max(0,Math.Min(100,volume.Value))/100f,IntPtr.Zero);
                if(!capture && volume.Value>0)e.Mute(false,IntPtr.Zero);
                return (capture?"Microphone":"Volume")+" · "+volume.Value+"%";
            }
            bool mute;e.Muted(out mute);e.Mute(!mute,IntPtr.Zero);
            return (capture?"Microphone":"Speakers")+(mute?" · On":" · Muted");
        } finally {Drop(e);}
    }
}
