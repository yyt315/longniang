using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Net;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bailu {
    internal enum Mood { Calm, Happy, Shy, Wow, Grumpy, Tears, Sleep }
    internal static class Skin {
        internal const string Revision="6101706b979b509b9df4d1bdaaade6ae0538cdb6";
        internal const string ArtUrl="https://raw.githubusercontent.com/3108944309zpc-ctrl/baifanyu-xiaolongnv/"+Revision+"/app/src/main/assets/characters/gpt_dragon_girl/";
        internal const string LicenseUrl="https://github.com/3108944309zpc-ctrl/baifanyu-xiaolongnv/blob/"+Revision+"/LICENSE";
        static readonly string[] Names={"stand","happy","shy","surprised","angry","sad_teary","sleepy_confused"};
        static readonly string[] Digests={
            "738fc9f46bc3f8c6a1361302aff98199dc518d22cb1c1d6a6708d5246ad5fa29",
            "7b4750c87ab081c694773ac48bf470d2d1c465c620a4a24606333f0acaca8fed",
            "14fb6568fc48bb521eea7d2b97fb2d769563a90ab5bd96ad52ba81fc319cf5a8",
            "a905624d1b99ae377d8b11cbd526bbff676ac29956884954b74069478b6b9a16",
            "47352e9a89c248f9f3fc8feff708237169a00859ee109eed4c22212027d2b557",
            "0b1f2988b5664545bca2e43656908b362b81b87ed4f63112807078412e20ff0d",
            "58cda3dd5ce4a8b3f96701ba1c8de50d20b0b94692a58f91f68da7110933d357"};
        static string Cached {get{return Path.Combine(Store.Root,"reference-skin.zip");}}
        static readonly byte[] PngHeader={137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82,0,0,1,128,0,0,1,224};
        static BitmapSource[] Original,Soft;
        internal static bool Muted=true;
        internal static bool Present {get{return Original!=null;}}
        internal static BitmapSource Get(Mood m){return !Present?null:(Muted?Soft:Original)[(int)m];}
        internal static bool Load(){
            foreach(string f in new[]{Cached,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"reference-skin.zip")}){
                try{if(File.Exists(f)){var data=ReadZip(f);Use(data);if(f!=Cached){try{Save(data);}catch{}}return true;}}catch{ /* Optional art; the offline desktop pet still works. */ }
            }return false;
        }
        static byte[] Read(Stream src,long limit){using(var dest=new MemoryStream()){
            byte[] buf=new byte[8192];int n;while((n=src.Read(buf,0,buf.Length))!=0){if(dest.Length+n>limit)throw new Notice("皮肤图片大小异常。");dest.Write(buf,0,n);}return dest.ToArray();}}
        static void Verify(byte[] raw,int i){
            if(raw.Length<PngHeader.Length)throw new Notice("皮肤文件不完整。");
            for(int j=0;j<PngHeader.Length;j++)if(raw[j]!=PngHeader[j])throw new Notice("皮肤尺寸或格式不匹配。");
            using(var sha=SHA256.Create())if(!BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","").Equals(Digests[i],StringComparison.OrdinalIgnoreCase))throw new Notice("立绘与参考版本不一致。请用配套原版皮肤包，或选择从原项目下载。");
        }
        static byte[][] ReadZip(string file){
            var raw=new byte[Names.Length][];
            using(var input=File.OpenRead(file)){
                if(input.Length>5000000)throw new Notice("皮肤 ZIP 大于 5 MB。");
                using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){
                    for(int i=0;i<Names.Length;i++){
                        var ent=zip.GetEntry(Names[i]+".png");if(ent==null)throw new Notice("缺少 "+Names[i]+".png。请选择配套 reference-skin.zip。");
                        using(var pic=ent.Open())raw[i]=Read(pic,440000);
                        Verify(raw[i],i);
                    }
                }
            }return raw;
        }
        static void Save(byte[][] raw){
            Directory.CreateDirectory(Store.Root);string temp=Cached+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create))for(int i=0;i<Names.Length;i++){
                    var e=zip.CreateEntry(Names[i]+".png",CompressionLevel.Fastest);using(var data=e.Open())data.Write(raw[i],0,raw[i].Length);
                }
                if(File.Exists(Cached))File.Replace(temp,Cached,null);else File.Move(temp,Cached);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static byte[][] Import(string file){var raw=ReadZip(file);Save(raw);return raw;}
        internal static Task<byte[][]> Download(CancellationToken ct){return Task.Run(()=>{
            byte[][] raw=new byte[Names.Length][];
            for(int i=0;i<raw.Length;i++){
                ct.ThrowIfCancellationRequested();
                var req=(HttpWebRequest)WebRequest.Create(ArtUrl+Names[i]+".png");req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=15000;req.UserAgent="BailuPet/"+Store.Release;
                using(ct.Register(()=>req.Abort()))using(var resp=(HttpWebResponse)req.GetResponse()){
                    if(resp.StatusCode!=HttpStatusCode.OK)throw new Notice("下载未完成。可以导入离线原版皮肤包。");
                    using(var s=resp.GetResponseStream())raw[i]=Read(s,440000);
                }
                Verify(raw[i],i);
            }
            ct.ThrowIfCancellationRequested();Save(raw);return raw;
        },ct);}
        internal static void Use(byte[][] raw){
            var original=new BitmapSource[7];var soft=new BitmapSource[7];
            for(int i=0;i<raw.Length;i++){
                using(var src=new MemoryStream(raw[i])) original[i]=BitmapFrame.Create(src,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                original[i].Freeze();soft[i]=Tone(original[i]);
            } Original=original; Soft=soft;
        }
        static BitmapSource Tone(BitmapSource src){
            var rgba=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0); int w=rgba.PixelWidth,h=rgba.PixelHeight;
            var pix=new byte[w*h*4];rgba.CopyPixels(pix,w*4,0);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int i=(y*w+x)*4,b=pix[i],g=pix[i+1],r=pix[i+2];
                if(pix[i+3]<3 || b<130 || b-g<7 || r-g<1)continue;
                // The eyes stay violet; wing, tail and fabric are moved toward silver white.
                if(x>=110 && x<=265 && y>=174 && y<=224)continue;
                double f=.48*Math.Min(1,(b-g)/20.0)*Math.Min(1,(b-130)/42.0);
                pix[i]=(byte)Math.Min(255,b+4*f);pix[i+1]=(byte)Math.Min(255,g+(b-g)*f+11*f);pix[i+2]=(byte)Math.Min(255,r+(b-r)*f+4*f);
            }
            var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pix,w*4);result.Freeze();return result;
        }
    }
}
