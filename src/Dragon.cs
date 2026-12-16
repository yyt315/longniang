using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
namespace Bailu {
    // Default public-build art is an original, neutral little cloud pendant; the character is imported separately.
    internal static class Dragon {
        static readonly Brush Border=Paint(0xff565b79), White=Paint(0xfff9faff), Silver=Paint(0xffdce2f5), Purple=Paint(0xff8667c6), Shadow=Paint(0x31231f4b);
        static readonly Pen Ink=new Pen(Border,2.7){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        static readonly Geometry Cloud=Geometry.Parse("M67 202 C54 200 49 184 63 178 C60 160 84 149 97 161 C105 134 149 135 160 160 C178 148 203 162 197 179 C215 190 207 207 189 211 C153 225 111 220 85 216 Q76 213 67 202 Z");
        static readonly Geometry SleepCloud=Geometry.Parse("M47 238 C37 227 49 211 65 217 C68 200 94 199 105 213 C113 194 145 197 154 216 C171 194 196 207 196 220 C218 210 228 236 213 246 Q196 257 174 250 Q149 264 127 251 Q103 265 88 251 Q59 255 47 238Z");
        static DrawingImage icon;
        static SolidColorBrush Paint(uint argb){var p=new SolidColorBrush(Color.FromArgb((byte)(argb>>24),(byte)(argb>>16),(byte)(argb>>8),(byte)argb));p.Freeze();return p;}
        static void Pendant(DrawingContext c,Mood m,double t,bool portrait){
            if(portrait)c.PushTransform(new TranslateTransform(0,-89));
            c.DrawGeometry(Silver,Ink,Cloud);c.PushTransform(new TranslateTransform(0,-7));c.DrawGeometry(White,Ink,Cloud);c.Pop();
            var diamond=Geometry.Parse("M128 96 Q131 106 143 109 Q132 112 128 124 Q123 112 112 109 Q124 106 128 96Z");
            c.DrawGeometry(Purple,Ink,diamond);c.DrawLine(Ink,new Point(128,124),new Point(128,145));
            var star=new SolidColorBrush(Color.FromRgb(248,219,151));
            c.DrawGeometry(star,new Pen(Purple,1.8),Geometry.Parse("M177 117 Q179 126 189 129 Q179 132 177 142 Q174 131 165 129 Q174 127 177 117Z"));
            bool smile=m==Mood.Happy||m==Mood.Shy||m==Mood.Sleep||(t%4>.05 && t%4<.2);
            if(smile)c.DrawGeometry(null,Ink,Geometry.Parse("M103 182 Q109 187 115 182 M141 182 Q147 187 153 182"));
            else {c.DrawEllipse(Border,null,new Point(109,181),4.2,5.6);c.DrawEllipse(Border,null,new Point(147,181),4.2,5.6);}
            c.DrawGeometry(null,Ink,Geometry.Parse(m==Mood.Grumpy||m==Mood.Tears?"M121 196 Q128 188 135 196":"M121 190 Q128 198 135 190"));
            var blush=Paint(0xffedbfd0);c.DrawEllipse(blush,null,new Point(98,192),6,2.8);c.DrawEllipse(blush,null,new Point(158,192),6,2.8);
            if(portrait)c.Pop();
        }
        internal static void Draw(DrawingContext c,Mood m,double t,bool walk,int dir,bool nap,bool drag,bool greet,bool portrait=false,bool lean=false,double phase=0,int pixels=384,string look=null){
            if(look==null)look=Looks.Current;
            if(Looks.IsWhale(look) && Whale.Has(look)){Whale.Draw(c,look,m,t,walk,dir,nap,drag,greet,portrait,lean,phase,pixels);return;}
            if(look==Looks.CustomId && Looks.Custom!=null){Looks.DrawCustom(c,m,t,walk,dir,nap,drag,greet,portrait,lean,phase);return;}
            var art=look==Looks.DragonId?Skin.Get(walk?Mood.Calm:nap?Mood.Sleep:m,pixels):null;
            if(lean){
                if(art!=null)Rig.Lean(c,art,t);
                else {c.PushTransform(new TranslateTransform(0,58));Pendant(c,m,t,false);c.Pop();}
                return;
            }
            if(portrait){
                if(art==null) {c.PushTransform(new ScaleTransform(1.25,1.25,128,75));Pendant(c,m,t,true);c.Pop();}
                else {c.PushClip(new RectangleGeometry(new Rect(0,0,256,256)));c.DrawImage(art,new Rect(0,0,256,320));c.Pop();}return;
            }
            if(walk && art!=null){
                c.DrawEllipse(Shadow,null,new Point(128,254),39,3.4);
                Rig.Stride(c,art,dir,phase);return;
            }
            double step=walk?Math.Sin(t*10.8):0, hop=walk?Math.Abs(step)*6:greet?Math.Max(0,Math.Sin(t*8))*5:0;
            double breath=Math.Sin(t*(nap?1.55:2.45));
            if(!drag&&!nap)c.DrawEllipse(Shadow,null,new Point(128,256),38-hop*.95,4-hop*.35);
            c.PushTransform(new TranslateTransform(0,(nap?17:0)-hop+breath*(nap?2.1:1.5)));
            c.PushTransform(new RotateTransform(drag?Math.Sin(t*8)*7:step*3.7+Math.Sin(t*2)*1.35+(nap?-7:0),128,143));
            c.PushTransform(new ScaleTransform(dir<0?-1:1,1+breath*.012+Math.Abs(step)*.022,128,251));
            if(nap)c.PushClip(new RectangleGeometry(new Rect(0,0,256,232)));
            if(art==null)Pendant(c,m,t,false);else c.DrawImage(art,new Rect(26,9,204,255));
            if(nap)c.Pop();c.Pop();c.Pop();c.Pop();
            if(nap)Sleeping(c,t);
        }
        internal static void Sleeping(DrawingContext c,double t){
                c.DrawGeometry(Silver,Ink,SleepCloud);c.PushTransform(new TranslateTransform(0,-4));c.DrawGeometry(White,Ink,SleepCloud);c.Pop();
                for(int j=0;j<3;j++){
                    double a=(t*.52+j/3.0)%1;c.PushOpacity(Math.Sin(Math.PI*a));
                    var text=new FormattedText("z",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Semibold"),11+12*a,Purple,1.0);
                    c.DrawText(text,new Point(170+52*a,99-67*a));c.Pop();
                }
        }
        internal static DrawingImage GenericIcon(){if(icon==null){var g=new DrawingGroup();using(var dc=g.Open()) {dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,256,256));dc.PushTransform(new ScaleTransform(1.35,1.35,128,118));Pendant(dc,Mood.Calm,0,true);dc.Pop();}g.Freeze();icon=new DrawingImage(g);icon.Freeze();}return icon;}
        internal static BitmapSource Render(int width,Mood mood,bool portrait,string look=null){
            var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);using(var ctx=visual.RenderOpen()){ctx.PushTransform(new ScaleTransform(width/256.0,width/256.0));Draw(ctx,mood,0,false,1,false,false,false,portrait,false,0,width,look);}
            var result=new RenderTargetBitmap(width,portrait?width:(int)(width*280/256.0),96,96,PixelFormats.Pbgra32);result.Render(visual);result.Freeze();return result;
        }
        internal static void Save(string file,BitmapSource b){var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));using(var stream=File.Create(file))enc.Save(stream);}
    }
}
