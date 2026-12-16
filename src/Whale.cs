using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bailu {
    // Project 2 art stays in the personal resource host. The public build contains no pixels
    // from it: it can load a pinned set from upstream at the user's request.
    internal static partial class Whale {
        static readonly string[] Names={"pet_stand","pet_face_happy","pet_face_shy","pet_face_surprised","pet_face_angry","pet_face_sad","pet_face_confused"};
        static readonly byte[] Png={137,80,78,71,13,10,26,10};
        const string Art="https://raw.githubusercontent.com/3108944309zpc-ctrl/baifanyu-xiaolongnv/"+Skin.Revision+"/app/src/main/assets/skins/";
        static Assembly host;
        static bool looked;
        sealed class Outfit {
            internal readonly string Folder;
            internal readonly int Width,HiWidth;
            internal readonly double LeftLeg,RightLeg,FaceX,LegY;
            internal readonly Geometry Hem,Left,Right,Upper;
            internal readonly string[] Hash,HiHash;
            internal bool Embedded,HD;
            internal byte[][] Temporary;
            internal bool Ready {get{return Embedded || Temporary!=null;}}
            internal Outfit(string folder,int width,int hdWidth,double lx,double rx,double face,double y,string hem,string left,string right,string upper,string[] hash,string[] hd){
                Folder=folder;Width=width;HiWidth=hdWidth;LeftLeg=lx;RightLeg=rx;FaceX=face;LegY=y;
                Hem=PathShape(hem);Left=PathShape(left);Right=PathShape(right);Upper=PathShape(upper);Hash=hash;HiHash=hd;
            }
        }
        static readonly Outfit Maid=new Outfit("maid",943,2263,322,488,409,1054,
            "M0 0 H943 V1200 H548 V1031 Q489 1053 437 1053 Q406 1062 377 1054 Q320 1055 268 1041 H0Z",
            "M268 1036 L379 1041 L395 1200 H262Z","M428 1043 L545 1025 L546 1200 H414Z",
            "M0 0 H943 V734 H0Z",MaidHash(),MaidHD());
        static readonly Outfit Basin=new Outfit("basin",992,2381,426,573,499,1083,
            "M0 0 H992 V1200 H647 V1069 Q594 1087 544 1084 Q504 1090 481 1081 Q444 1092 365 1081 L345 1073 H0Z",
            "M360 1073 L488 1074 L489 1200 H367Z","M511 1073 L644 1066 L641 1200 H508Z",
            "M0 0 H992 V725 H0Z",BasinHash(),BasinHD());
        static Outfit ById(string id){return id==Looks.BasinId?Basin:Maid;}
        static Stream Resource(Outfit outfit,int i,bool hd){return host.GetManifestResourceStream("Bailu.whale."+outfit.Folder+(hd?".hd.":".original.")+Names[i]+".png");}
        static byte[] Read(Stream from,int cap){
            if(from==null)throw new Notice("程序里的鲸鱼娘立绘缺失。");
            using(var dest=new MemoryStream()){
                var buf=new byte[65536];int n;
                while((n=from.Read(buf,0,buf.Length))!=0){if(dest.Length+n>cap)throw new Notice("鲸鱼娘图片大小异常。");dest.Write(buf,0,n);}
                return dest.ToArray();
            }
        }
        static int Dimension(byte[] b,int p){return (b[p]<<24)|(b[p+1]<<16)|(b[p+2]<<8)|b[p+3];}
        static void Validate(Outfit o,byte[] blob,int i,bool hd){
            if(blob.Length<24 || Dimension(blob,16)!=(hd?o.HiWidth:o.Width) || Dimension(blob,20)!=(hd?2880:1200))throw new Notice("鲸鱼娘立绘尺寸不符。");
            for(int j=0;j<Png.Length;j++)if(blob[j]!=Png[j])throw new Notice("鲸鱼娘立绘不是 PNG。");
            using(var sha=SHA256.Create())if(!BitConverter.ToString(sha.ComputeHash(blob)).Replace("-","").Equals((hd?o.HiHash:o.Hash)[i],StringComparison.OrdinalIgnoreCase))
                throw new Notice("鲸鱼娘立绘与校验值不一致。请检查安装包或重新载入。");
        }
        internal static void VerifyMaid(byte[] bytes,int index){Validate(Maid,bytes,index,false);}
        internal static void Load(){
            if(looked)return;
            if(host==null)host=Assembly.GetEntryAssembly();
            foreach(var o in new[]{Maid,Basin}){
                using(var p=Resource(o,0,false))if(p==null)continue;
                bool hd;using(var p=Resource(o,0,true))hd=p!=null;
                for(int i=0;i<Names.Length;i++){
                    using(var pic=Resource(o,i,false))Validate(o,Read(pic,2400000),i,false);
                    if(hd)using(var pic=Resource(o,i,true))Validate(o,Read(pic,10000000),i,true);
                }
                o.HD=hd;o.Embedded=true;
            }
            if(!Maid.Embedded)Maid.Temporary=CommunityArt.Read(Looks.MaidId);
            looked=true;
        }
#if TEST_BUILD
        internal static void InspectHost(string file){host=Assembly.ReflectionOnlyLoadFrom(file);}
#endif
        internal static bool Has(string id){return ById(id).Ready;}
        internal static bool HasHD(string id){return ById(id).HD;}
        internal static string SizeDescription(string id){var o=ById(id);return (o.HD?o.HiWidth:o.Width)+" × "+(o.HD?2880:1200);}
        internal static Task<byte[][]> Download(string id,CancellationToken ct){return Task.Run(()=>{
            var o=ById(id);var raw=new byte[Names.Length][];
            for(int i=0;i<raw.Length;i++){
                ct.ThrowIfCancellationRequested();var r=(HttpWebRequest)WebRequest.Create(Art+o.Folder+"/"+Names[i]+".png");
                r.AllowAutoRedirect=false;r.Timeout=12000;r.ReadWriteTimeout=12000;r.UserAgent="BailuPet/"+Store.Release;
                using(ct.Register(()=>r.Abort()))using(var result=(HttpWebResponse)r.GetResponse()){
                    if(result.StatusCode!=HttpStatusCode.OK)throw new Notice("无法载入原版立绘。");
                    using(var input=result.GetResponseStream())raw[i]=Read(input,2400000);
                }
                Validate(o,raw[i],i,false);
            }
            ct.ThrowIfCancellationRequested();return raw;
        },ct);}
        internal static void Use(string id,byte[][] raw){var o=ById(id);if(!o.Embedded){o.Temporary=raw;Cache.Clear();}}
        static readonly Dictionary<int,BitmapSource> Cache=new Dictionary<int,BitmapSource>();
        internal static BitmapSource Get(string id,Mood m,int pixels){
            var o=ById(id);if(!o.Ready)return null;
            int i=(int)Expressions.SpriteMood(m),max=o.HD?o.HiWidth:o.Width,w=Math.Min(max,pixels<=768?768:pixels<=1152?1152:pixels<=1536?1536:max);
            int key=w*32+i+(o==Maid?0:8);BitmapSource hit;
            if(Cache.TryGetValue(key,out hit))return hit;
            using(var s=o.Embedded?Resource(o,i,o.HD):new MemoryStream(o.Temporary[i],false)){
                // WIC caches the chosen decode tier; the final render always samples premultiplied alpha.
                var b=new BitmapImage();b.BeginInit();b.DecodePixelWidth=w;b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=s;b.EndInit();
                var pixels32=new FormatConvertedBitmap(b,PixelFormats.Pbgra32,null,0);
                var data=new byte[w*b.PixelHeight*4];pixels32.CopyPixels(data,w*4,0);
                hit=BitmapSource.Create(w,b.PixelHeight,96,96,PixelFormats.Pbgra32,null,data,w*4);hit.Freeze();
            }
            long count=(long)hit.PixelWidth*hit.PixelHeight;
            foreach(var b in Cache.Values)count+=(long)b.PixelWidth*b.PixelHeight;
            if(count>20000000 || Cache.Count>=12)Cache.Clear();
            Cache[key]=hit;return hit;
        }
        static Geometry PathShape(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        static Brush ColorBrush(string s){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+s));b.Freeze();return b;}
        static readonly Brush Navy=ColorBrush("263458"), White=ColorBrush("F6F3FA"), Peach=ColorBrush("FFE6DC"), Shade=ColorBrush("26344566");
        static readonly Pen Ink=new Pen(Navy,1.25){LineJoin=PenLineJoin.Round};
        static readonly Geometry Sleeve=PathShape("M66 257 Q76 244 94 255 L109 270 Q106 277 98 279 L72 279 Q58 274 66 257Z"),
            Cuff=PathShape("M86 257 Q94 250 102 257 L115 273 L110 279 L91 278 Q83 270 86 257Z"),
            Hand=PathShape("M101 264 Q111 259 116 270 Q122 276 116 279 L103 279 Q96 273 101 264Z");
        static void DrawHands(DrawingContext c){
            for(int side=0;side<=1;side++){
                if(side==1)c.PushTransform(new ScaleTransform(-1,1,128,0));
                c.DrawGeometry(Navy,Ink,Sleeve);c.DrawGeometry(White,Ink,Cuff);c.DrawGeometry(Peach,Ink,Hand);
                if(side==1)c.Pop();
            }
        }
        static void Sprite(DrawingContext c,BitmapSource art,Outfit o){c.DrawImage(art,new Rect(0,0,o.Width,1200));}
        const double StrideScale=.212;
        static void Step(DrawingContext c,BitmapSource art,Outfit o,double phase,bool far){
            var step=Gait.Foot(phase,far);
            var x=far?o.LeftLeg:o.RightLeg;double center=(o.LeftLeg+o.RightLeg)*.5,height=1200-o.LegY;
            double root=6+(center-x)*.22,heel=11+(center-x)*.62+step.X/StrideScale;
            double sx=far?.77:.86,sy=1-(step.Lift*(far?64:75)+(far?12:0))/height,shear=(heel-root)/height;
            c.PushTransform(new MatrixTransform(sx,0,shear,sy,x*(1-sx)+root-o.LegY*shear,o.LegY*(1-sy)));
            c.PushClip(far?o.Left:o.Right);Sprite(c,art,o);c.Pop();c.Pop();
        }
        internal static void Draw(DrawingContext c,string id,Mood mood,double t,bool walk,int dir,bool nap,bool drag,bool greet,bool portrait,bool lean,double phase,int pixels){
            var o=ById(id);var art=Get(id,walk?Mood.Calm:nap?Mood.Sleep:mood,pixels);
            if(art==null)return;
            if(portrait){
                double fit=245.0/o.Width;c.PushClip(new RectangleGeometry(new Rect(0,0,256,256)));
                c.PushTransform(new TranslateTransform(128-o.FaceX*fit,4));c.PushTransform(new ScaleTransform(fit,fit));
                Sprite(c,art,o);Expressions.Draw(c,mood,id);c.Pop();c.Pop();c.Pop();return;
            }
            if(lean){
                const double fit=.227;double y=280-(o==Maid?734:725)*fit;
                c.PushTransform(new TranslateTransform(128-o.FaceX*fit,y));c.PushTransform(new ScaleTransform(fit,fit));
                c.PushClip(o.Upper);c.PushTransform(new TranslateTransform(0,Math.Sin(t*1.54)*2.4));
                Sprite(c,art,o);Expressions.Draw(c,mood,id);c.Pop();c.Pop();c.Pop();c.Pop();DrawHands(c);return;
            }
            double k=nap?.158:StrideScale,s=Math.Sin(phase),bob=Math.Sin(t*(nap?1.5:2.4));
            double xAt=walk?128+(o.FaceX-o.Width/2.0)*k:128;
            if(!drag && !nap)c.DrawEllipse(Shade,null,new Point(xAt,258),34,3.1);
            c.PushTransform(new ScaleTransform(dir<0?-1:1,1,128,145));
            if(!walk)c.PushTransform(new RotateTransform(drag?Math.Sin(t*9)*7.5:nap?-8:bob*.65,128,145));
            c.PushTransform(new TranslateTransform(128-o.Width*k/2,(nap?44:7)-(greet?Math.Max(0,Math.Sin(t*8.5))*7:0)+(walk?0:bob)));
            c.PushTransform(new ScaleTransform(k,k*(1+(walk?0:bob*.008))));
            if(walk){
                Step(c,art,o,phase,true);Step(c,art,o,phase,false);
                c.PushTransform(Gait.Torso((o.LeftLeg+o.RightLeg)*.5,o.LegY,.76,.097,6+s*4,-4-8*s*s));c.PushClip(o.Hem);
                Sprite(c,StrideFace.Turn(art,id),o);c.Pop();c.Pop();
            }else {Sprite(c,art,o);if(!nap)Expressions.Draw(c,mood,id);}
            c.Pop();c.Pop();if(!walk)c.Pop();c.Pop();
            if(nap)Dragon.Sleeping(c,t);
        }
    }
}
