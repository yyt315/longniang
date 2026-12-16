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
    internal enum Mood { Calm, Happy, Shy, Wow, Grumpy, Tears, Sleep, Wink, Squint, Yawn }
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
        static readonly string[] HdDigests={
            "a53a70bbcf2bcaf720297ab271ddda269d920d22c6bd0556785bdc0902c576ec",
            "4f7afd24d8ae78953c526547573d5a4338ce5edcbf6597d1cd088d9d0528d0c6",
            "e6717848f42f2434a03ca13565dc8fbc7f2909232fb90b33452578113557260f",
            "25aa5742a600972737fb481fec266eeeac9a2c65c18d08a2ecb5144ee8f8a2ee",
            "6e17ccea1d44ea93d75fef10e255ab4ae1f0392e84091f5aa1a7fb1e454d3b50",
            "4b0f5c557219b795eeed21c47335e809307d48f862dd156f9763b2ffab31a922",
            "f27b9c15ee95272402eddb63e90d4c6a0b6b4d4cb9609f8c774d21a72f4a5a22"};
        static Assembly host;
        static byte[][] imported;
        static readonly Dictionary<int,BitmapSource> images=new Dictionary<int,BitmapSource>();
        internal static bool Muted=true;
        internal static bool Present {get{return Embedded || imported!=null;}}
        internal static bool Embedded {get;private set;}
        internal static bool Hd {get;private set;}
        static Stream Resource(int index,bool hd){
            return host.GetManifestResourceStream("Bailu."+(hd?"hd.":"original.")+Names[index]+".png");
        }
        static bool KnownSkinOnly(string file){
            // Never remove a user archive with other data, or a link to another location.
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
            using(var zip=ZipFile.OpenRead(file))if(zip.Entries.Count!=Names.Length)return false;
            ReadZip(file);return true;
        }
        internal static bool Load(){
            if(Present)return true;
            if(host==null)host=Assembly.GetEntryAssembly();
            using(var probe=Resource(0,false))Embedded=probe!=null;
            if(Embedded){
                using(var probe=Resource(0,true))Hd=probe!=null;
                for(int i=0;i<Names.Length;i++){
                    using(var data=Resource(i,false))Verify(Read(data,440000),i);
                    if(Hd)using(var pic=Resource(i,true))using(var sha=SHA256.Create()){
                        if(!BitConverter.ToString(sha.ComputeHash(pic)).Replace("-","").Equals(HdDigests[i],StringComparison.OrdinalIgnoreCase))throw new Notice("内置高清立绘校验失败。");
                    }
                }
                Get(Mood.Calm);
                try{if(File.Exists(Cached) && KnownSkinOnly(Cached))File.Delete(Cached);}catch{/* A locked or custom archive is left intact. */}
                return true;
            }
            imported=CommunityArt.Read(Looks.DragonId);if(imported!=null)return true;
            // Continue to recognize pre-1.2 archives, without writing loose art.
            try{if(File.Exists(Cached)){Use(ReadZip(Cached));return true;}}catch{}
            return false;
        }
#if TEST_BUILD
        internal static void InspectHost(string file){host=Assembly.ReflectionOnlyLoadFrom(file);}
#endif
        // Decode directly to a small set of physical-pixel tiers. Avoid a full-resolution
        // WPF resize on every animation tick or allocations for every slider step.
        internal static BitmapSource Get(Mood mood,int want=384){
            if(!Present)return null;
            int w=!Hd?384:want<=768?768:want<=1152?1152:want<=1536?1536:2304;
            int i=(int)Expressions.SpriteMood(mood),key=w*32+(Muted?16:0)+i;
            BitmapSource hit;if(images.TryGetValue(key,out hit))return hit;
            using(var stream=Embedded?Resource(i,Hd):new MemoryStream(imported[i])){
                var pic=new BitmapImage();pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;pic.DecodePixelWidth=w;
                pic.StreamSource=stream;pic.EndInit();pic.Freeze();
                var ready=Muted?Tone(pic):pic;
                // Interpolate associated colours so invisible pixels cannot make a dark fringe.
                var premul=new FormatConvertedBitmap(ready,PixelFormats.Pbgra32,null,0);
                var data=new byte[w*ready.PixelHeight*4];premul.CopyPixels(data,w*4,0);
                hit=BitmapSource.Create(w,ready.PixelHeight,96,96,PixelFormats.Pbgra32,null,data,w*4);hit.Freeze();
            }
            long used=(long)hit.PixelWidth*hit.PixelHeight;
            foreach(var image in images.Values)used+=(long)image.PixelWidth*image.PixelHeight;
            if(used>20000000 || images.Count>=10)images.Clear();
            images[key]=hit;return hit;
        }
        static byte[] Read(Stream src,long limit){using(var dest=new MemoryStream()){
            byte[] buf=new byte[8192];int n;while((n=src.Read(buf,0,buf.Length))!=0){if(dest.Length+n>limit)throw new Notice("皮肤图片大小异常。");dest.Write(buf,0,n);}return dest.ToArray();}}
        internal static void Verify(byte[] raw,int i){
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
        internal static byte[][] Import(string file){return ReadZip(file);}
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
            ct.ThrowIfCancellationRequested();return raw;
        },ct);}
        internal static void Use(byte[][] raw){
            if(Embedded)return;
            imported=raw;images.Clear();
        }
        static BitmapSource Tone(BitmapSource src){
            var rgba=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0); int w=rgba.PixelWidth,h=rgba.PixelHeight,k=w/384;
            var pix=new byte[w*h*4];rgba.CopyPixels(pix,w*4,0);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int i=(y*w+x)*4,b=pix[i],g=pix[i+1],r=pix[i+2];
                if(pix[i+3]<3 || b<130 || b-g<7 || r-g<1)continue;
                // The eyes stay violet; wing, tail and fabric are moved toward silver white.
                if(x>=110*k && x<=265*k && y>=174*k && y<=224*k)continue;
                double f=.48*Math.Min(1,(b-g)/20.0)*Math.Min(1,(b-130)/42.0);
                pix[i]=(byte)Math.Min(255,b+4*f);pix[i+1]=(byte)Math.Min(255,g+(b-g)*f+11*f);pix[i+2]=(byte)Math.Min(255,r+(b-r)*f+4*f);
            }
            var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pix,w*4);result.Freeze();return result;
        }
    }
}
