using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bailu {
    enum Gesture { None, Nod, Shake, Look, Stretch, Hop }

    // Gestures change the drawing, not the window's position or its idle schedule.
    internal struct GestureTrack {
        internal Gesture Kind {get;private set;}
        internal double Ends {get;private set;}
        double start;
        internal void Start(Gesture kind,double time){Kind=kind;start=time;Ends=time+Duration(kind);}
        internal void Clear(){Kind=Gesture.None;start=Ends=0;}
        internal double Progress(double time){return DisplayMap.Clamp((time-start)/Math.Max(.01,Ends-start),0,1);}
        internal bool Playing(double time){return Kind!=Gesture.None && time<Ends;}
        static double Duration(Gesture kind){
            switch(kind){case Gesture.Nod:return 1.05;case Gesture.Shake:return 1;case Gesture.Look:return 1.8;
                case Gesture.Stretch:return 1.85;case Gesture.Hop:return .75;default:return 0;}
        }
        internal static Transform Pose(Gesture kind,double progress,int direction){
            if(kind==Gesture.None || progress<=0 || progress>=1)return Transform.Identity;
            double p=progress,arc=Math.Sin(p*Math.PI),x=0,y=0,sx=1,sy=1,angle=0,shear=0;
            switch(kind){
                case Gesture.Nod:sy-=.073*arc*Math.Pow(Math.Sin(p*Math.PI*2),2);angle=direction*2*arc*Math.Sin(p*Math.PI*4);break;
                case Gesture.Shake:shear=.024*arc*Math.Sin(p*Math.PI*6);angle=4.3*arc*Math.Sin(p*Math.PI*6);break;
                case Gesture.Look:shear=direction*.075*arc*Math.Sin(p*Math.PI*2);sx-=.08*arc;x=direction*3*arc;break;
                case Gesture.Stretch:double stretch=arc*arc;sy+=stretch*.035;sx-=stretch*.04;shear=-direction*.032*stretch;break;
                case Gesture.Hop:double h=(p-.12)/.74,air=h>0 && h<1?Math.Sin(h*Math.PI):0;
                    y=-22*air;sy-=Math.Max(.080*air,.045*arc);sx+=.025*air;break;
            }
            var m=new Matrix(sx,0,shear,sy,128*(1-sx)-253*shear,253*(1-sy));
            m.RotateAt(angle,128,253);m.Translate(x,y);return new MatrixTransform(m);
        }
    }

    // One full cycle is measured in fractions of the native window's width. In stance
    // the sole moves backwards exactly as fast as the window moves forwards. Only the
    // airborne leg travels forward relative to the body, avoiding a backwards skate.
    internal static class Gait {
        internal const double Cycle=2*Math.PI, Distance=.25, Extent=256*Distance/4;
        internal struct Step {
            internal readonly double X,Lift;
            internal Step(double x,double lift){X=x;Lift=lift;}
        }
        internal static double Advance(double phase,double distance,double width){return (phase+Cycle*distance/(width*Distance))%Cycle;}
        internal static Step Foot(double phase,bool far){
            double f=phase/Cycle+(far?.5:0);f-=Math.Floor(f);
            if(f<=.5)return new Step(Extent*(1-4*f),0);
            double p=f*2-1,s=p*p*(3-2*p),height=Math.Sin(p*Math.PI);
            return new Step(Extent*(2*s-1),height*height);
        }
        internal static MatrixTransform Torso(double anchor,double waist,double squeeze,double lean,double move,double bob){
            // Perspective-like projection of the existing illustration: trailing
            // shoulder pulled in, upper body leading the hips, instead of a flat flip.
            return new MatrixTransform(squeeze,0,-lean,1,anchor*(1-squeeze)+waist*lean+move,bob);
        }
    }

    internal static class StrideFace {
        // Turn the gaze with the stride. A smooth local warp shifts the face towards
        // the leading edge and recedes the far eye without cutting the hair or the
        // silhouette. Only the live neutral walking frame is cached; nothing is saved.
        static BitmapSource source,turned;
        static string previous;
        internal static BitmapSource Turn(BitmapSource image,string look){
            if(ReferenceEquals(source,image) && previous==look)return turned;
            bool dragon=look==Looks.DragonId,maid=look==Looks.MaidId;
            int sw=dragon?384:maid?943:992,sh=dragon?480:1200,w=image.PixelWidth,h=image.PixelHeight,stride=w*4;
            double mulX=(double)w/sw,mulY=(double)h/sh;
            int lo=(int)((dragon?112:maid?229:300)*mulX),hi=(int)((dragon?267:maid?593:696)*mulX);
            int top=(int)((dragon?157:maid?373:396)*mulY),bottom=(int)((dragon?251:maid?630:606)*mulY);
            double push=(dragon?18:maid?43:46)*mulX;
            var pixels=new byte[stride*h];image.CopyPixels(pixels,stride,0);
            var line=new byte[stride];
            for(int y=top;y<bottom;y++){
                double v=Math.Sin(Math.PI*(y-top)/(bottom-top));v*=v;
                int row=y*stride;Buffer.BlockCopy(pixels,row,line,0,stride);
                for(int x=lo;x<hi;x++){
                    double t=(x-lo)/(double)(hi-lo),curve=4*t*(1-t);curve*=curve;
                    double u=x-push*v*curve;int origin=(int)u,dest=row+x*4,i=origin*4;
                    double f=u-origin;
                    for(int k=0;k<4;k++)pixels[dest+k]=(byte)(line[i+k]+(line[i+k+4]-line[i+k])*f+.5);
                }
            }
            var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,stride);bitmap.Freeze();
            previous=look;source=image;turned=bitmap;return turned;
        }
    }
}
