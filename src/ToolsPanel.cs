using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Bailu {
    internal sealed partial class Panel {
        TextBox repository;
        CheckBox onLaunch;
        TextBlock updateState,skinState;
        Button install;
        Slider petScale;
        TextBlock petScaleValue;
        CheckBox crossDisplays;
        Package staged;
        FrameworkElement BuildUpdate(){
            var wrap=Form();Heading(wrap,"版本更新","检查你指定的 GitHub 仓库 · 只读取正式 Release。");
            var s=new StackPanel();wrap.Children.Add(Box(s));s.Children.Add(T("当前版本  v"+Store.Release,16,Deep,true));
            repository=Field(pet.Options.Repository);repository.MaxLength=200;Labeled(s,"公开仓库地址（owner/repo）",repository);
            onLaunch=new CheckBox{Content="启动时检查；发现新版本后自动下载",IsChecked=pet.Options.CheckStartup,Foreground=Ink,Margin=new Thickness(0,12,0,0)};s.Children.Add(onLaunch);LockFields(repository,onLaunch);
            s.Children.Add(Row(Op("检查并下载",CheckUpdate,true),Op("保存设置",SaveUpdates),StopButton()));
            updateState=T("",12,Dim,false,new Thickness(0,5,0,0));s.Children.Add(updateState);
            install=Op("安装已下载的版本",Install,true);var action=Row(install);s.Children.Add(action);MarkReady();
            wrap.Children.Add(T("下载完会校验 SHA-256。只有你确认后才会启动 Windows Installer。不使用 GitHub 登录或你的模型密钥。新版覆盖安装保留凭据、桌宠设置和皮肤。",12,Dim,false,new Thickness(1,14,0,0)));
            return Scroll(wrap);
        }
        string SaveUpdatePrefs(){
            string repo=repository.Text.Trim();if(repo!="")repo=Updates.Repo(repo);
            if(repo!=pet.Options.Repository)staged=null;
            pet.Options.Repository=repo;pet.Options.CheckStartup=repo!="" && onLaunch.IsChecked==true;pet.Save();
            repository.Text=repo;onLaunch.IsChecked=pet.Options.CheckStartup;return repo;
        }
        void SaveUpdates(){try{SaveUpdatePrefs();MarkReady();if(staged==null)Say(updateState,"更新设置已保存。",Success);}catch(Exception ex){Say(updateState,Net.Error(ex),ErrorInk);}}
        async void CheckUpdate(){await Run(updateState,"正在检查 Release 并校验下载…",async ct=>{
            var repo=SaveUpdatePrefs();if(repo=="")throw new Notice("请填要检查的 GitHub 仓库。");
            var p=await Updates.Check(repo,ct);Ready(p);if(p==null)Say(updateState,"已是最新正式版。",Success);
        });}
        internal void Ready(Package p){staged=p;MarkReady();}
        void MarkReady(){if(install==null)return;install.Visibility=staged!=null?Visibility.Visible:Visibility.Collapsed;if(staged!=null)Say(updateState,"新版 v"+staged.Version+" 已下载并校验，等待安装。",Success);}
        void Install(){
            var p=staged;if(p==null)return;
            if(MessageBox.Show(this,"先退出白露，再启动 v"+p.Version+" 的安装程序？","白露桌宠",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{p.Start();pet.Shutdown();}catch(Exception ex){Say(updateState,Net.Error(ex),ErrorInk);}
        }
        internal void SyncPetControls(){
            if(petScale==null)return;
            petScaleValue.Text=pet.ScalePercent+"%";petScale.Value=pet.ScalePercent;
            crossDisplays.IsChecked=pet.Options.CrossDisplays;
        }
        FrameworkElement BuildSkin(){
            var wrap=Form();Heading(wrap,"外观与活动","调整桌宠大小、跨屏散步和原版皮肤。");
            var motion=new StackPanel();wrap.Children.Add(Box(motion));
            var sizeHeading=new DockPanel{LastChildFill=true};
            petScaleValue=T("",15,Deep,true);DockPanel.SetDock(petScaleValue,Dock.Right);sizeHeading.Children.Add(petScaleValue);
            sizeHeading.Children.Add(T("桌宠大小",15,Ink,true));motion.Children.Add(sizeHeading);
            petScale=new Slider{Minimum=PetSizing.Min,Maximum=PetSizing.Max,TickFrequency=1,IsSnapToTickEnabled=true,
                SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true,Margin=new Thickness(0,9,0,0)};
            AutomationProperties.SetName(petScale,"桌宠大小（百分比）");motion.Children.Add(petScale);
            var scaleCaption=new DockPanel{LastChildFill=true};var maximum=T("200%",11,Dim);
            DockPanel.SetDock(maximum,Dock.Right);scaleCaption.Children.Add(maximum);scaleCaption.Children.Add(T("50% · 拖动滑杆实时调整",11,Dim));motion.Children.Add(scaleCaption);
            crossDisplays=new CheckBox{Content="允许跨屏散步",Foreground=Ink,Margin=new Thickness(0,13,0,0)};
            motion.Children.Add(crossDisplays);
            motion.Children.Add(T("使用 Windows 扩展显示后，可以拖过屏幕接缝，也可以右键选择目标显示器。",12,Dim,false,new Thickness(0,5,0,0)));
            SyncPetControls();
            petScale.ValueChanged+=(sender,e)=>pet.ScaleTo((int)Math.Round(e.NewValue));
            crossDisplays.Checked+=(sender,e)=>pet.SetCrossDisplays(true);crossDisplays.Unchecked+=(sender,e)=>pet.SetCrossDisplays(false);

            var s=new StackPanel();var skin=Box(s);skin.Margin=new Thickness(0,10,0,0);wrap.Children.Add(skin);
            s.Children.Add(T("小龙女皮肤",15,Ink,true,new Thickness(0,0,0,8)));
            var p=new CheckBox{Content="淡化翼、尾和服饰的紫色（保留眼睛颜色）",IsChecked=pet.Options.Muted,Foreground=Ink};s.Children.Add(p);
            p.Checked+=SkinTone;p.Unchecked+=SkinTone;
            s.Children.Add(Row(Op("从原项目下载",DownloadSkin,true),Op("导入离线皮肤 ZIP…",ImportSkin),StopButton()));
            skinState=T("",12,Dim,false,new Thickness(0,5,0,0));s.Children.Add(skinState);SkinHint();
            wrap.Children.Add(T("公开安装包只含原创云朵；原版立绘由社区创作，仅限个人非商业使用。下载由你手动触发，获取 7 张固定版本的 PNG，不会运行原项目程序。",12,Dim,false,new Thickness(1,15,0,0)));
            wrap.Children.Add(Row(Button("查看原项目美术许可 ↗",()=>Link(Skin.LicenseUrl))));
            return Scroll(wrap);
        }
        void SkinTone(object sender,RoutedEventArgs e){pet.Options.Muted=Skin.Muted=((CheckBox)sender).IsChecked==true;pet.Save();RefreshAvatar();}
        void SkinHint(){Say(skinState,Skin.Present?"已启用原版小龙女。右键桌宠可切换表情。":"当前是云朵外观。下载或导入一次即可使用小龙女。",Skin.Present?Success:Dim);}
        void ApplySkin(byte[][] files){Skin.Use(files);RefreshAvatar();pet.React(Mood.Happy,2.6);SkinHint();}
        async void DownloadSkin(){
            if(MessageBox.Show(this,"将直接从原项目下载透明立绘。请仅作个人非商业使用。继续吗？","小龙女外观",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
            await Run(skinState,"正在下载并校验七张立绘…",async ct=>ApplySkin(await Skin.Download(ct)));
        }
        void ImportSkin(){
            var dialog=new OpenFileDialog{Filter="原版皮肤 ZIP (*.zip)|*.zip",Title="选择 reference-skin.zip",CheckFileExists=true};if(dialog.ShowDialog(this)!=true)return;
            try{ApplySkin(Skin.Import(dialog.FileName));}catch(Exception ex){Say(skinState,Net.Error(ex),ErrorInk);}
        }
    }
}
