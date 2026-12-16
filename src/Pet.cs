using System;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Diagnostics;
using System.Collections.Generic;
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
        readonly DispatcherTimer saveSize=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(350)};
        readonly EventWaitHandle raise=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\BailuPet.Show.7BBAE7DE");
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly SD.Icon icon;
        public Prefs Options;
        public Panel Panel;
        IntPtr hwnd;
        DisplayMap displays;
        Crossing crossing;
        bool crossingSpan,displayDirty,frameCorrection;
        Rect frame=Rect.Empty;
        Point feet,goal,down,grab;
        Size pixelSize;
        double last,until,greeting,expressionUntil,lastScreenCheck,startTime;
        double now{get{return watch.Elapsed.TotalSeconds;}}
        bool dragging,pressed,exit,hideAfter,manualHide,firstWalk=true;
        int destination,BalloonPage=3,localWalks;
        Act mode;
        internal int ScalePercent {get{return PetSizing.Read(Options);}}
        public static readonly string[] Names={"平静","开心","害羞","惊讶","气鼓鼓","委屈","困困"};

        public Pet(){
            try{Options=Store.Load<Prefs>("desktop.json",false);}catch{Options=new Prefs();}
            if(Options==null)Options=new Prefs();
            Skin.Muted=Options.Muted;Skin.Load();
            WindowStyle=WindowStyle.None;AllowsTransparency=true;ShowInTaskbar=false;ShowActivated=false;ResizeMode=ResizeMode.NoResize;
            Title="白露 · 桌宠";Topmost=Options.Always;Background=null;Content=art;Cursor=Cursors.Hand;WindowStartupLocation=WindowStartupLocation.Manual;
            Width=PetSizing.Width(ScalePercent);Height=Width*PetSizing.Aspect;
            Left=SystemParameters.WorkArea.Right-Width-60;Top=SystemParameters.WorkArea.Bottom-Height;
            icon=SD.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray.Text="白露桌宠 · 左键召回，右键菜单";tray.Icon=icon;tray.ContextMenuStrip=menu;
            menu.Font=new SD.Font("Microsoft YaHei UI",9.6f);menu.ShowImageMargin=true;
            menu.Opening+=(s,e)=>{BuildMenu();e.Cancel=false;};BuildMenu();
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Recall();};
            tray.BalloonTipClicked+=(s,e)=>ShowPanel(BalloonPage);
            SourceInitialized+=(s,e)=>{
                hwnd=new WindowInteropHelper(this).Handle;
                var source=HwndSource.FromHwnd(hwnd);
                source.AddHook(DesktopMessage);
                source.DpiChanged+=(from,args)=>CorrectFrameAfterDpi();
            };
            Loaded+=(s,e)=>{
                displays=Desktop.Snapshot();lastScreenCheck=now;
                var saved=PetSizing.SavedFeet(Options,Desktop.SystemDpi()/96.0);
                var screen=saved.HasValue?displays.AtFeet(saved.Value):displays.Primary;
                OnDisplay(screen,saved??DisplayMap.Home(screen,screen.Fit(ScalePercent)));
                React(Mood.Happy,2.1);tray.Visible=true;
                timer.Tick+=Tick;timer.Interval=TimeSpan.FromMilliseconds(50);timer.Start();
                if(!Skin.Present)tray.ShowBalloonTip(5000,"白露已到桌面","右键 → 外观与活动，可以换成小龙女外观。",Forms.ToolTipIcon.Info);
                if(Options.Repository!="" && Options.CheckStartup)StartupCheck();
            };
            saveSize.Tick+=(s,e)=>Save();
            MouseLeftButtonDown+=Down;
            MouseMove+=(s,e)=>{if(pressed)Drag(Desktop.Cursor());};
            MouseLeftButtonUp+=(s,e)=>{if(pressed)DropGrab(Desktop.Cursor());};
            LostMouseCapture+=(s,e)=>{
                if(!pressed)return;
                bool moved=dragging;EndGrab();
                if(moved){OnDisplay(displays.At(Desktop.Cursor()),feet);Remember();}
                Idle(9);
            };
            MouseRightButtonUp+=(s,e)=>{if(!dragging){var p=Desktop.Cursor();menu.Show(new SD.Point((int)p.X,(int)p.Y));}};
            Closing+=(s,e)=>{if(!exit){e.Cancel=true;Shutdown();}};
        }

        IntPtr DesktopMessage(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==Desktop.DisplayChange || msg==Desktop.SettingChange)displayDirty=true;
            return IntPtr.Zero;
        }
        void CorrectFrameAfterDpi(){
            displayDirty=true;
            if(frameCorrection)return;
            frameCorrection=true;
            // Let WPF update its transform and layout, then restore our physical frame instead
            // of adopting Windows' suggested bounds (which would move the grab/foot anchor).
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
                frameCorrection=false;
                if(!exit && !frame.IsEmpty && Desktop.WindowRect(hwnd)!=frame)Desktop.Place(hwnd,frame);
            }));
        }
        void RefreshDisplays(double t){
            if(!displayDirty && t<lastScreenCheck+5)return;
            displayDirty=false;lastScreenCheck=t;
            var next=Desktop.Snapshot();
            if(displays.Same(next))return;
            displays=next;EndGrab();Idle(6);OnDisplay(Here(),feet);Remember();
        }
        Display Here(){return displays.AtFeet(feet);}
        void Paint(Point at,Size size){
            feet=at;pixelSize=size;
            var next=DisplayMap.Frame(at,size);
            if(frame==next)return;
            frame=next;
            Desktop.Place(hwnd,frame);
        }
        void OnDisplay(Display screen,Point at){
            Size size=screen.Fit(ScalePercent);
            Paint(DisplayMap.Dock(screen,size,at),size);
        }
        internal void MoveToDisplay(string id){
            if(displays==null)return;
            RefreshDisplays(now);
            var target=displays.Find(id);if(target==null)return;
            EndGrab();React(Mood.Happy,2);
            OnDisplay(target,DisplayMap.Home(target,target.Fit(ScalePercent)));Remember();
        }
        public void Save(){saveSize.Stop();try{Store.SavePrefs(Options);}catch{}}
        void Remember(bool defer=false){
            if(!frame.IsEmpty){Options.X=feet.X;Options.Y=feet.Y;Options.PhysicalPosition=true;}
            if(defer){saveSize.Stop();saveSize.Start();}else Save();
        }
        async void StartupCheck(){
            using(var cts=new CancellationTokenSource(80000)){
                var repo=Options.Repository;
                try{var package=await Updates.Check(repo,cts.Token); if(package!=null && !exit && repo==Options.Repository) {
                    InitPanel(); Panel.Ready(package); BalloonPage=2; tray.ShowBalloonTip(5000,"白露有新版了","已下载并校验 v"+package.Version+"。点此确认安装。",Forms.ToolTipIcon.Info);
                }}catch{/* Non-blocking startup check. Manual check provides actionable errors. */}
            }
        }
        void InitPanel(){if(Panel==null)Panel=new Panel(this);}
        internal void ShowPanel(int page){
            InitPanel();
            Panel.Open(page,Here(),new Point(feet.X,feet.Y-pixelSize.Height/2));
        }
        public void Shutdown(){
            if(exit)return;
            exit=true;timer.Stop();EndGrab();
            if(displays!=null && crossing!=null)OnDisplay(Here(),feet);
            Remember();if(Panel!=null)Panel.Stop();tray.Visible=false;tray.Dispose();menu.Dispose();icon.Dispose();raise.Dispose();
            Dispatcher.BeginInvoke((Action)(()=>Application.Current.Shutdown()));
        }
        void Add(Forms.ToolStripItemCollection list,string label,Action a,bool tick=false){var item=new Forms.ToolStripMenuItem(label){Checked=tick};item.Click+=(s,e)=>a();list.Add(item);}
        void BuildMenu(){
            while(menu.Items.Count>0)menu.Items[0].Dispose();
            var items=menu.Items;
            Add(items,"和白露聊天…",()=>ShowPanel(0));Add(items,"账号与连接…",()=>ShowPanel(1));
            items.Add(new Forms.ToolStripSeparator());
            Add(items,"召回到鼠标附近",Recall);Add(items,"出去走走",()=>Go(false));
            if(displays!=null && displays.All.Length>1){
                var move=new Forms.ToolStripMenuItem("移动到显示器");items.Add(move);string current=Here().Id;
                foreach(var screen in displays.All){var id=screen.Id;Add(move.DropDownItems,screen.Label,()=>MoveToDisplay(id),current==id);}
            }
            var hide=new Forms.ToolStripMenuItem("躲起来");items.Add(hide);
            for(int j=-1;j<=1;j++){int side=j;Add(hide.DropDownItems,new[]{"左侧探头","趴在底边","右侧探头"}[j+1],()=>HideAt(side,true));}
            Add(items,mode==Act.Nap?"叫醒她":"趴云睡觉",()=>{if(mode==Act.Nap)React(Mood.Happy,2);else Sleep(true);});
            var face=new Forms.ToolStripMenuItem("换个表情");items.Add(face);
            for(int j=0;j<Names.Length;j++){int k=j;Add(face.DropDownItems,Names[j],()=>React((Mood)k,8),art.Mood==(Mood)j);}
            items.Add(new Forms.ToolStripSeparator());
            var size=new Forms.ToolStripMenuItem("桌宠大小");items.Add(size);
            for(int j=0;j<PetSizing.Presets.Length;j++){
                int pct=PetSizing.Presets[j];
                Add(size.DropDownItems,new[]{"迷你","标准","大号","超大"}[j]+" · "+pct+"%",()=>ScaleTo(pct),ScalePercent==pct);
            }
            Add(size.DropDownItems,"自定义大小…",()=>ShowPanel(3));
            Add(items,"自动溜达和躲藏",()=>{Options.Roam=!Options.Roam;Idle(4);Save();},Options.Roam);
            Add(items,"允许跨屏散步",()=>SetCrossDisplays(!Options.CrossDisplays),Options.CrossDisplays);
            Add(items,"闲时打盹",()=>{Options.Nap=!Options.Nap;if(!Options.Nap && mode==Act.Nap)Idle(10);Save();},Options.Nap);
            Add(items,"保持置顶",()=>{Topmost=Options.Always=!Options.Always;Save();},Options.Always);
            items.Add(new Forms.ToolStripSeparator());Add(items,"外观与活动…",()=>ShowPanel(3));Add(items,"检查更新…",()=>ShowPanel(2));Add(items,"退出白露",Shutdown);
        }
        internal void ScaleTo(int value){
            int percent=PetSizing.Limit(value);
            if(ScalePercent==percent)return;
            EndGrab();Idle(12);Options.SizePercent=percent;
            if(displays!=null)OnDisplay(Here(),feet);
            Remember(true);
            if(Panel!=null)Panel.SyncPetControls();
        }
        internal void SetCrossDisplays(bool value){
            if(value==Options.CrossDisplays)return;
            Options.CrossDisplays=value;if(!value && crossing!=null){Idle(6);Remember();}else Save();
            if(Panel!=null)Panel.SyncPetControls();
        }
        void Down(object sender,MouseButtonEventArgs e){
            if(e.ClickCount>=2){React(Mood.Happy,2);ShowPanel(0);return;}
            if(CaptureMouse())BeginGrab(Desktop.Cursor());
        }
        void BeginGrab(Point at){
            if(frame.IsEmpty)return;
            pressed=true;down=at;
            grab=art.Fold>.2?new Point(.5,.52):DisplayMap.Grab(frame,at);
        }
        void EndGrab(){
            pressed=dragging=art.Dragging=false;
            if(IsMouseCaptured)ReleaseMouseCapture();
        }
        void Drag(Point p){
            if(!pressed)return;
            if(!dragging){
                if((p-down).Length<4*displays.At(down).Scale)return;
                Idle(12);dragging=art.Dragging=true;art.Mood=Mood.Wow;
            }
            // Follow the grabbed point rather than clamping to whichever screen covers most
            // of the window. During the drag, straddling a seam is allowed.
            Size size=displays.At(p).Fit(ScalePercent);
            Paint(DisplayMap.DragFeet(p,grab,size),size);
        }
        void DropGrab(Point p){
            if(!pressed)return;
            if(dragging){
                Drag(p);EndGrab();
                var screen=displays.At(p);OnDisplay(screen,feet);React(Mood.Shy,2);Remember();
                double edge=7*screen.Scale;
                if(p.X<screen.Bounds.Left+edge && !displays.HasNeighborAt(screen,-1,p))HideAt(-1,true);
                else if(p.X>=screen.Bounds.Right-edge && !displays.HasNeighborAt(screen,1,p))HideAt(1,true);
                else if(p.Y>=screen.Work.Bottom-edge && !displays.HasNeighborAt(screen,0,p))HideAt(0,true);
                return;
            }
            EndGrab();
            if(mode==Act.Peek || mode==Act.Hide){Return();return;}
            if(mode==Act.Nap){React(Mood.Happy,2);return;}
            React((Mood)(art.Mood==Mood.Calm?1:((int)art.Mood+1)%7),3.3);
        }

        void Idle(double delay){
            if(crossing!=null){crossing=null;OnDisplay(Here(),feet);}
            mode=Act.Idle;art.Nap=art.Walk=false;art.Fold=0;art.Mood=Mood.Calm;greeting=0;until=now+delay;
        }
        internal void React(Mood mood,double duration){Idle(Math.Max(duration+1,10));art.Mood=mood;expressionUntil=now+duration;greeting=mood==Mood.Happy?now+Math.Min(duration,1.8):0;}
        void Recall(){
            var p=Desktop.Cursor();EndGrab();React(Mood.Happy,2.7);var target=displays.At(p);
            OnDisplay(target,new Point(p.X,p.Y-8*target.Scale));
            if(!Topmost){Topmost=true;Topmost=false;}Remember();
        }
        void Sleep(bool manual){Idle(2);mode=Act.Nap;art.Nap=true;until=manual?Double.PositiveInfinity:now+rand.Next(12,26);}
        void Aim(Point at){goal=at;if(Math.Abs(goal.X-feet.X)>1)art.Direction=goal.X>feet.X?1:-1;}
        void WalkTo(Point at,bool hide,int side,bool manual){
            Idle(2);hideAfter=hide;destination=side;manualHide=manual;mode=Act.Walk;Aim(at);art.Walk=true;
        }
        bool GoAcross(Display from){
            var routes=new List<Crossing>();
            foreach(var target in displays.All){
                if(target.Id==from.Id)continue;
                var route=DisplayMap.Plan(from,target,ScalePercent,feet);if(route!=null)routes.Add(route);
            }
            if(routes.Count==0)return false;
            var chosen=routes[rand.Next(routes.Count)];
            WalkTo(chosen.Entry,false,0,false);crossing=chosen;crossingSpan=false;
            Paint(DisplayMap.Dock(from,chosen.TravelSize,feet),chosen.TravelSize);
            return true;
        }
        void Go(bool auto){
            Idle(2);var from=Here();OnDisplay(from,feet);
            if(Options.CrossDisplays && (!auto || localWalks>=2) && GoAcross(from)){
                firstWalk=false;localWalks=0;return;
            }
            if(auto && !firstWalk && rand.Next(100)<38){HideAt(rand.Next(-1,2),false);return;}
            firstWalk=false;localWalks=Math.Min(2,localWalks+1);
            double dx=rand.Next(160,420)*from.Scale;
            if(feet.X+dx>from.Work.Right-pixelSize.Width/2 || (feet.X-dx>from.Work.Left+pixelSize.Width/2 && rand.Next(2)==0))dx=-dx;
            WalkTo(DisplayMap.Dock(from,pixelSize,new Point(feet.X+dx,from.Work.Bottom)),false,0,false);
        }
        void HideAt(int side,bool manual){
            Idle(2);var from=Here();OnDisplay(from,feet);
            var goal=new Point(side==0?feet.X:(side<0?from.Work.Left+pixelSize.Width/2:from.Work.Right-pixelSize.Width/2),side==0?from.Work.Bottom:feet.Y);
            WalkTo(goal,true,side,manual);
        }
        void Return(){mode=Act.Return;startTime=now-.46*(1-art.Fold);art.Mood=Mood.Happy;}
        static double Ease(double f){return f*f*(3-2*f);}
        void WalkStep(double t,double dt){
            var v=goal-feet;var screen=Here();
            double speed=dt*(manualHide?Math.Max(180*screen.Scale,screen.Work.Width*.28):Math.Max(75*screen.Scale,pixelSize.Width*.65));
            if(v.Length>speed+1){v.Normalize();Paint(feet+v*speed,pixelSize);return;}
            Paint(goal,pixelSize);
            if(crossing!=null){
                if(!crossingSpan){crossingSpan=true;Aim(crossing.Exit);return;}
                var target=crossing.Target;crossing=null;OnDisplay(target,feet);
            }
            art.Walk=false;
            if(hideAfter){mode=Act.Hide;art.Edge=destination;startTime=t;art.Mood=Mood.Shy;}
            else {Idle(rand.Next(10,23));Remember();}
        }
        void Tick(object sender,EventArgs e){
            double t=now,dt=Math.Min(.12,t-last);last=t;art.Time=t;art.Greet=t<greeting;
            RefreshDisplays(t);
            if(raise.WaitOne(0))Recall();
            if(!pressed && !menu.Visible){
                if(mode==Act.Idle){
                    if(t>expressionUntil)art.Mood=Mood.Calm;
                    if(t>=until){until=t+rand.Next(18,37);
                        if(Options.Nap && (!Options.Roam || (!firstWalk && rand.Next(100)<22)))Sleep(false);
                        else if(Options.Roam)Go(true);
                    }
                }else if(mode==Act.Walk)WalkStep(t,dt);
                else if(mode==Act.Hide){art.Fold=Ease(DisplayMap.Clamp((t-startTime)/.46,0,1));
                    if(art.Fold>=1){mode=Act.Peek;art.Mood=Mood.Calm;until=manualHide?double.PositiveInfinity:t+rand.Next(7,15);}}
                else if(mode==Act.Peek && t>=until)Return();
                else if(mode==Act.Return){art.Fold=1-Ease(DisplayMap.Clamp((t-startTime)/.46,0,1));if(art.Fold<=0)React(Mood.Happy,2);}
                else if(mode==Act.Nap && t>=until)Idle(rand.Next(15,25));
            }
            int delay=mode==Act.Nap?105:mode==Act.Peek?83:(mode==Act.Idle&&!dragging&&!art.Greet)?65:33;
            if(timer.Interval.TotalMilliseconds!=delay)timer.Interval=TimeSpan.FromMilliseconds(delay);
            art.InvalidateVisual();
        }
    }
}
