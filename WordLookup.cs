using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class WordLookup
{
    public class Record {
        public string word, phonetic;
        public Sound[] phonetics;
        public Meaning[] meanings;
        public License license;
    }
    public class License { public string name; }
    public class Sound { public string text; }
    public class Meaning { public string partOfSpeech; public Sense[] definitions; }
    public class Sense {
        public string definition, example;
        public string Word, Speech, IPA, Credit;
    }
    public static string Term(string q) {
        if (!q.StartsWith(":dict",StringComparison.OrdinalIgnoreCase) ||
            (q.Length>5 && !Char.IsWhiteSpace(q[5]))) return null;
        return q.Substring(5).Trim();
    }
    public static List<Sense> Parse(string body) {
        var results=new List<Sense>();
        var records=new JavaScriptSerializer().Deserialize<Record[]>(body);
        foreach(var r in records ?? new Record[0]) {
            if(r==null || r.meanings==null)continue;
            string ipa=r.phonetic;
            if(String.IsNullOrWhiteSpace(ipa) && r.phonetics!=null)
                ipa=r.phonetics.Where(x=>x!=null).Select(x=>x.text).FirstOrDefault(x=>!String.IsNullOrWhiteSpace(x));
            foreach(var m in r.meanings) {
                if(m==null || m.definitions==null)continue;
                foreach(var s in m.definitions) {
                    if(s==null || String.IsNullOrWhiteSpace(s.definition))continue;
                    s.Word=r.word;s.Speech=m.partOfSpeech;s.IPA=ipa;
                    s.Credit=r.license==null?"":r.license.name;
                    results.Add(s);
                }
            }
        }
        return results;
    }
    public static List<Sense> Fetch(string word,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        var req=(HttpWebRequest)WebRequest.Create("https://api.dictionaryapi.dev/api/v2/entries/en/"+Uri.EscapeDataString(word.ToLowerInvariant()));
        req.Timeout=7000;req.ReadWriteTimeout=7000;req.UserAgent="Raybear/1.0 (English dictionary)";
        using(token.Register(req.Abort)) {
            try {
                using(var response=req.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
                    var buffer=new char[4096];var body=new StringBuilder();int n;
                    while((n=reader.Read(buffer,0,buffer.Length))>0){
                        token.ThrowIfCancellationRequested();
                        if(body.Length+n>1000000)throw new InvalidDataException();
                        body.Append(buffer,0,n);
                    }
                    return Parse(body.ToString());
                }
            } catch(WebException ex) {
                using(var response=ex.Response as HttpWebResponse){
                    if(response!=null && response.StatusCode==HttpStatusCode.NotFound)return new List<Sense>();
                }
                throw;
            }
        }
    }
}
