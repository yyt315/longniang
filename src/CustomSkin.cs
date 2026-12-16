using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bailu {
    // User artwork is never run as code or extracted to a path supplied by an archive.
    internal sealed class CustomSkin {
        const int MiB=1024*1024, PerFile=12*MiB, MaxBytes=40*MiB;
        static readonly string[] expressions={"stand","happy","shy","surprised","angry","sad_teary","sleepy_confused","wink","squint","yawn"};
        static readonly byte[] salt=Encoding.UTF8.GetBytes("BailuPet.appearance.v1");
        static string FileName {get{return Path.Combine(Store.Root,"appearance.bin");}}
        readonly Dictionary<string,BitmapSource> frames=new Dictionary<string,BitmapSource>();
        BitmapSource[] steps;
        internal int StepCount {get{return steps.Length;}}
        internal int Expressions {get{return expressions.Count(frames.ContainsKey);}}
        internal bool HasRest {get{return frames.ContainsKey("rest");}}
        internal bool HasExpression(Mood mood){return frames.ContainsKey(expressions[(int)mood]);}
        internal BitmapSource Picture(Mood mood,bool walk,bool lean,double phase){
            if(lean && HasRest)return frames["rest"];
            if(walk && StepCount>0){double cycle=phase/(2*Math.PI);return steps[(int)((cycle-Math.Floor(cycle))*StepCount)%StepCount];}
            BitmapSource image;
            if(frames.TryGetValue(expressions[(int)mood],out image))return image;
            var fallback=Bailu.Expressions.Fallback(mood);
            return fallback!=mood && frames.TryGetValue(expressions[(int)fallback],out image)?image:frames["stand"];
        }
        static string Role(string path){
            var stem=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if(stem=="idle" || stem=="normal" || stem=="default" || stem=="站立")return "stand";
            if(stem=="sad" || stem=="cry")return "sad_teary";
            if(stem=="surprise")return "surprised";
            if(stem=="sleep" || stem=="sleepy")return "sleepy_confused";
            if(stem=="perch" || stem=="lean" || stem=="趴下")return "rest";
            if(stem=="rest" || expressions.Contains(stem))return stem;
            var match=Regex.Match(stem,@"^walk[_-]?([0-9]{1,3})$");
            if(match.Success)return "walk"+int.Parse(match.Groups[1].Value).ToString("D3");
            return null;
        }
        static Dictionary<string,byte[]> Collect(Stream input){
            var files=new Dictionary<string,byte[]>();long total=0;
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read,true)){
                if(zip.Entries.Count>80)throw new Notice("压缩包条目过多，请只放形象和动作图片。");
                var images=new List<ZipArchiveEntry>();
                foreach(var entry in zip.Entries){
                    var name=entry.FullName.Replace('\\','/');
                    if(name.StartsWith("/") || name.Contains(":") || name.Split('/').Contains(".."))throw new Notice("压缩包中有不安全的文件路径。");
                    if(name.StartsWith("__MACOSX/") || entry.Name.StartsWith("."))continue;
                    if(Regex.IsMatch(entry.Name,@"\.(png|jpe?g)$",RegexOptions.IgnoreCase))images.Add(entry);
                }
                foreach(var entry in images){
                    var role=images.Count==1?"stand":Role(entry.Name);if(role==null)continue;
                    if(files.ContainsKey(role))throw new Notice("同一种动作有重复的图片，请检查文件名。");
                    if(entry.Length<=0 || entry.Length>PerFile || (total+=entry.Length)>MaxBytes || files.Count>=24)
                        throw new Notice("每张图最多 12 MB，合计最多 40 MB、24 张。");
                    using(var s=entry.Open())using(var reader=new BinaryReader(s)){
                        var data=reader.ReadBytes((int)entry.Length);
                        if(data.Length!=entry.Length || s.ReadByte()!=-1)throw new Notice("压缩包内图片不完整。");
                        files.Add(role,data);
                    }
                }
            }
            if(!files.ContainsKey("stand"))throw new Notice("多图 ZIP 需要一张 stand.png 或 idle.png 作为默认形象。");
            return files;
        }
        static BitmapSource Decode(byte[] data,ref long budget){
            bool png=data.Length>=24 && data[0]==137 && data[1]==80 && data[2]==78 && data[3]==71;
            bool jpg=data.Length>=4 && data[0]==255 && data[1]==216 && data[2]==255;
            if(!png && !jpg)throw new Notice("只接受 PNG 或 JPG 图片。请勿仅修改文件扩展名。");
            using(var stream=new MemoryStream(data,false)){
                var options=BitmapCreateOptions.IgnoreColorProfile|BitmapCreateOptions.DelayCreation;
                BitmapDecoder decoder=png?(BitmapDecoder)new PngBitmapDecoder(stream,options,BitmapCacheOption.None):new JpegBitmapDecoder(stream,options,BitmapCacheOption.None);
                var frame=decoder.Frames[0];int w=frame.PixelWidth,h=frame.PixelHeight;
                if(w<1 || h<1 || w>8192 || h>8192 || (long)w*h>24000000 || Math.Max(w,h)>12*Math.Min(w,h))
                    throw new Notice("图片过大或比例过窄，请换用 2400 万像素以内的常规立绘。");
                double ratio=Math.Min(1,2048.0/Math.Max(w,h));
                int dw=Math.Max(1,(int)Math.Round(w*ratio)),dh=Math.Max(1,(int)Math.Round(h*ratio));
                if((budget-=(long)dw*dh)<0)throw new Notice("动作图总分辨率过大，请缩小图片或减少帧数。");
                BitmapSource bitmap=new FormatConvertedBitmap(frame,PixelFormats.Pbgra32,null,0);
                if(ratio<1)bitmap=new TransformedBitmap(bitmap,new ScaleTransform((double)dw/w,(double)dh/h));
                w=bitmap.PixelWidth;h=bitmap.PixelHeight;
                var pixels=new byte[w*h*4];bitmap.CopyPixels(pixels,w*4,0);
                bool visible=false;for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>20){visible=true;break;}
                if(!visible)throw new Notice("图像完全透明，请换一张看得见的形象。");
                var frozen=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);frozen.Freeze();return frozen;
            }
        }
        static CustomSkin Parse(Dictionary<string,byte[]> files,CancellationToken ct){
            var skin=new CustomSkin();long budget=24000000;
            foreach(var kv in files){ct.ThrowIfCancellationRequested();skin.frames.Add(kv.Key,Decode(kv.Value,ref budget));}
            skin.steps=skin.frames.Where(kv=>kv.Key.StartsWith("walk")).OrderBy(kv=>kv.Key,StringComparer.Ordinal).Select(kv=>kv.Value).ToArray();
            return skin;
        }
        static void Save(Dictionary<string,byte[]> files,CancellationToken ct){
            // Repack recognised image data only. No source paths, extra files or external image references.
            byte[] blob;
            using(var buffer=new MemoryStream()){
                using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))foreach(var kv in files){
                    ct.ThrowIfCancellationRequested();var name=kv.Key+(kv.Value[0]==137?".png":".jpg");
                    using(var dest=zip.CreateEntry(name,CompressionLevel.NoCompression).Open())dest.Write(kv.Value,0,kv.Value.Length);
                }
                blob=ProtectedData.Protect(buffer.ToArray(),salt,DataProtectionScope.CurrentUser);
            }
            Directory.CreateDirectory(Store.Root);string target=FileName,temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllBytes(temp,blob);ct.ThrowIfCancellationRequested();
                if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static CustomSkin Import(string path,CancellationToken ct){
            try{
                Dictionary<string,byte[]> files;
                using(var input=File.OpenRead(path)){
                    if(input.Length>MaxBytes)throw new Notice("形象包不能超过 40 MB。");
                    if(Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase))files=Collect(input);
                    else{
                        if(input.Length>PerFile)throw new Notice("单张图片不能超过 12 MB。");
                        using(var reader=new BinaryReader(input))files=new Dictionary<string,byte[]>{{"stand",reader.ReadBytes((int)input.Length)}};
                    }
                }
                var result=Parse(files,ct);Save(files,ct);return result;
            }catch(Notice){throw;}catch(OperationCanceledException){throw;}
            catch(Exception){throw new Notice("无法载入或保存形象，请检查图片、ZIP 文件和本机存储空间。");}
        }
        internal static CustomSkin Restore(){
            try{
                if(!File.Exists(FileName) || new FileInfo(FileName).Length>42*MiB)return null;
                byte[] plain=ProtectedData.Unprotect(File.ReadAllBytes(FileName),salt,DataProtectionScope.CurrentUser);
                using(var stream=new MemoryStream(plain,false))return Parse(Collect(stream),CancellationToken.None);
            }catch{return null;}
        }
        internal static void Reset(){if(File.Exists(FileName))File.Delete(FileName);}
    }
}
