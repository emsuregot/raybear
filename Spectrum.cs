using System;
using System.Runtime.InteropServices;
using System.Threading;

internal sealed partial class BarAudio
{
    [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface AudioClient
    {
        void Initialize(int share,uint flags,long duration,long period,IntPtr format,IntPtr session);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        void IsFormatSupported(int share,IntPtr format,out IntPtr closest);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long normal,out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr handle);
        void GetService(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object service);
    }
    [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface AudioPackets
    {
        void GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr position,IntPtr qpc);
        void ReleaseBuffer(uint frames);
        void GetNextPacketSize(out uint frames);
    }

    // This worker exists only while the optional spectrum widget is visible.
    // Never open the microphone. Keep the sample buffer local to this worker.
    public sealed class SpectrumWorker
    {
        readonly float[] latest=new float[8];
        volatile bool stopped;
        public volatile bool Failed;
        public SpectrumWorker(){
            var thread=new Thread(Run){IsBackground=true,Name="Raybear output spectrum"};
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
        public void Stop(){stopped=true;}
        public void Copy(float[] target){
            lock(latest)for(int i=0;i<8;i++)target[i]=Math.Max(latest[i],target[i]*.72f);
        }
        void Run(){
            try{RunLoop();}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);Failed=true;}
        }
        void RunLoop()
        {
            AudioClient client=null;AudioPackets packets=null;
            IntPtr format=IntPtr.Zero;bool started=false;
            try{
                client=Open<AudioClient>(false);
                client.GetMixFormat(out format);
                int tag=(ushort)Marshal.ReadInt16(format),channels=Marshal.ReadInt16(format,2),
                    rate=Marshal.ReadInt32(format,4),stride=Marshal.ReadInt16(format,12),bits=Marshal.ReadInt16(format,14);
                if(tag==65534 && Marshal.ReadInt16(format,16)>=22)tag=Marshal.ReadInt32(format,24);
                bool floating=tag==3 && bits==32;
                if((!floating && !(tag==1 && bits==16)) || channels<1 || channels>32 ||
                    rate<8000 || rate>384000 || stride!=channels*(bits/8))throw new NotSupportedException("Unsupported mix format");
                client.Initialize(0,0x20000,1000000,0,format,IntPtr.Zero);
                Guid id=typeof(AudioPackets).GUID;
                object raw;client.GetService(ref id,out raw);packets=(AudioPackets)raw;
                var analyzer=new BandAnalyzer(rate);
                var levels=new float[8];
                var floats=new float[4096];var shorts=new short[4096];
                client.Start();started=true;
                while(!stopped){
                    Thread.Sleep(33);
                    bool audio=false;
                    for(int count=0;count<32 && !stopped;count++){
                        uint size;packets.GetNextPacketSize(out size);
                        if(size==0)break;
                        IntPtr data;uint frames,flags;
                        packets.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
                        try{
                            int length=checked((int)frames*channels);
                            if(length>rate*channels)throw new InvalidOperationException();
                            bool silence=(flags&2)!=0 || data==IntPtr.Zero;
                            if(silence){analyzer.Silence((int)frames);continue;}
                            {
                                if(floating){
                                    if(floats.Length<length)floats=new float[length];
                                    Marshal.Copy(data,floats,0,length);
                                }else{
                                    if(shorts.Length<length)shorts=new short[length];
                                    Marshal.Copy(data,shorts,0,length);
                                }
                            }
                            for(int i=0;i<length;i+=channels){
                                double value=0;
                                for(int c=0;c<channels;c++)
                                    value+=floating?floats[i+c]:shorts[i+c]/32768.0;
                                if(value!=0)audio=true;
                                analyzer.Push(value/channels);
                            }
                        }finally{packets.ReleaseBuffer(frames);}
                    }
                    if(audio)analyzer.Analyze(levels);else Array.Clear(levels,0,8);
                    lock(latest)Array.Copy(levels,latest,8);
                }
            }finally{
                if(started)try{client.Stop();}catch(COMException){}
                if(format!=IntPtr.Zero)Marshal.FreeCoTaskMem(format);
                Drop(packets);Drop(client);
            }
        }
    }
}
