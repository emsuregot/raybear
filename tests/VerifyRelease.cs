using System;
using System.IO;
using System.Web.Script.Serialization;
class VerifyRelease{
    static int Main(string[] args){
        var manifest=new JavaScriptSerializer().Deserialize<Release>(File.ReadAllText(args[0]));
        if(manifest.version!=args[2] || !manifest.Newer(ReleaseInfo.Repository,ReleaseInfo.PublicKey,"0.0.0") ||
           Release.Digest(File.ReadAllBytes(args[1]))!=manifest.hash)return 1;
        Console.WriteLine("Verified release "+manifest.version);return 0;
    }
}
