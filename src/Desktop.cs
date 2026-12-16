using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace Bailu {
    internal static class PetSizing {
        internal const int Min=50, Max=200, Standard=100;
        internal const double Aspect=280.0/256.0;
        internal static readonly int[] Presets={71,Standard,132,170};
        static readonly double[] LegacyWidths={128,180,238,306};
        static int OldIndex(Prefs p){return Math.Max(0,Math.Min(LegacyWidths.Length-1,p.Size));}
        internal static int Limit(int percent){return Math.Max(Min,Math.Min(Max,percent));}
        internal static int Read(Prefs p){return p.SizePercent==0?Presets[OldIndex(p)]:Limit(p.SizePercent);}
        internal static double Width(int percent){return 180.0*Limit(percent)/100;}
        internal static Point? SavedFeet(Prefs p,double systemScale){
            if(p.X==-99999 || Double.IsNaN(p.X) || Double.IsInfinity(p.X) || Double.IsNaN(p.Y) || Double.IsInfinity(p.Y))return null;
            if(p.PhysicalPosition)return new Point(p.X,p.Y);
            double old=LegacyWidths[OldIndex(p)];
            return new Point((p.X+old/2)*systemScale,(p.Y+old*Aspect)*systemScale);
        }
    }

    // A display's rectangles and all pet positions are in virtual-desktop physical pixels.
    internal sealed class Display {
        internal readonly string Id;
        internal readonly Rect Bounds,Work;
        internal readonly bool Primary;
        internal readonly int Dpi;
        internal Display(string id,Rect bounds,Rect work,bool primary,int dpi){
            Id=id;Bounds=bounds;Work=work.IsEmpty || work.Width<1 || work.Height<1?bounds:work;Primary=primary;Dpi=dpi;
        }
        internal double Scale {get{return Dpi/96.0;}}
        internal string Label {get{
            string name=Id.StartsWith(@"\\.\DISPLAY",StringComparison.OrdinalIgnoreCase)?"显示器 "+Id.Substring(11):Id;
            return name+(Primary?" · 主屏":"")+"（"+Bounds.Width+" × "+Bounds.Height+"）";
        }}
        internal Size Fit(int percent){
            double w=Math.Min(PetSizing.Width(percent)*Scale,Math.Min(Work.Width,Work.Height/PetSizing.Aspect));
            return new Size(Math.Max(1,Math.Round(w)),Math.Max(1,Math.Round(w*PetSizing.Aspect)));
        }
        internal bool Same(Display other){return Id==other.Id && Primary==other.Primary && Bounds==other.Bounds && Work==other.Work && Dpi==other.Dpi;}
    }

    // Idle decisions are independent of animation frame rate and the user's cursor.
    internal static class Rhythm {
        internal const int MinPause=30, DefaultPause=240, MaxPause=900;
        internal const int MinNap=95,MaxNap=155;
        internal static int Limit(int seconds){return Math.Max(MinPause,Math.Min(MaxPause,seconds));}
        internal static int Read(Prefs p){return p.ActivityInterval==0?DefaultPause:Limit(p.ActivityInterval);}
        internal static string Label(int seconds){
            if(seconds<60)return seconds+" 秒";
            int rem=seconds%60;return seconds/60+" 分钟"+(rem==0?"":" "+rem+" 秒");
        }
        internal static double Reach(Display d,Size size){return Math.Min(d.Work.Width*.14,Math.Min(size.Width*1.35,220*d.Scale));}
        internal static int NapLength(Random r){return r.Next(MinNap,MaxNap+1);}
        internal static Point Stroll(Display d,Size size,Point feet,Random r,bool justWoke=false){
            double step=Reach(d,size)*(justWoke?.23+.28*r.NextDouble():.36+.62*r.NextDouble());
            double dx=r.Next(2)==0?step:-step;
            double lo=d.Work.Left+size.Width/2,hi=d.Work.Right-size.Width/2;
            double room=dx>0?hi-feet.X:feet.X-lo,opposite=hi-lo-room;
            if(room<step && opposite>room)dx=-dx;
            return DisplayMap.Dock(d,size,new Point(feet.X+dx,feet.Y));
        }
        internal static bool Nearby(Display d,Size size,Point feet,Point perch){
            return (perch-feet).Length<=Math.Min(d.Work.Width*.22,Math.Min(size.Width*2.4,360*d.Scale));
        }
    }

    internal sealed class DisplayMap {
        internal readonly Display[] All;
        internal Display Primary {get{return All[0];}}
        internal DisplayMap(List<Display> displays){
            displays.Sort((a,b)=>a.Primary!=b.Primary?(a.Primary?-1:1):String.CompareOrdinal(a.Id,b.Id));
            All=displays.ToArray();
        }
        internal bool Same(DisplayMap other){
            if(All.Length!=other.All.Length)return false;
            for(int i=0;i<All.Length;i++)if(!All[i].Same(other.All[i]))return false;
            return true;
        }
        internal Display Find(string id){foreach(var d in All)if(d.Id==id)return d;return null;}
        internal Display At(Point p){
            Display nearest=Primary;double distance=Double.PositiveInfinity;
            foreach(var d in All){
                var r=d.Bounds;
                if(p.X>=r.Left && p.X<r.Right && p.Y>=r.Top && p.Y<r.Bottom)return d;
                double dx=p.X-Clamp(p.X,r.Left,r.Right-1),dy=p.Y-Clamp(p.Y,r.Top,r.Bottom-1);
                double sq=dx*dx+dy*dy;if(sq<distance){nearest=d;distance=sq;}
            }
            return nearest;
        }
        internal Display AtFeet(Point feet){return At(new Point(feet.X,feet.Y-1));}
        internal bool HasNeighborAt(Display d,int side,Point p){
            Rect a=d.Bounds;
            foreach(var other in All){
                if(d.Id==other.Id)continue;
                Rect b=other.Bounds;
                if(side==0){if(a.Bottom==b.Top && p.X>=b.Left && p.X<b.Right)return true;}
                else if((side<0?a.Left==b.Right:a.Right==b.Left) && p.Y>=b.Top && p.Y<b.Bottom)return true;
            }
            return false;
        }
        internal static double Clamp(double x,double lo,double hi){return Math.Max(lo,Math.Min(x,hi));}
        internal static Rect Frame(Point feet,Size size){return new Rect(Math.Round(feet.X-size.Width/2),Math.Round(feet.Y-size.Height),size.Width,size.Height);}
        internal static Point Dock(Display d,Size size,Point feet){
            return new Point(Clamp(feet.X,d.Work.Left+size.Width/2,d.Work.Right-size.Width/2),Clamp(feet.Y,d.Work.Top+size.Height,d.Work.Bottom));
        }
        internal static Point Home(Display d,Size size){return Dock(d,size,new Point(d.Work.Right-60*d.Scale-size.Width/2,d.Work.Bottom));}
        internal static Point Grab(Rect frame,Point cursor){
            return new Point(Clamp((cursor.X-frame.Left)/frame.Width,0,1),Clamp((cursor.Y-frame.Top)/frame.Height,0,1));
        }
        internal static Point DragFeet(Point cursor,Point grab,Size size){
            return new Point(cursor.X+(.5-grab.X)*size.Width,cursor.Y+(1-grab.Y)*size.Height);
        }
    }

    internal static class Desktop {
        internal const int DisplayChange=0x007E, SettingChange=0x001A;
        const uint NoActivate=0x0010,NoZOrder=0x0004,NoOwnerZOrder=0x0200,NoSize=0x0001;
        [StructLayout(LayoutKind.Sequential)] struct NativePoint {internal int X,Y;}
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {
            internal int Left,Top,Right,Bottom;
            internal Rect Rect(){return new Rect(Left,Top,Math.Max(0,Right-Left),Math.Max(0,Bottom-Top));}
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct MonitorInfo {
            internal int Size;
            internal NativeRect Monitor,Work;
            internal int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] internal string Name;
        }
        delegate bool MonitorProc(IntPtr monitor,IntPtr dc,IntPtr bounds,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr rect,MonitorProc callback,IntPtr data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] static extern bool GetCursorPos(out NativePoint point);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint exStyle,string className,string name,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hwnd);

        internal static int SystemDpi(){uint dpi=GetDpiForSystem();return dpi==0?96:(int)dpi;}
        internal static int Dpi(IntPtr window){uint dpi=GetDpiForWindow(window);return dpi==0?SystemDpi():(int)dpi;}
        static int DpiAt(Rect screen){
            // A hidden top-level probe inherits our per-monitor awareness. Unlike the legacy
            // GetDpiForMonitor API, GetDpiForWindow is usable directly from a per-monitor-aware thread.
            var probe=CreateWindowEx(0,"Static","",0x80000000,(int)(screen.Left+screen.Width/2),(int)(screen.Top+screen.Height/2),1,1,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(probe==IntPtr.Zero)return SystemDpi();
            try{return Dpi(probe);}finally{DestroyWindow(probe);}
        }
        internal static DisplayMap Snapshot(){
            var screens=new List<Display>();
            EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,(monitor,dc,r,data)=>{
                var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
                if(GetMonitorInfo(monitor,ref info)){
                    Rect b=info.Monitor.Rect();
                    if(b.Width>0 && b.Height>0)screens.Add(new Display(info.Name,b,info.Work.Rect(),(info.Flags&1)!=0,DpiAt(b)));
                }
                return true;
            },IntPtr.Zero);
            if(screens.Count==0){
                double scale=SystemDpi()/96.0;Rect r=SystemParameters.WorkArea;
                r=new Rect(r.X*scale,r.Y*scale,Math.Max(1,r.Width*scale),Math.Max(1,r.Height*scale));
                screens.Add(new Display("主屏",r,r,true,SystemDpi()));
            }
            return new DisplayMap(screens);
        }
        internal static Point Cursor(){NativePoint p;return GetCursorPos(out p)?new Point(p.X,p.Y):new Point(0,0);}
        internal static Rect WindowRect(IntPtr hwnd){NativeRect r;return GetWindowRect(hwnd,out r)?r.Rect():Rect.Empty;}
        internal static void Place(IntPtr hwnd,Rect frame){
            SetWindowPos(hwnd,IntPtr.Zero,(int)frame.X,(int)frame.Y,(int)frame.Width,(int)frame.Height,NoActivate|NoZOrder|NoOwnerZOrder);
        }
        internal static void Move(IntPtr hwnd,Point topLeft){
            SetWindowPos(hwnd,IntPtr.Zero,(int)Math.Round(topLeft.X),(int)Math.Round(topLeft.Y),0,0,NoActivate|NoZOrder|NoOwnerZOrder|NoSize);
        }
    }
}
