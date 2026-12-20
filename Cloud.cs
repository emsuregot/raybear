using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.ComponentModel;

public sealed class CloudProvider
{
    public readonly string Name, Model, Endpoint, Keys;
    CloudProvider(string name, string model, string endpoint, string keys)
    {
        Name = name;
        Model = model;
        Endpoint = "https://" + endpoint + "/chat/completions";
        Keys = "https://" + keys;
    }
    public static readonly CloudProvider[] All = {
        new CloudProvider("OpenAI", "gpt-4.1-mini", "api.openai.com/v1", "platform.openai.com/api-keys"),
        new CloudProvider("Gemini", "gemini-3.5-flash-lite",
                          "generativelanguage.googleapis.com/v1beta/openai", "aistudio.google.com/apikey"),
        new CloudProvider("Groq", "openai/gpt-oss-20b", "api.groq.com/openai/v1", "console.groq.com/keys"),
        new CloudProvider("OpenRouter", "openai/gpt-4.1-mini", "openrouter.ai/api/v1",
                          "openrouter.ai/settings/keys")
    };
    public static CloudProvider Get(string name)
    {
        return All.FirstOrDefault(p => p.Name == name);
    }
    public override string ToString()
    {
        return Name;
    }
}

internal static class BearKey
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Credential
    {
        public uint Flags, Type;
        public string TargetName, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint Size;
        public IntPtr Blob;
        public uint Persist, Count;
        public IntPtr Attributes;
        public string Alias, UserName;
    }
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern bool CredWriteW(ref Credential c, uint flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern bool CredReadW(string name, uint type, uint flags, out IntPtr ptr);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern bool CredDeleteW(string name, uint type, uint flags);
    [DllImport("advapi32.dll")]
    static extern void CredFree(IntPtr p);
    static string Target(CloudProvider p)
    {
        return "raybear/cloud/" + p.Name;
    }
    public static void Write(CloudProvider p, string key)
    {
        if (key.Length > 1200 || key.Length < 4 || key.Any(ch => ch < 33 || ch > 126))
            throw new ArgumentException("Check the key for spaces or missing characters.");
        var c = new Credential { TargetName = Target(p),
                                 Type = 1,
                                 Persist = 2,
                                 UserName = p.Name,
                                 Size = (uint)(key.Length * 2),
                                 Blob = Marshal.StringToCoTaskMemUni(key) };
        try
        {
            if (!CredWriteW(ref c, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            Marshal.ZeroFreeCoTaskMemUnicode(c.Blob);
        }
    }
    public static string Read(CloudProvider p)
    {
        IntPtr ptr;
        if (!CredReadW(Target(p), 1, 0, out ptr))
        {
            int err = Marshal.GetLastWin32Error();
            if (err == 1168)
                return "";
            throw new Win32Exception(err);
        }
        try
        {
            var c = (Credential)Marshal.PtrToStructure(ptr, typeof(Credential));
            return Marshal.PtrToStringUni(c.Blob, (int)c.Size / 2);
        }
        finally
        {
            CredFree(ptr);
        }
    }
    public static void Delete(CloudProvider p)
    {
        if (!CredDeleteW(Target(p), 1, 0))
        {
            int err = Marshal.GetLastWin32Error();
            if (err != 1168)
                throw new Win32Exception(err);
        }
    }
}

public static class BearCloud
{
    public class Turn
    {
        public string role, content;
        public Turn(string r, string c)
        {
            role = r;
            content = c;
        }
    }
    public class Piece
    {
        public string content { get; set; }
    }
    public class Choice
    {
        public Piece delta { get; set; }
        public Piece message { get; set; }
        public string finish_reason { get; set; }
    }
    public class Packet
    {
        public Choice[] choices { get; set; }
        public object error { get; set; }
    }
    public static readonly Dictionary<string, string> Tools = new Dictionary<string, string> {
        { "!fix", "Correct grammar and spelling. Return only the corrected text." },
        { "!rewrite", "Rewrite clearly, preserving the original meaning and tone." },
        { "!summarise", "Summarise the key points concisely." },
        { "!translate", "Translate the text into English unless a different target language is given." },
        { "!code", "Explain this code and flag potential mistakes." },
        { "!email", "Draft an email based on these notes. Include a subject line." }
    };
    public static string Command(string q)
    {
        var part = q.Split(new[] { ' ', '\t' }, 2) [0].ToLowerInvariant();
        if (part == "!summarize")
            part = "!summarise";
        return part == "!ai" || part == ":ai" || part == "!ask" || Tools.ContainsKey(part) ? part : null;
    }
    public static string Body(string model, List<Turn> turns)
    {
        return new JavaScriptSerializer().Serialize(new { model = model, messages = turns, stream = true });
    }
    public static void Parse(TextReader reader, Action<string> push, CancellationToken token)
    {
        var parser = new JavaScriptSerializer();
        string line;
        int length = 0;
        bool done = false;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            line = reader.ReadLine();
            if (line == null)
                break;
            if (line.StartsWith("data:"))
                line = line.Substring(5).Trim();
            else if (!line.StartsWith("{"))
                continue;
            if (line == "[DONE]")
            {
                done = true;
                break;
            }
            if (line.Length == 0)
                continue;
            var packet = parser.Deserialize<Packet>(line);
            if (packet == null || packet.error != null)
                throw new InvalidDataException("The provider reported an error during the reply.");
            if (packet.choices == null || packet.choices.Length == 0)
                continue;
            var choice = packet.choices[0];
            var piece = choice.delta ?? choice.message;
            if (piece != null && !string.IsNullOrEmpty(piece.content))
            {
                length += piece.content.Length;
                if (length > 120000)
                    throw new InvalidDataException("Reply limit reached. Ask for a shorter answer.");
                token.ThrowIfCancellationRequested();
                push(piece.content);
            }
            if (choice.finish_reason == "length")
                throw new InvalidDataException("The provider stopped at its output limit.");
            if (choice.finish_reason == "error")
                throw new InvalidDataException("The provider stopped the reply.");
            if (choice.finish_reason != null || choice.message != null)
                done = true;
        }
        token.ThrowIfCancellationRequested();
        if (length == 0)
            throw new InvalidDataException("No text returned. Check the model or try another prompt.");
        if (!done)
            throw new InvalidDataException("The stream ended early. The reply may be incomplete.");
    }
    public static string Failure(int code)
    {
        switch (code)
        {
        case 401:
        case 403:
            return "Key or model access denied. Check AI settings.";
        case 402:
            return "Provider requires credits. Check account billing.";
        case 429:
            return "Rate or quota limit reached. Check usage or retry later.";
        case 400:
        case 404:
            return "Check the model ID and prompt length in AI settings.";
        default:
            return code == 0 ? "Connection failed. Check your network."
                             : "Provider error (HTTP " + code + "). Try again later.";
        }
    }
    public static void Send(bool enabled, CloudProvider provider, string model, List<Turn> turns,
                            Action<string> push, CancellationToken token)
    {
        if (!enabled)
            throw new InvalidOperationException("Cloud AI is off.");
        token.ThrowIfCancellationRequested();
        if (provider == null || string.IsNullOrWhiteSpace(model))
            throw new InvalidOperationException("Choose a provider and model in AI settings.");
        var key = BearKey.Read(provider);
        if (string.IsNullOrEmpty(key))
            throw new InvalidOperationException("Save a provider key in AI settings.");
        var req = (HttpWebRequest)WebRequest.Create(provider.Endpoint);
        req.Method = "POST";
        req.ContentType = "application/json";
        req.Accept = "text/event-stream";
        req.AllowAutoRedirect = false;
        req.Timeout = 45000;
        req.ReadWriteTimeout = 60000;
        req.Headers[HttpRequestHeader.Authorization] = "Bearer " + key;
        byte[] bytes = Encoding.UTF8.GetBytes(Body(model, turns));
        req.ContentLength = bytes.Length;
        using (token.Register(req.Abort))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using (var stream = req.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                using (var response = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)response.StatusCode != 200)
                        throw new InvalidDataException(Failure((int)response.StatusCode));
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                        Parse(reader, push, token);
                }
            }
            catch (WebException ex)
            {
                using (var response = ex.Response as HttpWebResponse) throw new InvalidDataException(
                    Failure(response == null ? 0 : (int)response.StatusCode));
            }
        }
    }
}
