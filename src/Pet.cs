using System;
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
    public static class Entry {
#if TEST_BUILD
        // A smoke run must never consume the installed app's single-instance signal.
        const string SessionTag=".Smoke";
        static readonly string InstanceSuffix=SessionTag+"."+Guid.NewGuid().ToString("N");
#else
        const string InstanceSuffix="";
#endif
        internal static readonly string RaiseName=@"Local\BailuPet.Show.7BBAE7DE"+InstanceSuffix;
        internal static void ConfigureNetworking(){
            // The stable EXE (including already installed personal hosts) has no target
            // framework attribute. Set the 4.8 defaults before System.Net caches them.
            AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
            AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
            ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
        }
        public static void Start(){
            using(var mutex=new Mutex(false,@"Local\BailuPet.Window.7BBAE7DE"+InstanceSuffix)){
                try{if(!mutex.WaitOne(0)){using(var e=EventWaitHandle.OpenExisting(RaiseName))e.Set();return;}}
                catch(AbandonedMutexException){}catch(WaitHandleCannotBeOpenedException){return;}
                try{
                    ConfigureNetworking();
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var pet=new Pet(); pet.Show();app.Run();
                } catch(Exception ex){MessageBox.Show("白露暂时无法启动。\n"+ex.GetType().Name+" · 请确认已安装 .NET Framework 4.8。","白露桌宠");}
                finally{mutex.ReleaseMutex();}
            }
        }
    }
    enum Act {Idle,Walk,Hide,Peek,Return,Nap,Rest,Wake}
    enum Perch {None,Taskbar,Chat}
    internal sealed class PetCanvas : FrameworkElement {
        public double Time, Fold, Phase, GestureProgress;
        public Gesture Gesture;
        public bool Lean;
        public PetCanvas(){RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);}
        public Mood Mood;
        public int Direction=1,Edge;
        public bool Walk,Dragging,Nap,Greet;
        internal static void DrawPose(DrawingContext dc,Mood mood,double t,bool walk,int dir,bool nap,bool dragging,bool greet,int edge,double fold,bool lean=false,double phase=0,int pixels=384,Gesture motion=Gesture.None,double progress=0){
            double ratio=1-.26*fold;
            double x=128+edge*105*fold,y=140+(edge==0?117:40)*fold;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,256,280)));
            dc.PushTransform(new TranslateTransform(x-128,y-140));
            dc.PushTransform(new RotateTransform(-edge*90*fold,128,140));
            dc.PushTransform(new ScaleTransform(ratio,ratio,128,140));
            bool animate=motion!=Gesture.None && !walk && !nap && !dragging && !lean && fold==0;
            if(animate)dc.PushTransform(GestureTrack.Pose(motion,progress,dir));
            Dragon.Draw(dc,mood,t,walk,dir,nap,dragging,greet,false,lean,phase,pixels);
            if(animate)dc.Pop();
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        }
        protected override void OnRender(DrawingContext dc){
            dc.PushTransform(new ScaleTransform(ActualWidth/256,ActualHeight/280));
            DrawPose(dc,Mood,Time,Walk,Direction,Nap,Dragging,Greet,Edge,Fold,Lean,Phase,(int)Math.Ceiling(ActualWidth*VisualTreeHelper.GetDpi(this).DpiScaleX*2.25),Gesture,GestureProgress);dc.Pop();
        }
    }
    internal sealed class Pet : Window {
        readonly PetCanvas art=new PetCanvas();
        readonly Random rand=new Random();
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
        readonly DispatcherTimer saveSize=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(350)};
        readonly EventWaitHandle raise=new EventWaitHandle(false,EventResetMode.AutoReset,Entry.RaiseName);
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly SD.Font menuFont=new SD.Font("Microsoft YaHei UI",9.6f);
        readonly SD.Icon icon;
        public Prefs Options;
        public Panel Panel;
        IntPtr hwnd;
        DisplayMap displays;
        bool displayDirty,frameCorrection;
        string homeId;
        Perch perch;
        Point beforeChat;
        Rect frame=Rect.Empty;
        Point feet,goal,down,grab;
        Size pixelSize;
        double last,until,greeting,expressionUntil,lastScreenCheck,startTime,nextFidget;
        GestureTrack gesture;
        double now{get{return watch.Elapsed.TotalSeconds;}}
        bool dragging,pressed,exit,hideAfter,manualHide,manualPerch;
        int destination,BalloonPage=Bailu.Panel.AppearancePage;
        Act mode;
        internal int ScalePercent {get{return PetSizing.Read(Options);}}
        internal int ActivityInterval {get{return Rhythm.Read(Options);}}
        public static readonly string[] Names={"平静","开心","害羞","惊讶","气鼓鼓","委屈","困困","俏皮眨眼","眯眼笑","打哈欠"};
        static readonly string[] Moves={"点头","摇头","左右张望","伸懒腰","原地小跳"};

        public Pet(){
            try{Options=Store.Load<Prefs>("desktop.json",false);}catch{Options=new Prefs();}
            if(Options==null)Options=new Prefs();
            Looks.Load(Options);
            WindowStyle=WindowStyle.None;AllowsTransparency=true;ShowInTaskbar=false;ShowActivated=false;ResizeMode=ResizeMode.NoResize;
            Title="白露 · 桌宠";Topmost=Options.Always;Background=null;Content=art;Cursor=Cursors.Hand;WindowStartupLocation=WindowStartupLocation.Manual;
            Width=PetSizing.Width(ScalePercent);Height=Width*PetSizing.Aspect;
            Left=SystemParameters.WorkArea.Right-Width-60;Top=SystemParameters.WorkArea.Bottom-Height;
            icon=SD.Icon.ExtractAssociatedIcon(Assembly.GetEntryAssembly().Location);
            tray.Text="白露桌宠 · 左键打开主窗口，右键菜单";tray.Icon=icon;tray.ContextMenuStrip=menu;
            menu.Font=menuFont;menu.ShowImageMargin=true;
            menu.Opening+=(s,e)=>{BuildMenu();e.Cancel=false;};
            tray.MouseClick+=TrayClick;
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
                var screen=displays.Find(Options.DisplayId)??(saved.HasValue?displays.AtFeet(saved.Value):displays.Primary);
                OnDisplay(screen,saved??DisplayMap.Home(screen,screen.Fit(ScalePercent)));
                React(Mood.Happy,2.1);
#if !TEST_BUILD
                tray.Visible=true;
#endif
                timer.Tick+=Tick;timer.Interval=TimeSpan.FromMilliseconds(50);timer.Start();
                if(Options.Appearance=="" && !Skin.Present)tray.ShowBalloonTip(5000,"桌宠已就绪","右键 → 外观与活动，可以切换角色或导入其他形象。",Forms.ToolTipIcon.Info);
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
                Idle();
            };
            MouseRightButtonUp+=(s,e)=>{if(!dragging)ShowPetMenu(Desktop.Cursor());};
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
            displays=next;EndGrab();Idle();OnDisplay(Here(),feet);Remember();
        }
        Display Here(){return displays.Find(homeId)??displays.AtFeet(feet);}
        void Paint(Point at,Size size){
            feet=at;pixelSize=size;
            var next=DisplayMap.Frame(at,size);
            if(frame==next)return;
            frame=next;
            Desktop.Place(hwnd,frame);
        }
        void OnDisplay(Display screen,Point at){
            homeId=screen.Id;Size size=screen.Fit(ScalePercent);
            Paint(DisplayMap.Dock(screen,size,at),size);
        }
        public void Save(){saveSize.Stop();try{Store.SavePrefs(Options);}catch{}}
        void Remember(bool defer=false){
            if(!frame.IsEmpty){var saved=perch==Perch.Chat?beforeChat:feet;Options.X=saved.X;Options.Y=saved.Y;Options.PhysicalPosition=true;Options.DisplayId=homeId;}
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
        void TrayClick(object sender,Forms.MouseEventArgs e){
            if(e.Button==Forms.MouseButtons.Left && !exit && displays!=null)ShowPanel(0);
        }
        void ShowPetMenu(Point p){menu.Show(new SD.Point((int)p.X,(int)p.Y));}
        void InitPanel(){if(Panel==null)Panel=new Panel(this);}
        internal void ShowPanel(int page){
            InitPanel();
            Panel.Open(page,Here(),new Point(feet.X,feet.Y-pixelSize.Height/2));
        }
        public void Shutdown(){
            if(exit)return;
            exit=true;timer.Stop();EndGrab();
            Remember();if(Panel!=null)Panel.Stop();tray.Visible=false;tray.Dispose();menu.Dispose();menuFont.Dispose();icon.Dispose();raise.Dispose();
            Dispatcher.BeginInvoke((Action)(()=>Application.Current.Shutdown()));
        }
        void Add(Forms.ToolStripItemCollection list,string label,Action a,bool tick=false){var item=new Forms.ToolStripMenuItem(label){Checked=tick};item.Click+=(s,e)=>a();list.Add(item);}
        static Forms.ToolStripMenuItem Submenu(Forms.ToolStripItemCollection items,string caption,PetMenuRenderer theme){
            var item=new Forms.ToolStripMenuItem(caption);items.Add(item);theme.Apply(item.DropDown);return item;
        }
        void BuildMenu(){
            while(menu.Items.Count>0)menu.Items[0].Dispose();
            var display=displays==null?null:displays.At(Desktop.Cursor());
            var scale=(float)(display==null?Desktop.SystemDpi()/96.0:display.Scale);
            var look=Looks.Current;var portrait=PetMenuPortrait.MakePortrait(look);
            var theme=PetMenuRenderer.For(look,portrait,scale);theme.Apply(menu);
            var items=menu.Items;
            items.Add(new PetMenuPortrait(look,portrait,theme));
            Add(items,"和"+Looks.Name+"聊天…",()=>ShowPanel(Bailu.Panel.ChatPage));Add(items,"账号与连接…",()=>ShowPanel(Bailu.Panel.ConnectionPage));
            items.Add(new Forms.ToolStripSeparator());
            Add(items,"在本屏召回",Recall);Add(items,"出去走走",()=>Go(false));
            Add(items,"趴在任务栏上",()=>Rest(Perch.Taskbar,true),perch==Perch.Taskbar);
            Add(items,"趴在聊天输入框上",()=>Rest(Perch.Chat,true),perch==Perch.Chat);
            var hide=Submenu(items,"躲起来",theme);
            for(int j=-1;j<=1;j++){int side=j;Add(hide.DropDownItems,new[]{"左侧探头","底边探头","右侧探头"}[j+1],()=>HideAt(side,true));}
            Add(items,mode==Act.Nap?"叫醒她":"趴云睡觉",()=>{if(mode==Act.Nap)Wake();else Sleep(true);});
            var face=Submenu(items,"换个表情",theme);
            for(int j=0;j<Names.Length;j++){int k=j;Add(face.DropDownItems,Names[j],()=>Express((Mood)k,k>=(int)Mood.Wink?3.2:8),art.Mood==(Mood)j);}
            var action=Submenu(items,"做个动作",theme);
            for(int j=0;j<Moves.Length;j++){Gesture kind=(Gesture)(j+1);Add(action.DropDownItems,Moves[j],()=>PlayGesture(kind));}
            items.Add(new Forms.ToolStripSeparator());
            var looks=Submenu(items,"换个形象",theme);
            foreach(string key in Looks.All){
                string id=key;if(Looks.Available(id))Add(looks.DropDownItems,Looks.Label(id),()=>Choose(id),Looks.Current==id);
                else if(CommunityArt.Offered(id))Add(looks.DropDownItems,Looks.Label(id)+" · 首次下载…",()=>{ShowPanel(3);Panel.GetCommunityArt(id);});
            }
            Add(looks.DropDownItems,"管理与导入…",()=>ShowPanel(3));
            var size=Submenu(items,"桌宠大小",theme);
            for(int j=0;j<PetSizing.Presets.Length;j++){
                int pct=PetSizing.Presets[j];
                Add(size.DropDownItems,new[]{"迷你","标准","大号","超大"}[j]+" · "+pct+"%",()=>ScaleTo(pct),ScalePercent==pct);
            }
            Add(size.DropDownItems,"自定义大小…",()=>ShowPanel(3));
            Add(items,"自动溜达和躲藏",()=>SetRoam(!Options.Roam),Options.Roam);
            Add(items,"闲时打盹",()=>{Options.Nap=!Options.Nap;if(!Options.Nap && mode==Act.Nap)Idle();Save();},Options.Nap);
            Add(items,"保持置顶",()=>{Topmost=Options.Always=!Options.Always;Save();},Options.Always);
            items.Add(new Forms.ToolStripSeparator());Add(items,"外观与活动…",()=>ShowPanel(Bailu.Panel.AppearancePage));Add(items,"检查更新…",()=>ShowPanel(Bailu.Panel.UpdatePage));Add(items,"退出白露",Shutdown);
        }
        internal void UseImported(CustomSkin skin){Looks.Custom=skin;Choose(Looks.CustomId);}
        internal void Choose(string id){
            if(!Looks.Available(id))return;
            // Switching sprites does not replace the current behavior profile.
            Looks.Current=Options.Appearance=id;Save();
            if(Panel!=null)Panel.RefreshLook();art.InvalidateVisual();
        }
        void ScheduleIdle(){until=now+ActivityInterval;}
        void ScheduleFidget(){nextFidget=now+rand.Next(46,81);}
        internal void SetActivityInterval(int value){
            value=Rhythm.Limit(value);
            if(ActivityInterval==value)return;
            Options.ActivityInterval=value;
            // Restart an idle countdown, but leave an in-progress walk, nap, or perch untouched.
            if(mode==Act.Idle)ScheduleIdle();
            saveSize.Stop();saveSize.Start();
            if(Panel!=null)Panel.SyncPetControls();
        }
        internal void SetRoam(bool enabled){
            if(Options.Roam==enabled)return;
            Options.Roam=enabled;
            if(mode==Act.Idle){ScheduleIdle();ScheduleFidget();}
            Save();if(Panel!=null)Panel.SyncPetControls();
        }
        internal void ScaleTo(int value){
            int percent=PetSizing.Limit(value);
            if(ScalePercent==percent)return;
            EndGrab();Options.SizePercent=percent;
            if(mode==Act.Rest){if(!FollowLedge())Idle();}
            else {Idle();if(displays!=null)OnDisplay(Here(),feet);}
            Remember(true);
            if(Panel!=null)Panel.SyncPetControls();
        }
        void Down(object sender,MouseButtonEventArgs e){
            if(e.ClickCount>=2){
                if(e.ClickCount==2)HandleDoubleClick(ClientApps.Launch);
                e.Handled=true;return;
            }
            if(CaptureMouse())BeginGrab(Desktop.Cursor());
        }
        void HandleDoubleClick(Action<string> launch){
            if(exit || displays==null)return;
            React(Mood.Happy,2);
            if(ClientApps.Read(Options)==DoubleClickAction.Chat){ShowPanel(0);return;}
            try{ClientApps.Dispatch(Options,launch);}
            catch(Notice ex){ShowPanel(3);Panel.ReportClientLaunch(ex.Message);}
            catch(Exception){
                ShowPanel(3);Panel.ReportClientLaunch("无法启动已保存的 "+ClientApps.Name(ClientApps.Read(Options))+" 客户端。请检查安装或重新选择程序。");
            }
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
                Idle();dragging=art.Dragging=true;art.Mood=Mood.Wow;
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
                else if(p.Y>=screen.Work.Bottom-edge && !displays.HasNeighborAt(screen,0,p))Rest(Perch.Taskbar,true);
                return;
            }
            EndGrab();
            if(mode==Act.Peek || mode==Act.Hide){Return();return;}
            if(mode==Act.Nap){Wake();return;}
            if(mode==Act.Wake)return;
            if(mode==Act.Rest){React(Mood.Happy,2);return;}
            Express((Mood)(((int)art.Mood+1)%Names.Length),3.3);
        }

        void Idle(){
            if(perch==Perch.Chat){
                if(Panel!=null)Panel.ReserveLedge(0);
                // Release the ledge where she is, even if the chat was dragged away.
                OnDisplay(Here(),feet);Topmost=Options.Always;
            }
            perch=Perch.None;mode=Act.Idle;art.Lean=art.Nap=art.Walk=false;
            art.Fold=0;art.Mood=Mood.Calm;greeting=expressionUntil=0;gesture.Clear();art.Gesture=Gesture.None;ScheduleIdle();ScheduleFidget();
        }
        internal void React(Mood mood,double duration){
            Idle();Express(mood,duration);
        }
        void Express(Mood mood,double duration){
            if(mode!=Act.Idle)Idle();
            art.Mood=mood;expressionUntil=now+duration;
            greeting=mood==Mood.Happy?now+Math.Min(duration,1.8):0;
        }
        void PlayGesture(Gesture kind){
            if(mode!=Act.Idle)Idle();
            gesture.Start(kind,now);greeting=0;ScheduleFidget();
        }
        void Fidget(){
            int choice=rand.Next(Moves.Length+3);
            if(choice<Moves.Length)PlayGesture((Gesture)(choice+1));
            else {Express((Mood)((int)Mood.Wink+choice-Moves.Length),choice==Moves.Length?1.05:1.75);ScheduleFidget();}
        }
        internal void ChatReaction(Mood mood){
            if(perch==Perch.Chat && mode==Act.Rest){art.Mood=mood;expressionUntil=now+2.7;}
            else if(mode==Act.Idle && Panel!=null && Panel.IsVisible){art.Mood=mood;expressionUntil=now+2.7;}
        }
        void Recall(){
            EndGrab();React(Mood.Happy,2.7);var target=Here();var p=Desktop.Cursor();
            OnDisplay(target,displays.At(p).Id==target.Id?new Point(p.X,p.Y-8*target.Scale):DisplayMap.Home(target,target.Fit(ScalePercent)));
            if(!Topmost){Topmost=true;Topmost=false;}Remember();
        }
        void Sleep(bool manual){Idle();mode=Act.Nap;art.Nap=true;until=manual?Double.PositiveInfinity:now+Rhythm.NapLength(rand);}
        void Wake(){
            if(mode!=Act.Nap)return;
            Idle();mode=Act.Wake;gesture.Start(Gesture.Stretch,now);until=gesture.Ends;art.Mood=Mood.Yawn;
        }
        void FinishWake(){
            Idle();if(!Options.Roam)return;
            var from=Here();var target=Rhythm.Stroll(from,pixelSize,feet,rand,true);
            if((target-feet).Length>2*from.Scale)WalkTo(target,false,0,false);
        }
        void Aim(Point at){goal=at;if(Math.Abs(goal.X-feet.X)>1)art.Direction=goal.X>feet.X?1:-1;}
        void WalkTo(Point at,bool hide,int side,bool manual){
            hideAfter=hide;destination=side;manualHide=manual;mode=Act.Walk;Aim(at);
            gesture.Clear();art.Gesture=Gesture.None;art.Walk=true;art.Phase=Gait.Cycle*.06;
        }
        bool Ledge(Perch place,out Point target,out Size size){
            var d=Here();size=d.Fit(ScalePercent);
            target=DisplayMap.Dock(d,size,new Point(feet.X,d.Work.Bottom));
            if(place==Perch.Taskbar)return true;
            return place==Perch.Chat && Panel!=null && Panel.ChatLedge(d,size,out target,out size);
        }
        bool FollowLedge(){
            Point at;Size size;
            if(!Ledge(perch,out at,out size))return false;
            if(perch==Perch.Chat){
                if(!manualPerch && !Rhythm.Nearby(Here(),Here().Fit(ScalePercent),beforeChat,at))return false;
                Panel.ReserveLedge(size.Width/Here().Scale+4);
                Topmost=Options.Always || Panel.IsActive;
            }
            Paint(at,size);return true;
        }
        void FinishVisit(){
            bool stroll=perch==Perch.Chat && !manualPerch;
            Idle();
            if(!stroll)return;
            var d=Here();
            var delta=DisplayMap.Dock(d,pixelSize,beforeChat)-feet;
            if(delta.Length<8*d.Scale)return;
            double limit=Rhythm.Reach(d,pixelSize);
            if(delta.Length>limit)delta*=limit/delta.Length;
            WalkTo(feet+delta,false,0,false);
        }
        void Settle(){
            if(!FollowLedge()){Idle();return;}
            mode=Act.Rest;art.Walk=false;art.Lean=true;art.Mood=Mood.Calm;
            until=manualPerch?Double.PositiveInfinity:now+rand.Next(28,66);
        }
        bool Rest(Perch place,bool manual){
            if(manual && perch==place){Idle();return true;}
            if(manual && place==Perch.Chat){
                if(Panel==null || !Panel.IsVisible)ShowPanel(0);
                else Panel.Select(0);
                Panel.UpdateLayout();
            }
            Point at;Size size;
            if(!Ledge(place,out at,out size)){
                if(manual)tray.ShowBalloonTip(3000,"白露留在这块屏幕","把聊天输入框放在白露这块屏幕上，再试一次。",Forms.ToolTipIcon.Info);
                return false;
            }
            if(!manual && !Rhythm.Nearby(Here(),pixelSize,feet,at))return false;
            Idle();perch=place;manualPerch=manual;beforeChat=feet;
            var approach=DisplayMap.Dock(Here(),pixelSize,at);
            if((approach-feet).Length>8*Here().Scale)WalkTo(approach,false,0,false);else Settle();
            return true;
        }
        void Go(bool auto){
            Idle();var from=Here();OnDisplay(from,feet);
            if(auto){
                int choice=rand.Next(100);
                if(choice<22 && Panel!=null && Panel.IsActive && Rest(Perch.Chat,false))return;
                if(choice>=22 && choice<35 && from.Work.Bottom-feet.Y<=Rhythm.Reach(from,pixelSize) && Rest(Perch.Taskbar,false))return;
                if(choice>=35 && choice<44){
                    var box=DisplayMap.Frame(feet,pixelSize);double reach=Rhythm.Reach(from,pixelSize);
                    // Only peek when already close to the edge. Never dash all the way across a display.
                    if(box.Left-from.Work.Left<=reach){HideAt(-1,false);return;}
                    if(from.Work.Right-box.Right<=reach){HideAt(1,false);return;}
                }
                if(choice>=91)return;
            }
            WalkTo(Rhythm.Stroll(from,pixelSize,feet,rand),false,0,false);
        }
        void HideAt(int side,bool manual){
            Idle();var from=Here();OnDisplay(from,feet);
            var target=new Point(side==0?feet.X:(side<0?from.Work.Left+pixelSize.Width/2:from.Work.Right-pixelSize.Width/2),side==0?from.Work.Bottom:feet.Y);
            WalkTo(target,true,side,manual);
        }
        void Return(){mode=Act.Return;startTime=now-.46*(1-art.Fold);art.Mood=Mood.Happy;}
        static double Ease(double f){return f*f*(3-2*f);}
        void WalkStep(double t,double dt){
            var screen=Here();
            if(perch==Perch.Chat){
                Point at;Size size;
                if(!Ledge(perch,out at,out size) || (!manualPerch && !Rhythm.Nearby(screen,pixelSize,beforeChat,at))){Idle();return;}
                Aim(DisplayMap.Dock(screen,pixelSize,at));
            }
            var v=goal-feet;
            double speed=Math.Max(47*screen.Scale,Math.Min(105*screen.Scale,pixelSize.Width*.39));
            if(manualHide || (perch!=Perch.None && manualPerch))speed=Math.Max(speed,Math.Min(155*screen.Scale,v.Length*.95));
            double distance=dt*speed;
            art.Phase=Gait.Advance(art.Phase,Math.Min(distance,v.Length),pixelSize.Width);
            if(v.Length>distance+1){v.Normalize();Paint(feet+v*distance,pixelSize);return;}
            Paint(goal,pixelSize);art.Walk=false;
            if(perch!=Perch.None){Settle();return;}
            if(hideAfter){mode=Act.Hide;art.Edge=destination;startTime=t;art.Mood=Mood.Shy;}
            else {Idle();Remember();}
        }
        void Tick(object sender,EventArgs e){
            double t=now,dt=Math.Min(.12,t-last);last=t;art.Time=t;
            RefreshDisplays(t);
            if(raise.WaitOne(0))Recall();
            if(!pressed && !menu.Visible){
                if(mode==Act.Idle){
                    if(t>expressionUntil)art.Mood=Mood.Calm;
                    if(t>=until){
                        if(Options.Nap && (!Options.Roam || rand.Next(100)<14))Sleep(false);
                        else if(Options.Roam)Go(true);
                        else ScheduleIdle();
                    }else if(Options.Roam && t>=nextFidget && t>=expressionUntil && !gesture.Playing(t))Fidget();
                }else if(mode==Act.Walk)WalkStep(t,dt);
                else if(mode==Act.Rest){
                    if(t>expressionUntil)art.Mood=Mood.Calm;
                    if(!FollowLedge())Idle();
                    else if(t>=until)FinishVisit();
                }else if(mode==Act.Hide){art.Fold=Ease(DisplayMap.Clamp((t-startTime)/.46,0,1));
                    if(art.Fold>=1){mode=Act.Peek;art.Mood=Mood.Calm;until=manualHide?double.PositiveInfinity:t+rand.Next(15,33);}}
                else if(mode==Act.Peek && t>=until)Return();
                else if(mode==Act.Return){art.Fold=1-Ease(DisplayMap.Clamp((t-startTime)/.46,0,1));if(art.Fold<=0)React(Mood.Happy,2);}
                else if(mode==Act.Nap && t>=until)Wake();
                else if(mode==Act.Wake && t>=until)FinishWake();
            }
            art.Greet=t<greeting;art.Gesture=gesture.Playing(t)?gesture.Kind:Gesture.None;art.GestureProgress=gesture.Progress(t);
            int delay=mode==Act.Nap?105:mode==Act.Peek?83:mode==Act.Rest?(perch==Perch.Chat?40:80):(mode==Act.Idle&&!dragging&&!art.Greet&&art.Gesture==Gesture.None)?80:33;
            if(timer.Interval.TotalMilliseconds!=delay)timer.Interval=TimeSpan.FromMilliseconds(delay);
            art.InvalidateVisual();
        }
    }
}
