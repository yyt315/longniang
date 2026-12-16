using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Windows;
namespace Bailu {
    internal sealed class Package {
        internal string FilePath,Hash;
        internal Version Version;
        internal void Start(){
            if(!Updates.Valid(FilePath,Hash) || !Updates.PetMsi(FilePath,Version))throw new Notice("更新包已更改，请重新检查版本。");
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/i \""+FilePath+"\""){UseShellExecute=false});
        }
    }
    internal static class Updates {
        internal const string UpgradeCode="{964C48A0-EBDD-4EFF-8E91-5C1B9CA4E57D}";
        static readonly SemaphoreSlim Gate=new SemaphoreSlim(1,1);
        internal static readonly string DefaultRepo=ReadRepo();
        static string ReadRepo(){using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("repo.txt")))return r.ReadToEnd().Trim();}
        internal static string Repo(string input){
            var v=(input??"").Trim().TrimEnd('/');
            if(v.StartsWith("https://github.com/",StringComparison.OrdinalIgnoreCase))v=v.Substring(19);
            if(v.EndsWith(".git"))v=v.Substring(0,v.Length-4);
            if(!Regex.IsMatch(v,@"\A[a-zA-Z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_-][A-Za-z0-9_.-]{0,99}\z"))throw new Notice("请输入完整仓库，如 用户名/仓库名。GitHub 首页不能作为更新源。");
            return v;
        }
        internal static bool Valid(string file,string hash){if(!File.Exists(file))return false;
            using(var s=File.OpenRead(file))using(var sha=SHA256.Create())return hash.Equals(BitConverter.ToString(sha.ComputeHash(s)).Replace("-",""),StringComparison.OrdinalIgnoreCase);
        }
        static void Download(Uri url,string temp,long size,CancellationToken ct){
            for(int i=0;i<5;i++){
                if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo!="" || (url.Host!="github.com" && url.Host!="release-assets.githubusercontent.com" && url.Host!="objects.githubusercontent.com"))throw new Notice("下载地址不是 GitHub 官方附件地址。");
                var r=(HttpWebRequest)WebRequest.Create(url);r.AllowAutoRedirect=false;r.Timeout=18000;r.ReadWriteTimeout=18000;r.UserAgent="BailuPet/"+Store.Release;
                using(ct.Register(()=>r.Abort()))using(var response=(HttpWebResponse)r.GetResponse()){
                    if((int)response.StatusCode>=300 && (int)response.StatusCode<400){url=new Uri(url,response.Headers["Location"]);continue;}
                    if(response.StatusCode!=HttpStatusCode.OK)break;
                    using(var src=response.GetResponseStream())using(var dest=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){
                        byte[] buf=new byte[16384];int n;long total=0;
                        while((n=src.Read(buf,0,buf.Length))>0){ct.ThrowIfCancellationRequested();total+=n;if(total>size)throw new Notice("附件长度超出声明值。");dest.Write(buf,0,n);}
                        if(total!=size)throw new Notice("下载不完整。");return;
                    }
                }
            }throw new Notice("下载失败。请稍后重试。");
        }
        internal static Package ReadRelease(string metadata,string repo,CancellationToken ct){
            var json=Data.Parse(metadata);string tag=json.Str("tag_name");Version ver;
            if(!Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$") || !Version.TryParse(tag.Substring(1),out ver))throw new Notice("没有找到符合 v1.2.3 格式的稳定版。");
            if(ver<=Store.Release)return null;
            string file="Bailu-"+ver+"-x64.msi";
            foreach(object a in json.Items("assets")){
                var asset=Data.Obj(a);if(asset.Str("name")!=file)continue;
                string url="https://github.com/"+repo+"/releases/download/"+tag+"/"+file;
                if(!asset.Str("browser_download_url").Equals(url,StringComparison.OrdinalIgnoreCase))throw new Notice("Release 的附件不在指定仓库。");
                string digest=asset.Str("digest");long size=asset.Num("size");
                if(!Regex.IsMatch(digest,@"\Asha256:[a-fA-F0-9]{64}\z") || size<=0 || size>52428800)throw new Notice("缺乏有效的 GitHub SHA-256 校验值或安装包大小异常。");
                string hash=digest.Substring(7),dir=Path.Combine(Store.Root,"Updates",repo.Split('/')[0],repo.Split('/')[1]);Directory.CreateDirectory(dir);
                string target=Path.Combine(dir,file);
                if(!Valid(target,hash)){
                    string temp=target+"."+Guid.NewGuid().ToString("N")+".part";
                    try {Download(new Uri(url),temp,size,ct);if(!Valid(temp,hash))throw new Notice("校验失败，安装包已丢弃。");
                        if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                }
                if(!PetMsi(target,ver))throw new Notice("这个 MSI 不是可覆盖安装的白露桌宠更新包。请确认发布附件。");
                return new Package{Version=ver,FilePath=target,Hash=hash};
            }throw new Notice("该版本未附带 "+file+"，暂不能更新。");
        }
        [System.Runtime.InteropServices.DllImport("msi.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint MsiOpenDatabase(string file, IntPtr persistence, out uint database);
        [System.Runtime.InteropServices.DllImport("msi.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint MsiDatabaseOpenView(uint db,string sql,out uint view);
        [System.Runtime.InteropServices.DllImport("msi.dll")] static extern uint MsiViewExecute(uint view,uint rec);
        [System.Runtime.InteropServices.DllImport("msi.dll")] static extern uint MsiViewFetch(uint view,out uint rec);
        [System.Runtime.InteropServices.DllImport("msi.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint MsiRecordGetString(uint rec,uint n,System.Text.StringBuilder text,ref uint len);
        [System.Runtime.InteropServices.DllImport("msi.dll")] static extern uint MsiCloseHandle(uint x);
        static string MsiProperty(uint db,string property){uint v=0,row=0;try{
            if(MsiDatabaseOpenView(db,"SELECT `Value` FROM `Property` WHERE `Property` = '"+property+"'",out v)!=0 || MsiViewExecute(v,0)!=0 || MsiViewFetch(v,out row)!=0)return "";
            uint cap=255;var s=new System.Text.StringBuilder((int)cap+1);return MsiRecordGetString(row,1,s,ref cap)==0?s.ToString():"";
        }finally{if(row!=0)MsiCloseHandle(row);if(v!=0)MsiCloseHandle(v);}}
        internal static bool PetMsi(string file,Version ver){uint db;if(MsiOpenDatabase(file,IntPtr.Zero,out db)!=0)return false;try{
            return UpgradeCode.Equals(MsiProperty(db,"UpgradeCode"),StringComparison.OrdinalIgnoreCase) && MsiProperty(db,"ProductVersion")==ver.ToString(3);
        }finally{MsiCloseHandle(db);}}
        internal static async Task<Package> Check(string repo,CancellationToken ct){
            repo=Repo(repo); await Gate.WaitAsync(ct);
            try{
                string json;
                try{json=await Net.Http("https://api.github.com/repos/"+repo+"/releases/latest",null,null,ct);}
                catch(Notice){throw new Notice("无法读取公开正式版，请确认仓库已发布 Release，或稍后再试。");}
                return await Task.Run(()=>ReadRelease(json,repo,ct),ct);
            }finally{Gate.Release();}
        }
    }
}
