using System;
using System.IO;
using System.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class Release
{
    public string version {get;set;} public string hash {get;set;} public string signature {get;set;}
    public static bool Configured {get{return ReleaseInfo.PublicKey.Length>0 && Regex.IsMatch(ReleaseInfo.Repository,@"\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z");}}
    public static string Digest(byte[] data){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
    }
    internal byte[] Payload(string repo){
        return Encoding.UTF8.GetBytes("raybear|"+repo+"|"+version+"|"+hash);
    }
    internal bool Newer(string repository,string publicKey,string installed){
        Version v;
        if(!Regex.IsMatch(version??"",@"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z")||!Version.TryParse(version,out v)||
           !Regex.IsMatch(hash??"",@"\A[a-f0-9]{64}\z"))throw new InvalidDataException("Invalid update information.");
        using(var rsa=new RSACryptoServiceProvider()){
            rsa.PersistKeyInCsp=false;
            rsa.FromXmlString(publicKey);
            if(rsa.KeySize<2048 || !rsa.VerifyData(Payload(repository),"SHA256",Convert.FromBase64String(signature??"")))
                throw new InvalidDataException("Publisher signature rejected.");
        }
        return v>new Version(installed);
    }
    internal static Release Verify(string data){
        var r=new JavaScriptSerializer().Deserialize<Release>(data);
        if(r==null)throw new InvalidDataException("Empty update information.");
        return r.Newer(ReleaseInfo.Repository,ReleaseInfo.PublicKey,ReleaseInfo.Version)?r:null;
    }
    internal static byte[] Fetch(string path,int cap){
        var url=new Uri("https://github.com/"+ReleaseInfo.Repository+"/releases/"+path);
        for(int redirects=0;redirects<5;redirects++){
            if(url.Scheme!="https" || (url.Host!="github.com" && !url.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Unexpected release host.");
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.UserAgent="Raybear/"+ReleaseInfo.Version;req.AllowAutoRedirect=false;
            req.Timeout=20000;req.ReadWriteTimeout=30000;
            using(var resp=(HttpWebResponse)req.GetResponse()){
                if((int)resp.StatusCode>=300 && (int)resp.StatusCode<400){url=new Uri(url,resp.Headers["Location"]);continue;}
                if(resp.StatusCode!=HttpStatusCode.OK||resp.ContentLength>cap)throw new InvalidDataException("Unexpected download.");
                using(var input=resp.GetResponseStream())using(var output=new MemoryStream()){
                    byte[] buffer=new byte[32768];int n;
                    while((n=input.Read(buffer,0,buffer.Length))>0){
                        if(output.Length+n>cap)throw new InvalidDataException("Download too large.");
                        output.Write(buffer,0,n);
                    }
                    return output.ToArray();
                }
            }
        }
        throw new InvalidDataException("Too many redirects.");
    }
}
