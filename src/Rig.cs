using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bailu {
    // Rig coordinates are in the original 384 x 480 canvas, independent of the decoded mip.
    // Only the neutral drawing is used for a step: each expression has a different hem.
    internal static class Rig {
        static readonly Rect Source=new Rect(0,0,384,480);
        static Geometry Shape(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        static Brush Solid(uint rgb){var b=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));b.Freeze();return b;}
        static Brush Fade(uint a,uint b){var brush=new LinearGradientBrush(((SolidColorBrush)Solid(a)).Color,((SolidColorBrush)Solid(b)).Color,90);brush.Freeze();return brush;}
        static Pen Line(uint color,double width){var p=new Pen(Solid(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};p.Freeze();return p;}
        static readonly Geometry Hem=Shape("M0 0 H384 V480 H219 L219 444 Q216 438 217 430 L221 419 L214 426 L207 431 L199 434 L196 436 L190 437 L184 436 L176 434 L173 430 L166 430 L160 425 L165 439 L163 448 L161 480 H0 Z");
        static readonly Geometry Shoe=Shape("M164.5 435 Q167 441 177 443 Q181 439 185 443 L188 445 L189 442 Q192 448 191 457 Q190 463 181 461 Q161 457 164.5 435 Z");
        static readonly Brush Skin=Fade(0xc4909f,0xffe5dd),Lace=Fade(0xffffff,0xd9d9f8),Cuff=Fade(0xf5f6ff,0xbdbce3);
        static readonly Pen LegLine=Line(0x65405b,1.4),Rim=Line(0x564969,1.6),Thread=Line(0xa7a2d1,1.35),Finger=Line(0xd09491,1.12);
        static readonly Brush Under=Solid(0x9a92c2),Hand=Fade(0xffefe6,0xffcfc5),Snow=Solid(0xfffeff);
        static readonly Geometry SkirtShadow=Shape("M149 406 L229 408 L221 435 Q197 446 183 442 L159 437 Z");
        const double SpriteScale=.53125;
        static void Foot(DrawingContext c,BitmapSource art,double phase,bool far){
            var step=Gait.Foot(phase,far);
            double root=far?182:199, x=root+step.X/SpriteScale, lift=step.Lift*(far?28:33)+(far?4:0), ankle=443-lift;
            var leg=new StreamGeometry();using(var p=leg.Open()){
                p.BeginFigure(new Point(root-9,412),true,true);
                p.QuadraticBezierTo(new Point((x+root)*.5-11,432-lift*.36),new Point(x-10,ankle),true,false);
                p.QuadraticBezierTo(new Point(x,ankle+6),new Point(x+10,ankle),true,false);
                p.QuadraticBezierTo(new Point((x+root)*.5+9,428-lift*.37),new Point(root+9,413),true,false);
            }
            c.DrawGeometry(Skin,LegLine,leg);
            c.PushTransform(new TranslateTransform(x-177,-lift));
            c.PushTransform(new RotateTransform(-17*step.Lift,177,448));
            // Both shoes are projected to point ahead; "far" is depth, not left/right a mirror apart.
            c.PushTransform(new ScaleTransform(1.15,far?.90:1,177,448));
            c.PushClip(Shoe);c.DrawImage(art,Source);c.Pop();c.Pop();c.Pop();c.Pop();
        }
        internal static void Stride(DrawingContext c,BitmapSource art,int dir,double phase){
            double bob=Math.Sin(phase),up=bob*bob;
            c.PushTransform(new ScaleTransform(dir<0?-1:1,1,128,140));
            c.PushTransform(new TranslateTransform(26,9));c.PushTransform(new ScaleTransform(SpriteScale,SpriteScale));
            c.PushTransform(Gait.Torso(191,417,.79,.076,3,-2-up*4));c.DrawGeometry(Under,null,SkirtShadow);c.Pop();
            Foot(c,art,phase,true);Foot(c,art,phase,false);
            // The hem moves above the separately planted feet; no copies of the original shoes remain.
            c.PushTransform(Gait.Torso(191,417,.77,.103,3+bob*2,-4-up*4));
            c.PushClip(Hem);c.DrawImage(StrideFace.Turn(art,Looks.DragonId),Source);c.Pop();c.Pop();
            c.Pop();c.Pop();c.Pop();
        }
        internal static void DrawSprite(DrawingContext c,BitmapSource art,Mood mood,double x,double y,double scale){
            c.PushTransform(new TranslateTransform(x,y));c.PushTransform(new ScaleTransform(scale,scale));
            c.DrawImage(art,Source);Expressions.Draw(c,mood,Looks.DragonId);c.Pop();c.Pop();
        }

        // The arms and cuffs sit on a fixed ledge; the head and side locks breathe above them.
        static readonly Geometry Upper=Shape("M0 0 H384 V315 Q360 319 346 301 Q332 288 316 314 L297 300 Q283 319 269 299 L249 290 L223 296 L193 304 L159 296 L115 292 Q102 318 86 303 L68 313 Q48 291 35 304 L19 316 L0 310 Z");
        static readonly Geometry Sleeve=Shape("M160 265 C144 257 119 257 104 268 Q80 278 82 302 Q84 313 105 313 L151 313 Q170 306 160 265Z");
        static readonly Geometry SleeveShade=Shape("M83 300 Q96 313 119 302 L132 297 L146 313 L101 313 Q84 313 83 300 Z");
        static readonly Geometry Ruffle=Shape("M155 267 Q145 258 137 266 Q127 263 125 275 Q114 277 119 287 Q108 293 119 301 Q116 312 131 310 Q139 318 149 309 L161 287Z");
        static readonly Geometry Fingers=Shape("M146 283 Q151 276 163 278 Q178 278 182 288 L186 302 C189 311 181 315 176 309 Q174 318 165 312 Q158 317 152 312 C145 316 139 310 139 303 Q140 292 146 283Z");
        static readonly Geometry Marks=Shape("M152 312 Q149 307 152 300 M165 312 Q162 308 163 299 M176 309 L174 299");
        static readonly Geometry Folds=Shape("M93 290 Q98 277 114 276 M99 303 Q109 303 116 297 M153 268 Q126 275 131 306 M118 287 L127 290 M125 275 L134 280 M119 301 L127 299");
        static readonly Geometry Gem=Shape("M111 282 L115 289 L110 296 L105 289Z");
        static readonly Geometry Bib=Shape("M143 264 Q192 275 241 264 L235 310 Q206 319 192 313 Q169 318 149 311Z");
        static void Arm(DrawingContext c,bool mirror){
            if(mirror)c.PushTransform(new ScaleTransform(-1,1,192,0));
            c.DrawGeometry(Lace,Rim,Sleeve);c.DrawGeometry(Cuff,null,SleeveShade);
            c.DrawGeometry(Lace,Thread,Ruffle);c.DrawGeometry(null,Thread,Folds);
            c.DrawGeometry(Snow,Thread,Gem);c.DrawGeometry(Hand,LegLine,Fingers);c.DrawGeometry(null,Finger,Marks);
            c.DrawEllipse(Snow,null,new Point(158,284),3.7,1.4);
            if(mirror)c.Pop();
        }
        internal static void Lean(DrawingContext c,BitmapSource art,Mood mood,double t){
            const double k=.60;
            c.PushTransform(new TranslateTransform(128-192*k,280-316*k));c.PushTransform(new ScaleTransform(k,k));
            c.PushTransform(new TranslateTransform(0,2.6*Math.Sin(t*1.68)));
            c.PushTransform(new RotateTransform(1.1*Math.Sin(t*.91),192,248));
            c.PushClip(Upper);c.DrawImage(art,Source);Expressions.Draw(c,mood,Looks.DragonId);c.Pop();c.Pop();c.Pop();
            c.DrawGeometry(Lace,Thread,Bib);Arm(c,false);Arm(c,true);
            c.Pop();c.Pop();
        }
    }
}
