using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Diagnostics;
using System.Threading;
using System.Net;
using System.Reflection;
using Forms=System.Windows.Forms;
using SD=System.Drawing;
namespace Bailu {
    internal class Entry {
        [STAThread] public static void Main(){
            using(var mutex=new Mutex(false,@"Local\BailuPet.Window.7BBAE7DE")){
                try{if(!mutex.WaitOne(0)){using(var e=EventWaitHandle.OpenExisting(@"Local\BailuPet.Show.7BBAE7DE"))e.Set();return;}}
                catch(AbandonedMutexException){}catch(WaitHandleCannotBeOpenedException){return;}
                try{
                    ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var pet=new Pet(); pet.Show();app.Run();
                } catch(Exception ex){MessageBox.Show("白露暂时无法启动。\n"+ex.GetType().Name+" · 请确认已安装 .NET Framework 4.8。","白露桌宠");}
                finally{mutex.ReleaseMutex();}
            }
        }
    }
    enum Act {Idle,Walk,Hide,Peek,Return,Nap}
    internal sealed class PetCanvas : FrameworkElement {
        public double Time, Fold;
        public Mood Mood;
        public int Direction=1,Edge;
        public bool Walk,Dragging,Nap,Greet;
        internal static void DrawPose(DrawingContext dc,Mood mood,double t,bool walk,int dir,bool nap,bool dragging,bool greet,int edge,double fold){
            double ratio=1-.26*fold;
            double x=128+edge*105*fold,y=140+(edge==0?117:40)*fold;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,256,280)));
            dc.PushTransform(new TranslateTransform(x-128,y-140));
            dc.PushTransform(new RotateTransform(-edge*90*fold,128,140));
            dc.PushTransform(new ScaleTransform(ratio,ratio,128,140));
            Dragon.Draw(dc,mood,t,walk,dir,nap,dragging,greet);
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        }
        protected override void OnRender(DrawingContext dc){
            dc.PushTransform(new ScaleTransform(ActualWidth/256,ActualHeight/280));
            DrawPose(dc,Mood,Time,Walk,Direction,Nap,Dragging,Greet,Edge,Fold); dc.Pop();
        }
    }
    internal sealed class Pet : Window {
        readonly PetCanvas art=new PetCanvas();
        readonly Random rand=new Random();
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
        readonly EventWaitHandle raise=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\BailuPet.Show.7BBAE7DE");
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly SD.Icon icon;
        public Prefs Options;
        public Panel Panel;
        Matrix dpi=Matrix.Identity;
        Rect area;
        double last,until,greeting,expressionUntil,lastScreenCheck,goalX,goalY,startTime;
        double now{get{return watch.Elapsed.TotalSeconds;}}
        bool dragging,pressed,exit,hideAfter,manualHide,firstWalk=true;
        int destination,BalloonPage=3;
        Point down,origin;
        Act mode;
        readonly double[] widths={128,180,238,306};
        public static readonly string[] Names={"平静","开心","害羞","惊讶","气鼓鼓","委屈","困困"};
        double Floor{get{return area.Bottom-Height+Height*.026;}}
        public Pet(){
            try{Options=Store.Load<Prefs>("desktop.json",false);}catch{Options=new Prefs();}
            if(Options==null)Options=new Prefs();
            Skin.Muted=Options.Muted;Skin.Load();
            WindowStyle=WindowStyle.None;AllowsTransparency=true;ShowInTaskbar=false;ShowActivated=false;ResizeMode=ResizeMode.NoResize;
            Title="白露 · 桌宠";Topmost=Options.Always;Background=null;Content=art;Cursor=Cursors.Hand;WindowStartupLocation=WindowStartupLocation.Manual;
            Width=widths[Options.Size=Math.Max(0,Math.Min(3,Options.Size))];Height=Width*280/256;
            Left=SystemParameters.WorkArea.Right-Width-60;Top=SystemParameters.WorkArea.Bottom-Height;
            icon=SD.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray.Text="白露桌宠 · 左键召回，右键菜单";tray.Icon=icon;tray.ContextMenuStrip=menu;
            menu.Font=new SD.Font("Microsoft YaHei UI",9.6f);menu.ShowImageMargin=true;
            menu.Opening+=(s,e)=>{BuildMenu();e.Cancel=false;};BuildMenu();
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Recall();};
            tray.BalloonTipClicked+=(s,e)=>ShowPanel(BalloonPage);
            Loaded+=(s,e)=>{
                dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
                if(Options.X!=-99999 && !Double.IsNaN(Options.X) && !Double.IsInfinity(Options.X) && !Double.IsNaN(Options.Y) && !Double.IsInfinity(Options.Y)) {Left=Options.X;Top=Options.Y;}
                Constrain(); Idle(6);React(Mood.Happy,2.1);tray.Visible=true;
                timer.Tick+=Tick;timer.Interval=TimeSpan.FromMilliseconds(50);timer.Start();
                if(!Skin.Present) tray.ShowBalloonTip(5000,"白露已到桌面","右键 → 外观皮肤，可以换成小龙女外观。",Forms.ToolTipIcon.Info);
                if(Options.Repository!="" && Options.CheckStartup) StartupCheck();
            };
            MouseLeftButtonDown+=Down;MouseMove+=Move;MouseLeftButtonUp+=Up;
            LostMouseCapture+=(s,e)=>{if(pressed){pressed=dragging=false;art.Dragging=false;Constrain();Idle(9);}};
            MouseRightButtonUp+=(s,e)=>{if(!dragging)menu.Show(Forms.Cursor.Position);};
            Closing+=(s,e)=>{if(!exit){e.Cancel=true;Shutdown();}};
        }
        public void Save(){try{Store.SavePrefs(Options);}catch{}}
        async void StartupCheck(){
            using(var cts=new CancellationTokenSource(80000)){
                var repo=Options.Repository;
                try{var package=await Updates.Check(repo,cts.Token); if(package!=null && !exit && repo==Options.Repository) {
                    InitPanel(); Panel.Ready(package); BalloonPage=2; tray.ShowBalloonTip(5000,"白露有新版了","已下载并校验 v"+package.Version+"。点此确认安装。",Forms.ToolTipIcon.Info);
                }}catch{/* Non-blocking startup check. Manual check provides actionable errors. */}
            }
        }
        void InitPanel(){if(Panel==null)Panel=new Panel(this);}
        internal void ShowPanel(int page){InitPanel();Panel.Open(page,area,new Point(Left+Width/2,Top+Height/2));}
        public void Shutdown(){if(exit)return;exit=true;timer.Stop();Remember();if(Panel!=null)Panel.Stop();tray.Visible=false;tray.Dispose();menu.Dispose();icon.Dispose();raise.Dispose();Dispatcher.BeginInvoke((Action)(()=>Application.Current.Shutdown()));}
        void Remember(){Options.X=Left;Options.Y=Top;Save();}
        void Add(Forms.ToolStripItemCollection list,string label,Action a,bool tick=false){var item=new Forms.ToolStripMenuItem(label){Checked=tick};item.Click+=(s,e)=>a(); list.Add(item);}
        void BuildMenu(){
            while(menu.Items.Count>0)menu.Items[0].Dispose();
            var items=menu.Items;
            Add(items,"和白露聊天…",()=>ShowPanel(0));Add(items,"账号与连接…",()=>ShowPanel(1));
            items.Add(new Forms.ToolStripSeparator());
            Add(items,"召回到鼠标附近",Recall);Add(items,"出去走走",()=>Go(false));
            var hide=new Forms.ToolStripMenuItem("躲起来");items.Add(hide);
            for(int j=-1;j<=1;j++){int side=j;Add(hide.DropDownItems,new[]{"左侧探头","趴在底边","右侧探头"}[j+1],()=>HideAt(side,true));}
            Add(items,mode==Act.Nap?"叫醒她":"趴云睡觉",()=>{if(mode==Act.Nap)React(Mood.Happy,2);else Sleep(true);});
            var face=new Forms.ToolStripMenuItem("换个表情");items.Add(face);
            for(int j=0;j<Names.Length;j++){int k=j;Add(face.DropDownItems,Names[j],()=>React((Mood)k,8),art.Mood==(Mood)j);}
            items.Add(new Forms.ToolStripSeparator());
            var size=new Forms.ToolStripMenuItem("桌宠大小");items.Add(size);
            for(int j=0;j<4;j++){int k=j;Add(size.DropDownItems,new[]{"迷你","标准","大号","超大"}[j],()=>Resize(k),Options.Size==j);}
            Add(items,"自动溜达和躲藏",()=>{Options.Roam=!Options.Roam;Idle(4);Save();},Options.Roam);
            Add(items,"闲时打盹",()=>{Options.Nap=!Options.Nap;if(!Options.Nap && mode==Act.Nap)Idle(10);Save();},Options.Nap);
            Add(items,"保持置顶",()=>{Topmost=Options.Always=!Options.Always;Save();},Options.Always);
            items.Add(new Forms.ToolStripSeparator()); Add(items,"外观皮肤…",()=>ShowPanel(3));Add(items,"检查更新…",()=>ShowPanel(2));Add(items,"退出白露",Shutdown);
        }
        void Resize(int k){Idle(9);double center=Left+Width/2,bottom=Top+Height;Width=widths[Options.Size=k];Height=Width*280/256;Left=center-Width/2;Top=bottom-Height;Constrain();Remember();}
        Rect Work(Point at){var r=Forms.Screen.FromPoint(new SD.Point((int)(at.X*dpi.M11),(int)(at.Y*dpi.M22))).WorkingArea;return new Rect(r.Left/dpi.M11,r.Top/dpi.M22,r.Width/dpi.M11,r.Height/dpi.M22);}
        Point MousePoint(){var p=Forms.Cursor.Position;return new Point(p.X/dpi.M11,p.Y/dpi.M22);}
        static double Clamp(double x,double lo,double hi){return Math.Max(lo,Math.Min(hi,x));}
        void Constrain(){area=Work(new Point(Left+Width*.5,Top+Height*.5));Left=Clamp(Left,area.Left,area.Right-Width);Top=Clamp(Top,area.Top,Floor);}
        void Down(object sender,MouseButtonEventArgs e){
            if(e.ClickCount>=2){Idle(15);React(Mood.Happy,2);ShowPanel(0);return;}
            pressed=true;down=MousePoint();origin=new Point(Left,Top);CaptureMouse();
        }
        void Move(object sender,MouseEventArgs e){
            if(!pressed)return;var p=MousePoint(); var delta=p-down;
            if(!dragging && delta.Length<4)return;
            if(!dragging){if(art.Fold>.2)origin=new Point(down.X-Width*.5,down.Y-Height*.52);Idle(12);dragging=art.Dragging=true;art.Mood=Mood.Wow;}
            Left=origin.X+delta.X;Top=origin.Y+delta.Y;Constrain();
        }
        void Up(object sender,MouseButtonEventArgs e){
            if(!pressed)return;pressed=false;ReleaseMouseCapture();
            if(dragging){dragging=art.Dragging=false;Constrain();Remember();React(Mood.Shy,2);
                if(Left-area.Left<4)HideAt(-1,true);else if(area.Right-Width-Left<4)HideAt(1,true);else if(MousePoint().Y>area.Bottom-8)HideAt(0,true);return;}
            if(mode==Act.Peek || mode==Act.Hide){Return();return;}
            if(mode==Act.Nap){React(Mood.Happy,2);return;}
            React((Mood)(art.Mood==Mood.Calm?1:((int)art.Mood+1)%7),3.3);
        }
        void Idle(double delay){mode=Act.Idle;art.Nap=art.Walk=false;art.Fold=0;art.Mood=Mood.Calm;greeting=0;until=now+delay;}
        internal void React(Mood mood,double duration){Idle(Math.Max(duration+1,10));art.Mood=mood;expressionUntil=now+duration;greeting=mood==Mood.Happy?now+Math.Min(duration,1.8):0;}
        void Recall(){Point p=MousePoint();Left=p.X-Width*.55;Top=p.Y-Height-8;Constrain();React(Mood.Happy,2.7);if(!Topmost){Topmost=true;Topmost=false;}Remember();}
        void Sleep(bool manual){Idle(2);mode=Act.Nap;art.Nap=true;until=manual?Double.PositiveInfinity:now+rand.Next(12,26);}
        void WalkTo(double x,double y,bool hide,int side,bool manual){Idle(2);hideAfter=hide;destination=side;manualHide=manual;mode=Act.Walk;goalX=x;goalY=y;
            art.Direction=x>=Left?1:-1;art.Walk=true;}
        void Go(bool auto){Constrain();
            if(auto && !firstWalk && rand.Next(100)<38){HideAt(rand.Next(-1,2),false);return;}
            firstWalk=false;double d=rand.Next(160,420);if(Left+d>area.Right-Width || (Left-d>area.Left&&rand.Next(2)==0))d=-d;
            WalkTo(Clamp(Left+d,area.Left,area.Right-Width),Floor,false,0,false);
        }
        void HideAt(int side,bool manual){Constrain();WalkTo(side==0?Left:(side<0?area.Left:area.Right-Width),side==0?area.Bottom-Height:Top,true,side,manual);}
        void Return(){mode=Act.Return;startTime=now-.46*(1-art.Fold);art.Mood=Mood.Happy;}
        static double Ease(double f){return f*f*(3-2*f);}
        void Tick(object sender,EventArgs e){
            double t=now,dt=Math.Min(.12,t-last); last=t;art.Time=t;art.Greet=t<greeting;
            if(raise.WaitOne(0))Recall();
            if(!pressed && !menu.Visible){
                if(t>lastScreenCheck+2){lastScreenCheck=t;Rect w=Work(new Point(Left+Width/2,Top+Height/2));if(w!=area){Constrain();Idle(6);}}
                if(mode==Act.Idle){
                    if(t>expressionUntil)art.Mood=Mood.Calm;
                    if(t>=until){until=t+rand.Next(18,37);
                        if(Options.Nap && (!Options.Roam || (!firstWalk && rand.Next(100)<22)))Sleep(false);
                        else if(Options.Roam)Go(true);
                    }
                }else if(mode==Act.Walk){
                    var v=new Vector(goalX-Left,goalY-Top);double speed=dt*(manualHide?Math.Max(180,area.Width*.28):Math.Max(75,Width*.65));
                    if(v.Length<=speed+1){Left=goalX;Top=goalY;art.Walk=false;
                        if(hideAfter){mode=Act.Hide;art.Edge=destination;startTime=t;art.Mood=Mood.Shy;}
                        else {Idle(rand.Next(10,23));Remember();}
                    }else {v.Normalize();Left+=v.X*speed;Top+=v.Y*speed;}
                }else if(mode==Act.Hide){art.Fold=Ease(Clamp((t-startTime)/.46,0,1));
                    if(art.Fold>=1){mode=Act.Peek;art.Mood=Mood.Calm;until=manualHide?double.PositiveInfinity:t+rand.Next(7,15);}}
                else if(mode==Act.Peek && t>=until)Return();
                else if(mode==Act.Return){art.Fold=1-Ease(Clamp((t-startTime)/.46,0,1));if(art.Fold<=0){Constrain();React(Mood.Happy,2);}}
                else if(mode==Act.Nap && t>=until)Idle(rand.Next(15,25));
            }
            int delay=mode==Act.Nap?105:mode==Act.Peek?83:(mode==Act.Idle&&!dragging&&!art.Greet)?65:33;
            if(timer.Interval.TotalMilliseconds!=delay)timer.Interval=TimeSpan.FromMilliseconds(delay);
            art.InvalidateVisual();
        }
    }
}
