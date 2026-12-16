using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Bailu {
    internal sealed partial class Panel {
        static Path GearIcon(){
            // Outlined gear instead of a font or emoji glyph: stays sharp at any DPI.
            return new Path{Width=18,Height=18,Stretch=Stretch.Uniform,Stroke=Deep,StrokeThickness=1.45,StrokeLineJoin=PenLineJoin.Round,
                IsHitTestVisible=false,Data=Geometry.Parse("M9.5 2 H14.5 L15 5 L17 6.2 L20 5.3 L22.5 9.7 L20.2 11.8 L20.2 14.2 L22.5 16.3 L20 20.7 L17 19.8 L15 21 L14.5 24 H9.5 L9 21 L7 19.8 L4 20.7 L1.5 16.3 L3.8 14.2 L3.8 11.8 L1.5 9.7 L4 5.3 L7 6.2 L9 5 Z M16 13 A4 4 0 1 1 8 13 A4 4 0 1 1 16 13 Z")};
        }
        ContextMenu BuildGearMenu(){
            var menu=new ContextMenu{MinWidth=166,Padding=new Thickness(4),FontFamily=FontFamily,FontSize=13,
                Placement=PlacementMode.Custom,CustomPopupPlacementCallback=(popup,target,offset)=>new[]{
                    new CustomPopupPlacement(new Point(target.Width-popup.Width,target.Height+5),PopupPrimaryAxis.Vertical),
                    new CustomPopupPlacement(new Point(target.Width-popup.Width,-popup.Height-5),PopupPrimaryAxis.Vertical)}};
            AutomationProperties.SetName(menu,"版本更新和使用帮助");
            var updates=new MenuItem{Header="版本更新",Padding=new Thickness(8,6,8,6)};updates.Click+=(s,e)=>Select(UpdatePage);
            var help=new MenuItem{Header="使用教程与帮助",Padding=new Thickness(8,6,8,6)};help.Click+=(s,e)=>Select(HelpPage);
            menu.Items.Add(updates);menu.Items.Add(help);
            return menu;
        }
        FrameworkElement BuildHelp(){
            var wrap=Form();Heading(wrap,"使用教程与帮助","不联网也能阅读。点下面的按钮可直接前往对应设置。");
            Guide(wrap,"01  打开窗口与聊天",
                "左键点通知区域里的桌宠图标打开主窗口；右键点图标或桌宠本人都能打开带头像的菜单。右下角找不到图标时先展开隐藏图标。",
                "在「外观与活动」里设置双击：和桌宠聊天、打开已安装的 ChatGPT、或打开已安装的 DeepSeek。只需选一次，随时可改。关闭主窗口不退出桌宠；要退出请用托盘右键菜单。",
                Button("设置双击动作",()=>Select(AppearancePage)));
            Guide(wrap,"02  调整大小、移动和休息",
                "在「外观与活动」拖动滑杆调整大小（50%～200%）和自动活动间隔（30 秒～15 分钟，默认 4 分钟）。桌宠只会在当前屏幕活动；要换屏，请亲自把她拖过去。",
                "右键可召回、走走、躲起来、趴在任务栏或聊天输入框上，也可换表情、点头、张望或伸懒腰。自动趴靠不保证每次发生，只在附近、同一屏幕。闲时打盹可在右键菜单开关，点击睡着的桌宠可叫醒她；关闭自动溜达后，醒来也不会自动走。",
                Button("调整外观与活动",()=>Select(AppearancePage)));
            Guide(wrap,"03  导入你自己的角色",
                "在「外观与活动」选「导入形象…」。PNG、JPG 单图会沿用你当前的大小、活动和双击设置，并自动获得基本的行走、躲藏、打盹和趴靠动作。原图不变。",
                "ZIP 可提供 stand.png（默认姿势）、walk_0.png / walk_1.png（步态帧）、rest.png（趴靠）和表情图。自带动作帧优先；缺少的动作使用通用动画，不会套用旧角色的图片。移除只清除本机导入的副本。",
                Button("管理形象",()=>Select(AppearancePage)));
            Guide(wrap,"04  登录或连接模型",
                "到「账号与连接」选择服务。DeepSeek 选「登录并聊天」，在官方页面完成登录（登录方式由官网提供），不用填 API Key。ChatGPT 套餐选择官方授权；OpenAI API 或自定义网关才需要相应密钥，网关还要填服务地址。",
                "如果连接失败，先确认服务地址，再检查网络、代理和系统时间。不需要关闭证书验证，也不要把密码或密钥发给别人。",
                Button("打开账号与连接",()=>Select(ConnectionPage)));
            Guide(wrap,"05  检查更新与手动覆盖安装",
                "右上角齿轮 →「版本更新」中可以检查、下载并确认安装；也能开启启动时检查。托盘右键「检查更新…」通往同一页。",
                "如果老版连不上更新服务，先通过托盘右键退出，再打开可信来源的新版 Setup，选择与原来相同的安装位置。一般不用先卸载，设置、导入外观和本机账号资料会保留。个人版请用对应的个人安装包。",
                Button("前往版本更新",()=>Select(UpdatePage)));
            return Scroll(wrap);
        }
        static void Guide(StackPanel wrap,string title,string first,string second,Button link){
            var s=new StackPanel();s.Children.Add(T(title,15,Deep,true));
            s.Children.Add(T(first,13,Ink,false,new Thickness(0,6,0,0)));
            s.Children.Add(T(second,13,Dim,false,new Thickness(0,5,0,0)));
            s.Children.Add(Row(link));var card=Box(s);card.Margin=new Thickness(0,0,0,10);wrap.Children.Add(card);
        }
    }
}
