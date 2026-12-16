using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Bailu {
    internal sealed partial class Panel {
        readonly List<Line> history=new List<Line>();
        TextBlock chatRoute,chatState,chatIntro,chatTitle;
        Button manageUsage;
        StackPanel chatBubbles;
        ScrollViewer transcript;
        TextBox composer;
        Border log;
        internal void ReserveLedge(double dip){
            if(log!=null && Math.Abs(log.Margin.Right-dip)>.5){
                log.Margin=new Thickness(0,0,dip,0);
                if(transcript.VerticalOffset>=transcript.ScrollableHeight-1)transcript.ScrollToEnd();
            }
        }
        // This is our own textbox. No desktop capture or inspection of other applications.
        internal bool ChatLedge(Display home,Size normal,out Point at,out Size size){
            at=new Point();size=normal;
            if(closing || !IsVisible || WindowState==WindowState.Minimized || page!=0 || composer==null || !composer.IsVisible || !composer.IsLoaded || composer.ActualWidth<1 || log.ActualHeight<1)return false;
            Point left=composer.PointToScreen(new Point()),right=composer.PointToScreen(new Point(composer.ActualWidth,0));
            Point center=PointToScreen(new Point(ActualWidth/2,ActualHeight/2));
            if(!home.Bounds.Contains(center) || left.X<home.Work.Left || right.X>home.Work.Right || right.Y>home.Work.Bottom || right.Y<=home.Work.Top)return false;
            double cap=Math.Min((right.X-left.X)*.36,Math.Min(192*home.Scale,log.ActualHeight*home.Scale/.73));
            cap=Math.Min(cap,(right.Y-home.Work.Top)/PetSizing.Aspect);
            if(cap<75*home.Scale)return false;
            double w=Math.Floor(Math.Min(normal.Width,cap));size=new Size(w,Math.Round(w*PetSizing.Aspect));
            at=new Point(Math.Round(right.X-w/2),Math.Round(right.Y));
            return home.Work.Contains(DisplayMap.Frame(at,size));
        }
        FrameworkElement BuildChat(){
            var grid=new Grid{Margin=new Thickness(23,15,23,17)};
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition());grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var head=new StackPanel();var line=new DockPanel{LastChildFill=true};
            var connect=Button("连接设置",()=>Select(1));DockPanel.SetDock(connect,Dock.Right);line.Children.Add(connect);
            manageUsage=Button("管理套餐用量 ↗",()=>Link("https://chatgpt.com/settings/usage"));manageUsage.Margin=new Thickness(0,0,7,0);DockPanel.SetDock(manageUsage,Dock.Right);line.Children.Add(manageUsage);
            chatTitle=T("",20,Ink,true);chatTitle.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(chatTitle);head.Children.Add(line);
            chatRoute=T("",12,Deep,false,new Thickness(0,6,0,11));head.Children.Add(chatRoute);grid.Children.Add(head);
            chatBubbles=new StackPanel();chatIntro=T("",13,Deep);
            chatBubbles.Children.Add(Box(chatIntro,Frost));
            transcript=new ScrollViewer{Content=chatBubbles,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(11)};
            log=Box(transcript,Paper,new Thickness(0));Grid.SetRow(log,1);grid.Children.Add(log);
            var bottom=new StackPanel{Margin=new Thickness(0,10,0,0)};composer=Field();composer.MinHeight=61;composer.MaxHeight=104;composer.AcceptsReturn=true;composer.TextWrapping=TextWrapping.Wrap;composer.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;composer.MaxLength=12000;
            composer.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Send();}};
            bottom.Children.Add(composer);
            var commands=new DockPanel{LastChildFill=true,Margin=new Thickness(0,8,0,0)};
            var send=Op("发送  ·  Ctrl+Enter",Send,true);DockPanel.SetDock(send,Dock.Right);commands.Children.Add(send);
            var tools=Row(Op("清空对话",ResetChat),StopButton());tools.Margin=new Thickness(0,0,0,0);commands.Children.Add(tools);bottom.Children.Add(commands);
            chatState=T("",12,Dim,false,new Thickness(0,5,0,0));bottom.Children.Add(chatState);
            bottom.Children.Add(T("对话仅在这次运行时保留；内容会发送给当前所选服务。",11,Subtle,false,new Thickness(0,6,0,0)));
            Grid.SetRow(bottom,2);grid.Children.Add(bottom);RefreshChat();return grid;
        }
        void RefreshChat(){
            if(chatRoute==null || book.Active==Book.DeepSeekWeb)return;
            chatTitle.Text="和"+Looks.Name+"聊聊";
            chatIntro.Text="你好呀，我是"+Looks.Name+"。双击桌上的我，就能回到这里。\n连接一个模型后，我们就能聊天。";
            int id=book.Active;var p=book.Get(id);
            string src=Services[id]+(id==2 && p.Base!=""?" · "+new Uri(p.Base).Host:"");
            manageUsage.Visibility=id==0?Visibility.Visible:Visibility.Collapsed;
            if(id==0)src=book.Chat.Access.Length>0?"正在使用 ChatGPT 套餐":"ChatGPT 套餐（尚未登录）";
            Say(chatRoute,src+"   /   "+(p.Model==""?"尚未选择模型":p.Model),Deep);
        }
        void ResetChat(){history.Clear();if(chatBubbles!=null){while(chatBubbles.Children.Count>1)chatBubbles.Children.RemoveAt(1);Say(chatState,"");}}
        TextBox Bubble(string speaker,string text,bool user){
            var group=new StackPanel();group.Children.Add(T(speaker,11,user?Deep:Dim,true,new Thickness(2,0,2,4)));
            var tb=new TextBox{Text=text,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(1,0,1,0),TextWrapping=TextWrapping.Wrap,IsReadOnly=true,IsReadOnlyCaretVisible=true,Foreground=Ink,FontSize=13,FontFamily=FontFamily,AcceptsReturn=true};
            group.Children.Add(tb);var box=Box(group,user?Frost:C("F5F8FD"),new Thickness(12,8,12,9));box.Margin=new Thickness(user?26:0,9,user?0:26,0);chatBubbles.Children.Add(box);transcript.ScrollToEnd();return tb;
        }
        async void Send(){
            if(busy!=null || book.Active==Book.DeepSeekWeb)return;string prompt=composer.Text.Trim();if(prompt==""){Say(chatState,"先写一条消息吧。");composer.Focus();return;}
            int id=book.Active;
            if(book.Get(id).Model==""){Say(chatState,"请先配置账号与模型，测试成功后再发送。",ErrorInk);Select(1);return;}
            var display=MessageDraft(prompt);int bubbleAt=chatBubbles.Children.Count-1;
            bool complete=false;
            await Run(chatState,"正在等"+Looks.Name+"回复…",async ct=>{
                var request=Recent(prompt);
                string reply=await Net.Reply(book,id,request,chunk=>Dispatcher.BeginInvoke((Action)(()=>{
                    if(!closing && !complete && display.IsLoaded && display.Text.Length<13000){if(display.Text=="正在等待回复…")display.Text="";display.AppendText(chunk);transcript.ScrollToEnd();}
                }),System.Windows.Threading.DispatcherPriority.Normal),ct);
                complete=true;history.Add(new Line("user",prompt));history.Add(new Line("assistant",reply));while(history.Count>20)history.RemoveRange(0,2);
                display.Text=reply;Say(chatState,"已收到回复。",Success);pet.ChatReaction(Mood.Happy);transcript.ScrollToEnd();
            });
            complete=true;
            if(chatState.Foreground==ErrorInk){
                if(chatBubbles.Children.Count>bubbleAt) {chatBubbles.Children.RemoveAt(bubbleAt);if(bubbleAt>0)chatBubbles.Children.RemoveAt(bubbleAt-1);}
                if(String.IsNullOrWhiteSpace(composer.Text))composer.Text=prompt;pet.ChatReaction(Mood.Tears);
            }
        }
        TextBox MessageDraft(string prompt){composer.Clear();Bubble("你",prompt,true);return Bubble(Looks.Name,"正在等待回复…",false);}

        List<Line> Recent(string prompt){
            int count=prompt.Length;int from=history.Count;
            while(from>=2 && count+history[from-1].content.Length+history[from-2].content.Length<=30000){count+=history[from-1].content.Length+history[from-2].content.Length;from-=2;}
            var req=history.GetRange(from,history.Count-from);req.Add(new Line("user",prompt));return req;
        }
    }
}
