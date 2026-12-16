using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace Bailu {
    internal sealed partial class Panel : Window {
        internal const int ChatPage=0, ConnectionPage=1, UpdatePage=2, AppearancePage=3, HelpPage=4;
        static readonly int[] NavPages={ChatPage,ConnectionPage,AppearancePage};
        static readonly Brush Ink=C("263144"), Dim=C("58657A"), Subtle=C("707890"), Accent=C("6250A1"), Deep=C("473785"), Frost=C("F0EDFA"), Divider=C("E2E5EF"), Bg=C("F5F6FB"), Paper=Brushes.White, ErrorInk=C("A03750"), Success=C("1E735C");
        readonly Pet pet;
        Book book;
        readonly ContentControl host=new ContentControl();
        readonly Button[] nav=new Button[NavPages.Length];
        readonly FrameworkElement[] sheets=new FrameworkElement[HelpPage+1];
        readonly Button gear;
        readonly ContextMenu gearMenu;
        readonly Image avatar=new Image{Width=54,Height=54,Stretch=Stretch.Uniform};
        TextBlock subtitle;
        CancellationTokenSource busy;
        bool closing;
        int page;
        internal Panel(Pet owner){
            pet=owner; Title="白露桌宠";Width=610;Height=690;MinWidth=470;MinHeight=515;WindowStartupLocation=WindowStartupLocation.Manual;Background=Bg;
            FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");FontSize=13;Foreground=Ink;
            RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.HighQuality);
            Icon=Dragon.GenericIcon();RefreshAvatar();
            try{book=Store.Load<Book>("account.bin",true)??new Book();book.Pin();}catch{book=new Book();}
            var root=new Grid{Background=Bg};root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition());
            var bg=new LinearGradientBrush(Color.FromRgb(235,230,249),Color.FromRgb(234,246,253),18);
            var mast=new Border{Background=bg,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(23,17,23,17)};
            var header=new DockPanel{LastChildFill=true};var badge=new Border{Width=54,Height=54,CornerRadius=new CornerRadius(16),Background=Paper,Child=avatar,ClipToBounds=true};
            DockPanel.SetDock(badge,Dock.Left);header.Children.Add(badge);
            gearMenu=BuildGearMenu();
            gear=Button("",()=>{gearMenu.IsOpen=true;});gear.Width=36;gear.Height=36;gear.Padding=new Thickness(8);
            gear.VerticalAlignment=VerticalAlignment.Top;gear.Margin=new Thickness(9,0,0,0);gear.Foreground=Deep;
            gear.Content=GearIcon();gear.ToolTip="版本更新和使用帮助";AutomationProperties.SetName(gear,"设置菜单：版本更新和使用帮助");
            gearMenu.PlacementTarget=gear;gear.ContextMenu=gearMenu;
            gear.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Down){gearMenu.IsOpen=true;e.Handled=true;}};
            DockPanel.SetDock(gear,Dock.Right);header.Children.Add(gear);
            var v=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            v.Children.Add(T("白露桌宠",24,Ink,true));subtitle=T("BAILU   /   "+Looks.Label(Looks.Current),11,Deep,false,new Thickness(1,3,0,0));v.Children.Add(subtitle);header.Children.Add(v);mast.Child=header;root.Children.Add(mast);
            var bar=new UniformGrid{Columns=nav.Length,Margin=new Thickness(18,14,18,3)};string[] labels={"聊天","账号与连接","外观与活动"};
            for(int i=0;i<nav.Length;i++){int n=NavPages[i];nav[i]=Button(labels[i],()=>Select(n));nav[i].Margin=new Thickness(5,0,5,0);bar.Children.Add(nav[i]);}
            Grid.SetRow(bar,1);root.Children.Add(bar);Grid.SetRow(host,2);root.Children.Add(host);Content=root;
            Closing+=(s,e)=>{gearMenu.IsOpen=false;if(!closing){e.Cancel=true;Hide();}};
        }
        internal void Open(int target,Display screen,Point from){
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Select(target);
            if(!IsVisible){
                // Keep all of the settings (including the scroll viewer) reachable on small high-DPI screens.
                double maxWidth=Math.Max(1,Math.Floor(screen.Work.Width/screen.Scale));
                double maxHeight=Math.Max(1,Math.Floor(screen.Work.Height/screen.Scale));
                MinWidth=Math.Min(470,maxWidth);MinHeight=Math.Min(515,maxHeight);
                if(Width>maxWidth)Width=maxWidth;if(Height>maxHeight)Height=maxHeight;
                var handle=new WindowInteropHelper(this).EnsureHandle();
                Desktop.Move(handle,PanelOrigin(screen,from,Width*screen.Scale,Height*screen.Scale));
                Show();
                Rect actual=Desktop.WindowRect(handle);
                if(!actual.IsEmpty)Desktop.Move(handle,PanelOrigin(screen,from,actual.Width,actual.Height));
            }
            Activate();
        }
        static Point PanelOrigin(Display screen,Point from,double width,double height){
            Rect work=screen.Work;double inset=10*screen.Scale;
            return new Point(DisplayMap.Clamp(from.X+18*screen.Scale,work.Left,work.Right-width-inset),
                DisplayMap.Clamp(from.Y-height*.47,work.Top,work.Bottom-height-inset));
        }
        internal void Select(int target){
            if(target<ChatPage || target>HelpPage)throw new ArgumentOutOfRangeException("target");
            page=target;
            if(page==ChatPage && book.Active==Book.DeepSeekWeb)host.Content=DeepSeekChat();
            else{
                if(sheets[page]==null)sheets[page]=BuildSheet(page);
                host.Content=sheets[page];
            }
            for(int i=0;i<nav.Length;i++){bool selected=NavPages[i]==page;nav[i].Background=selected?Accent:Paper;nav[i].Foreground=selected?Paper:Ink;nav[i].BorderBrush=selected?Accent:Divider;}
            bool utility=page==UpdatePage || page==HelpPage;gear.Background=utility?Frost:Paper;gear.BorderBrush=utility?Accent:Divider;
            if(page==ChatPage)RefreshChat();if(page==ConnectionPage)AccountHint();
        }
        FrameworkElement BuildSheet(int target){
            switch(target){
                case ChatPage:return BuildChat();case ConnectionPage:return BuildConnect();case UpdatePage:return BuildUpdate();
                case AppearancePage:return BuildSkin();case HelpPage:return BuildHelp();
                default:throw new ArgumentOutOfRangeException("target");
            }
        }
        internal void RefreshAvatar(){avatar.Source=Dragon.Render(144,Mood.Calm,true);}
        internal void RefreshLook(){
            RefreshAvatar();subtitle.Text="BAILU   /   "+Looks.Label(Looks.Current);RefreshChat();
            if(skinState!=null)SkinHint();
        }
        internal void Stop(){closing=true;if(busy!=null)busy.Cancel();ReleaseDeepSeek();Close();}
        async Task Run(TextBlock status,string wait,Func<CancellationToken,Task> work,int timeout=95000){
            if(busy!=null){Say(status,"正在处理另一项操作。可先点「取消」再重试。",ErrorInk);return;}
            using(var cts=new CancellationTokenSource(timeout)){
                busy=cts;Say(status,wait);UseBusy(true);
                try{await work(cts.Token);}
                catch(Exception e){if(!closing)Say(status,cts.IsCancellationRequested?"操作已取消或超时。":Net.Error(e),ErrorInk);}
                finally{busy=null;UseBusy(false);}
            }
        }
        void Cancel(){if(busy!=null)busy.Cancel();}
        readonly List<Button> operationButtons=new List<Button>(), cancelButtons=new List<Button>();
        readonly List<Control> editable=new List<Control>();
        void LockFields(params Control[] fields){foreach(var field in fields){editable.Add(field);field.IsEnabled=busy==null;}}
        void UseBusy(bool running){foreach(var b in operationButtons)b.IsEnabled=!running;foreach(var b in cancelButtons)b.IsEnabled=running; foreach(var f in editable)f.IsEnabled=!running;}
        Button Op(string label,Action a,bool hot=false){var b=Button(label,a,hot);b.IsEnabled=busy==null;operationButtons.Add(b);return b;}
        Button StopButton(){var b=Button("取消",Cancel);b.IsEnabled=busy!=null;cancelButtons.Add(b);return b;}
        static Brush C(string h){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+h));b.Freeze();return b;}
        static TextBlock T(string text,double size=13,Brush color=null,bool strong=false,Thickness? margin=null){return new TextBlock{Text=text,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,Foreground=color??Ink,Margin=margin??new Thickness(0),TextWrapping=TextWrapping.Wrap,LineHeight=size*1.53};}
        static void Say(TextBlock t,string text,Brush b=null){if(t!=null){t.Text=text;t.Foreground=b??Dim;}}
        static Border Box(UIElement inside,Brush color=null,Thickness? padding=null){return new Border{Child=inside,Background=color??Paper,BorderBrush=Divider,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(11),Padding=padding??new Thickness(16,13,16,13),SnapsToDevicePixels=true};}

        static Button Button(string label,Action a,bool hot=false){
            var b=new Button{Content=label,MinHeight=34,Padding=new Thickness(11,6,11,7),FontWeight=FontWeights.SemiBold,Cursor=Cursors.Hand,Foreground=hot?Paper:Ink,Background=hot?Accent:Paper,BorderBrush=hot?Accent:Divider,BorderThickness=new Thickness(1),Template=ButtonTemplate};
            b.Click+=(s,e)=>a();return b;
        }
        static readonly ControlTemplate ButtonTemplate=MakeButton();
        static ControlTemplate MakeButton(){
            var t=new ControlTemplate(typeof(Button));var b=new FrameworkElementFactory(typeof(Border));b.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
            b.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));b.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));b.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));b.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
            var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);cp.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);b.AppendChild(cp);t.VisualTree=b;
            var hover=new Trigger{Property=IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(OpacityProperty,.84));t.Triggers.Add(hover);
            var disabled=new Trigger{Property=IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(OpacityProperty,.40));t.Triggers.Add(disabled);return t;
        }
        static TextBox Field(string text=""){return new TextBox{Text=text,MinHeight=35,Padding=new Thickness(9,6,9,6),Foreground=Ink,Background=Paper,BorderBrush=Divider,BorderThickness=new Thickness(1),VerticalContentAlignment=VerticalAlignment.Center};}
        static WrapPanel Row(params UIElement[] children){var v=new WrapPanel{Margin=new Thickness(0,11,0,0)};foreach(var child in children){var element=child as FrameworkElement;if(element!=null)element.Margin=new Thickness(0,0,7,6);v.Children.Add(child);}return v;}
        static StackPanel Form(){return new StackPanel{Margin=new Thickness(23,15,23,18)};}
        static FrameworkElement Scroll(UIElement e){return new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=e};}
        static void Heading(StackPanel s,string title,string caption){s.Children.Add(T(title,20,Ink,true));s.Children.Add(T(caption,12,Dim,false,new Thickness(0,4,0,14)));}
        static void Labeled(StackPanel s,string label,UIElement area){s.Children.Add(T(label,12,Ink,true,new Thickness(0,9,0,4)));s.Children.Add(area);}

    }
}
