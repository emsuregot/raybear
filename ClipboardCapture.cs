using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;

partial class Launcher
{
    Timer clipboardRetry;
    int clipboardAttempts;
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    uint clipboardSequence;
    void QueueClipboard()
    {
        if (clipboardRetry == null) {
            clipboardRetry = new Timer { Interval = 100 };
            clipboardRetry.Tick += delegate {
                if (!opt.History || aiSettings != null || clipboardSequence != GetClipboardSequenceNumber()) { clipboardRetry.Stop(); return; }
                if (CaptureClipboard() || --clipboardAttempts <= 0) clipboardRetry.Stop();
            };
        }
        clipboardSequence = GetClipboardSequenceNumber();
        clipboardAttempts = 8;
        clipboardRetry.Stop(); clipboardRetry.Start();
    }
    static byte[] ClipBytes(object value)
    {
        var bytes = value as byte[];
        if (bytes != null) return bytes.Length <= 24*1024*1024 ? bytes : null;
        var stream = value as Stream;
        if (stream == null || !stream.CanSeek || stream.Length > 24*1024*1024) return null;
        long pos = stream.Position;
        try { stream.Position = 0; using (var copy = new MemoryStream()) { stream.CopyTo(copy); return copy.ToArray(); } }
        finally { stream.Position = pos; }
    }
    static bool PrivateClipboard(IDataObject obj)
    {
        foreach (string format in obj.GetFormats(false)) {
            if (format.IndexOf("Password", StringComparison.OrdinalIgnoreCase) >= 0 || format.IndexOf("KeePass", StringComparison.OrdinalIgnoreCase) >= 0 || format == "ExcludeClipboardContentFromMonitorProcessing") return true;
            if (format == "CanIncludeInClipboardHistory" || format == "CanUploadToCloudClipboard") {
                object value = obj.GetData(format, false);
                if (value is int && (int)value != 0) continue;
                if (value is uint && (uint)value != 0) continue;
                byte[] b = ClipBytes(value);
                if (b != null && b.Length >= 4 && BitConverter.ToUInt32(b,0) != 0) continue;
                return true;
            }
        }
        return false;
    }
    bool CaptureClipboard()
    {
        try {
            var obj = Clipboard.GetDataObject();
            if (obj == null) return false;
            if (PrivateClipboard(obj)) return true;
            if (opt.Images) {
                foreach (string format in new[] { "PNG", "image/png", DataFormats.Bitmap, "DeviceIndependentBitmap", "Format17" }) {
                    if (!obj.GetDataPresent(format, true)) continue;
                    try {
                        object value = obj.GetData(format, true);
                        var image = value as Image;
                        ClipItem item = null;
                        if (image != null) { using (var clone = new Bitmap(image)) item = ClipItem.FromImage(clone); }
                        else {
                            byte[] b = ClipBytes(value);
                            if (b != null && (format == "DeviceIndependentBitmap" || format == "Format17")) b = DibToBmp(b);
                            if (b != null) using (var ms = new MemoryStream(b)) using (var decoded = Image.FromStream(ms)) item = ClipItem.FromImage(decoded);
                        }
                        if (item != null) { AddClip(item); return true; }
                    } catch (Exception ex) { Debug.WriteLine("Clipboard " + format + ": " + ex.GetType().Name); }
                }
                if (Clipboard.ContainsImage()) using (var image = Clipboard.GetImage()) {
                    if (image != null) { var item = ClipItem.FromImage(image); if (item != null) { AddClip(item); return true; } }
                }
            }
            var text = obj.GetData(DataFormats.UnicodeText) as string;
            if (!String.IsNullOrWhiteSpace(text) && text.Length <= 10000) { AddClip(new ClipItem { Text = text }); return true; }
            return !opt.Images;
        } catch (Exception ex) { Debug.WriteLine(ex.GetType().Name); return false; }
    }
    static byte[] DibToBmp(byte[] dib)
    {
        if (dib.Length < 40) return null;
        int header = BitConverter.ToInt32(dib,0), bits = BitConverter.ToUInt16(dib,14), compression = BitConverter.ToInt32(dib,16);
        if (header < 40 || header > dib.Length || (bits != 24 && bits != 32) || (compression != 0 && compression != 3)) return null;
        int offset = header + (header == 40 && compression == 3 ? 12 : 0);
        if (offset >= dib.Length) return null;
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) {
            w.Write((ushort)0x4d42); w.Write(dib.Length+14); w.Write(0); w.Write(offset+14); w.Write(dib); w.Flush(); return ms.ToArray();
        }
    }
}
