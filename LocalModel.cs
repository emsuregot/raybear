using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public static class LocalModel
{
    public const string Name = "qwen2.5:0.5b";
    public const string Base = "http://127.0.0.1:11434/api/";
    public class Chunk
    {
        public BearCloud.Piece message { get; set; }
        public string error { get; set; }
        public bool done { get; set; }
        public string done_reason { get; set; }
    }
    public static bool ValidName(string name)
    {
        if(String.IsNullOrWhiteSpace(name))return false;
        name=name.Trim();
        return name.Length<=200 && !name.Contains("..") && System.Text.RegularExpressions.Regex.IsMatch(name,
            @"^(?:[a-zA-Z0-9][a-zA-Z0-9._-]*(?::[0-9]+)?/)*[a-zA-Z0-9][a-zA-Z0-9._-]*(?::[a-zA-Z0-9_][a-zA-Z0-9._-]*)?$");
    }
    public static string Body(List<BearCloud.Turn> history, string model = Name)
    {
        if (!ValidName(model)) throw new InvalidDataException("Invalid Ollama model name.");
        var turns = new List<BearCloud.Turn>(history);
        if (turns.Count == 0 || turns.Last().content.Length > 4800)
            throw new InvalidDataException("Please send a shorter message (up to 4,800 characters).");
        while (turns.Count >= 3 && (turns.Count > 7 || turns.Sum(x => x.content.Length) > 4800))
            turns.RemoveRange(0, 2);
        return new JavaScriptSerializer().Serialize(
            new { model = model.Trim(), messages = turns, stream = true, keep_alive = 0,
                  options = new { num_ctx = 2048, num_predict = 512, num_thread = 2, temperature = 0.3 } });
    }
    public class ModelList { public List<ModelTag> models { get; set; } }
    public class ModelTag { public string name { get; set; } }
    public static string[] Installed()
    {
        var req = (HttpWebRequest)WebRequest.Create(Base + "tags");
        req.Proxy = null; req.AllowAutoRedirect = false; req.Timeout = 3000; req.ReadWriteTimeout = 3000;
        using (var response = req.GetResponse())
        using (var reader = new StreamReader(response.GetResponseStream())) {
            return ParseInstalled(reader.ReadToEnd());
        }
    }
    public static string[] ParseInstalled(string data)
    {
            var list = new JavaScriptSerializer().Deserialize<ModelList>(data);
            return list == null || list.models == null ? new string[0] : list.models.Where(x => x != null && ValidName(x.name)).Select(x => x.name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).ToArray();
    }
    public static HttpWebRequest Request(string path)
    {
        if (path != "chat" && path != "generate")
            throw new InvalidOperationException();
        var r = (HttpWebRequest)WebRequest.Create(Base + path);
        r.Proxy = null;
        r.AllowAutoRedirect = false;
        r.Method = "POST";
        r.ContentType = "application/json";
        r.Timeout = path == "chat" ? 120000 : 8000;
        r.ReadWriteTimeout = r.Timeout;
        return r;
    }
    public static void Read(TextReader reader, Action<string> push, CancellationToken token)
    {
        var json = new JavaScriptSerializer();
        bool any = false;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            string line = reader.ReadLine();
            if (line == null)
                throw new InvalidDataException("Ollama disconnected. Try a shorter message.");
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var part = json.Deserialize<Chunk>(line);
            if (part == null || !string.IsNullOrEmpty(part.error))
                throw new InvalidDataException("Ollama could not run the selected model. Check the model installation.");
            if (part.message != null && !string.IsNullOrEmpty(part.message.content))
            {
                token.ThrowIfCancellationRequested();
                push(part.message.content);
                any = true;
            }
            if (part.done)
            {
                if (!any)
                    throw new InvalidDataException("No text received from Ollama.");
                if (part.done_reason == "length")
                    push("\r\n[Output limit reached]");
                return;
            }
        }
    }
    static void Write(HttpWebRequest req, string body)
    {
        var data = Encoding.UTF8.GetBytes(body);
        req.ContentLength = data.Length;
        using (var output = req.GetRequestStream()) output.Write(data, 0, data.Length);
    }
    public static void Send(bool enabled, List<BearCloud.Turn> history, Action<string> push,
                            CancellationToken token, string model = Name)
    {
        if (!enabled)
            throw new InvalidOperationException("AI is off.");
        token.ThrowIfCancellationRequested();
        string body = Body(history, model);
        var req = Request("chat");
        try
        {
            using (token.Register(req.Abort))
            {
                token.ThrowIfCancellationRequested();
                Write(req, body);
                using (var response = (HttpWebResponse)req.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new InvalidDataException("Unexpected response from local Ollama.");
                    using (var input = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                        Read(input, push, token);
                }
            }
        }
        catch (WebException e)
        {
            using (var response = e.Response as HttpWebResponse)
            {
                if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                    throw new InvalidDataException("Model missing. Open ai:setup and download the selected model.");
                throw new InvalidDataException(
                    "Check that Ollama is running. Use ai:setup for installation.");
            }
        }
        finally
        {
            if (token.IsCancellationRequested)
                Unload(model);
        }
    }
    static void Unload(string model)
    {
        try
        {
            var request = Request("generate");
            Write(request,
                  new JavaScriptSerializer().Serialize(new { model = model, keep_alive = 0, stream = false }));
            using (var r = request.GetResponse())
            {
            }
        }
        catch (WebException e)
        {
            if (e.Response != null)
                e.Response.Close();
        }
        catch (IOException)
        {
        }
    }
}
