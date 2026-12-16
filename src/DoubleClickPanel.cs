using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Bailu {
    internal sealed partial class Panel {
        ComboBox doubleClickAction,installedClients;
        StackPanel clientControls;
        TextBlock clientState;
        FrameworkElement BuildDoubleClick(){
            var card=new StackPanel();
            card.Children.Add(T("双击桌宠",15,Ink,true));
            doubleClickAction=new ComboBox{MinHeight=33,Margin=new Thickness(0,7,0,0),SelectedIndex=-1,
                ItemsSource=new[]{"打开桌宠内聊天","打开本机 ChatGPT 客户端","打开本机 DeepSeek 客户端"}};
            AutomationProperties.SetName(doubleClickAction,"双击桌宠时执行");
            card.Children.Add(doubleClickAction);
            clientState=T("",12,Dim,false,new Thickness(0,6,0,0));card.Children.Add(clientState);
            clientControls=new StackPanel();card.Children.Add(clientControls);
            clientControls.Children.Add(Row(Button("从已安装应用选择…",FindClients),Button("选择 .exe…",PickClientExe)));
            installedClients=new ComboBox{MinHeight=33,Margin=new Thickness(0,0,0,4),DisplayMemberPath="Label",MaxDropDownHeight=230};
            AutomationProperties.SetName(installedClients,"Microsoft Store 客户端");
            clientControls.Children.Add(installedClients);
            installedClients.SelectionChanged+=(sender,e)=>{var app=installedClients.SelectedItem as InstalledClient;if(app!=null)SaveClient(ClientApps.Read(pet.Options),app.Id);};
            doubleClickAction.SelectedIndex=(int)ClientApps.Read(pet.Options);
            doubleClickAction.SelectionChanged+=(sender,e)=>SaveClickAction();
            RefreshClickAction();
            var b=Box(card);b.Margin=new Thickness(0,0,0,10);return b;
        }
        void SaveClickAction(){
            int next=doubleClickAction.SelectedIndex,previous=pet.Options.DoubleClick;
            if(next<0 || next>2 || next==(int)ClientApps.Read(pet.Options))return;
            pet.Options.DoubleClick=next;
            try{Store.SavePrefs(pet.Options);RefreshClickAction();}
            catch(Exception){
                pet.Options.DoubleClick=previous;doubleClickAction.SelectedIndex=(int)ClientApps.Read(pet.Options);
                Say(clientState,"没能保存双击设置。请检查本机存储权限后重试。",ErrorInk);
            }
        }
        void RefreshClickAction(){
            var action=ClientApps.Read(pet.Options);
            doubleClickAction.SelectedIndex=(int)action;
            installedClients.IsDropDownOpen=false;installedClients.ItemsSource=null;installedClients.Visibility=Visibility.Collapsed;
            clientControls.Visibility=action==DoubleClickAction.Chat?Visibility.Collapsed:Visibility.Visible;
            string target=ClientApps.Target(pet.Options,action);
            clientState.ToolTip=target.Length>0?target:null;
            if(action==DoubleClickAction.Chat)Say(clientState,"选择会自动保存，以后可在这里更改。托盘左键始终打开白露主界面。");
            else if(target.Length==0)Say(clientState,"还没设置 "+ClientApps.Name(action)+" 客户端。选一次，下次双击直接打开，不会跳到网页。");
            else Say(clientState,"已记住本机 "+ClientApps.Name(action)+" 客户端：\n"+target,Success);
        }
        void FindClients(){
            var action=ClientApps.Read(pet.Options);
            if(action==DoubleClickAction.Chat)return;
            try{
                var apps=ClientApps.Find(action);
                if(apps.Length==0){Say(clientState,"未找到匹配的 "+ClientApps.Name(action)+" 应用。若已安装普通桌面版，可手动选择它的 .exe。",ErrorInk);return;}
                installedClients.ItemsSource=apps;installedClients.Visibility=Visibility.Visible;installedClients.IsDropDownOpen=true;
            }catch(Exception){Say(clientState,"无法读取已安装应用。若已安装普通桌面版，可手动选择它的 .exe。",ErrorInk);}
        }
        void PickClientExe(){
            var action=ClientApps.Read(pet.Options);
            if(action==DoubleClickAction.Chat)return;
            var dialog=new OpenFileDialog{Title="选择要启动的 "+ClientApps.Name(action)+" 客户端",Filter="Windows 应用程序 (*.exe)|*.exe",CheckFileExists=true,DereferenceLinks=true};
            if(dialog.ShowDialog(this)==true)SaveClient(action,dialog.FileName);
        }
        void SaveClient(DoubleClickAction action,string target){
            if(action==DoubleClickAction.Chat)return;
            var previous=ClientApps.Target(pet.Options,action);
            try{ClientApps.SetTarget(pet.Options,action,ClientApps.Validate(target));Store.SavePrefs(pet.Options);RefreshClickAction();}
            catch(Notice ex){Say(clientState,ex.Message,ErrorInk);}
            catch(Exception){ClientApps.SetTarget(pet.Options,action,previous);Say(clientState,"未保存客户端设置。请检查权限或重新选择。",ErrorInk);}
        }
        internal void ReportClientLaunch(string message){
            RefreshClickAction();
            Say(clientState,message,ErrorInk);
            var view=sheets[3] as ScrollViewer;if(view!=null)view.ScrollToTop();
        }
    }
}
