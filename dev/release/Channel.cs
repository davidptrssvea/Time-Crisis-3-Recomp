using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Cryptography;

internal sealed class TC3Channel {
    internal const string Package="Time-Crisis-3-Windows-Setup.exe";
    internal const string Repo="https://github.com/davidptrssvea/Time-Crisis-3-Recomp";
    internal const string Meta="TC3-release.txt";
    internal const string Pub=TC3Public.Key;
    internal Version Version;
    internal string Digest;
    static readonly HttpClient Client=NewClient();
    static HttpClient NewClient(){
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        var c=new HttpClient{Timeout=TimeSpan.FromMinutes(6)};
        c.DefaultRequestHeaders.UserAgent.ParseAdd("TC3-Windows/1.0");return c;
    }
    internal static TC3Channel Parse(string data){
        var a=data.Trim().Split('|');
        if(a.Length!=4||a[0]!="tc3-setup-1"||!System.Text.RegularExpressions.Regex.IsMatch(a[1],@"\A\d+\.\d+\.\d+\z")||
           !System.Text.RegularExpressions.Regex.IsMatch(a[2],@"\A[0-9a-f]{64}\z"))throw new InvalidDataException("Invalid update record.");
        using(var key=new RSACryptoServiceProvider()){
            key.PersistKeyInCsp=false;
            key.FromXmlString(Pub);
            if(!key.VerifyData(Encoding.ASCII.GetBytes(String.Join("|",a.Take(3))),"SHA256",Convert.FromBase64String(a[3])))
                throw new InvalidDataException("Untrusted update record.");
        }
        return new TC3Channel{Version=new Version(a[1]),Digest=a[2]};
    }
    internal void Verify(string file){
        using(var sha=SHA256.Create())using(var stream=File.OpenRead(file))
            if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=Digest)
                throw new InvalidDataException("Setup checksum failed.");
    }
    internal static async Task<TC3Channel> Latest(){
        using(var cancel=new System.Threading.CancellationTokenSource(10000))
        using(var r=await Client.GetAsync(Repo+"/releases/latest/download/"+Meta,HttpCompletionOption.ResponseHeadersRead,cancel.Token).ConfigureAwait(false)){
            if(!r.IsSuccessStatusCode)throw new IOException("No published TC3 release is available. You can use a local release folder.");
            await r.Content.LoadIntoBufferAsync(4096).ConfigureAwait(false);
            return Parse(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
        }
    }
    internal async Task<string> Download(string dir){
        string path=Path.Combine(dir,Package);
        using(var r=await Client.GetAsync(Repo+"/releases/download/v"+Version+"/"+Package,HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)){
            r.EnsureSuccessStatusCode();
            using(var src=await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using(var dst=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var buf=new byte[131072];int n;
                while((n=await src.ReadAsync(buf,0,buf.Length).ConfigureAwait(false))>0){
                    if(dst.Length+n>400*1024*1024)throw new IOException("Unexpected setup size.");
                    await dst.WriteAsync(buf,0,n).ConfigureAwait(false);
                }
            }
        }
        Verify(path);
        return path;
    }
}
