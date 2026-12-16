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
        Slider petScale,activityInterval;
        TextBlock petScaleValue,activityIntervalValue;
        CheckBox roam;
        CheckBox tone;
        System.Windows.Controls.Primitives.UniformGrid choices;
        Button removeCustom;
        Package staged;
        FrameworkElement BuildUpdate(){
            var wrap=Form();Heading(wrap,"版本更新","检查你指定的 GitHub 仓库 · 只读取正式 Release。");
            var s=new StackPanel();wrap.Children.Add(Box(s));s.Children.Add(T("当前版本  v"+Store.Release,16,Deep,true));
            repository=Field(pet.Options.Repository);repository.MaxLength=200;Labeled(s,"公开仓库地址（owner/repo）",repository);
            onLaunch=new CheckBox{Content="启动时检查；发现新版本后自动下载",IsChecked=pet.Options.CheckStartup,Foreground=Ink,Margin=new Thickness(0,12,0,0)};s.Children.Add(onLaunch);LockFields(repository,onLaunch);
            s.Children.Add(Row(Op("检查并下载",CheckUpdate,true),Op("保存设置",SaveUpdates),StopButton()));
            updateState=T("",12,Dim,false,new Thickness(0,5,0,0));s.Children.Add(updateState);
            install=Op("安装已下载的版本",Install,true);var action=Row(install);s.Children.Add(action);MarkReady();
            wrap.Children.Add(T("下载完会校验 SHA-256。只有你确认后才会启动 Windows Installer。不使用 GitHub 登录或你的模型密钥。升级保留账号、设置和自定义形象。",12,Dim,false,new Thickness(1,14,0,0)));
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
            if(activityInterval!=null){
                activityIntervalValue.Text=Rhythm.Label(pet.ActivityInterval);activityInterval.Value=pet.ActivityInterval;
                roam.IsChecked=pet.Options.Roam;
            }
        }
        FrameworkElement BuildSkin(){
            var wrap=Form();Heading(wrap,"外观与活动","切换形象不会更换聊天账号。按住桌宠拖动，才能换到另一块屏幕。");
            wrap.Children.Add(BuildDoubleClick());
            var motion=new StackPanel();wrap.Children.Add(Box(motion));
            var sizeHeading=new DockPanel{LastChildFill=true};
            petScaleValue=T("",15,Deep,true);DockPanel.SetDock(petScaleValue,Dock.Right);sizeHeading.Children.Add(petScaleValue);
            sizeHeading.Children.Add(T("桌宠大小",15,Ink,true));motion.Children.Add(sizeHeading);
            petScale=new Slider{Minimum=PetSizing.Min,Maximum=PetSizing.Max,TickFrequency=1,IsSnapToTickEnabled=true,
                SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true,Margin=new Thickness(0,9,0,0)};
            AutomationProperties.SetName(petScale,"桌宠大小（百分比）");motion.Children.Add(petScale);
            var scaleCaption=new DockPanel{LastChildFill=true};var maximum=T("200%",11,Dim);
            DockPanel.SetDock(maximum,Dock.Right);scaleCaption.Children.Add(maximum);scaleCaption.Children.Add(T("50% · 拖动滑杆实时调整",11,Dim));motion.Children.Add(scaleCaption);
            var frequency=new DockPanel{LastChildFill=true,Margin=new Thickness(0,14,0,0)};
            activityIntervalValue=T("",15,Deep,true);DockPanel.SetDock(activityIntervalValue,Dock.Right);frequency.Children.Add(activityIntervalValue);
            frequency.Children.Add(T("自动活动间隔",15,Ink,true));motion.Children.Add(frequency);
            activityInterval=new Slider{Minimum=Rhythm.MinPause,Maximum=Rhythm.MaxPause,TickFrequency=15,IsSnapToTickEnabled=true,
                SmallChange=15,LargeChange=60,IsMoveToPointEnabled=true,Margin=new Thickness(0,9,0,0)};
            AutomationProperties.SetName(activityInterval,"自动活动间隔（秒）");motion.Children.Add(activityInterval);
            var intervalCaption=new DockPanel{LastChildFill=true};var slow=T("15 分钟",11,Dim);
            DockPanel.SetDock(slow,Dock.Right);intervalCaption.Children.Add(slow);intervalCaption.Children.Add(T("30 秒",11,Dim));motion.Children.Add(intervalCaption);
            roam=new CheckBox{Content="自动溜达和躲藏",Foreground=Ink,Margin=new Thickness(0,9,0,0)};motion.Children.Add(roam);
            motion.Children.Add(T("休息够了才随机决定走几步、趴一会儿或不动。只在这块屏幕活动。",12,Dim,false,new Thickness(0,6,0,0)));
            SyncPetControls();
            petScale.ValueChanged+=(sender,e)=>pet.ScaleTo((int)Math.Round(e.NewValue));
            activityInterval.ValueChanged+=(sender,e)=>{pet.SetActivityInterval((int)Math.Round(e.NewValue));activityIntervalValue.Text=Rhythm.Label(pet.ActivityInterval);};
            roam.Checked+=(sender,e)=>pet.SetRoam(true);roam.Unchecked+=(sender,e)=>pet.SetRoam(false);

            var s=new StackPanel();var skin=Box(s);skin.Margin=new Thickness(0,0,0,10);wrap.Children.Insert(2,skin);
            s.Children.Add(T("桌宠形象",15,Ink,true));
            choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,8,-6,0)};s.Children.Add(choices);
            skinState=T("",12,Dim,false,new Thickness(0,7,0,0));s.Children.Add(skinState);
            tone=new CheckBox{Content="淡化龙翼、尾巴和服饰的紫色，保留眼睛颜色",IsChecked=pet.Options.Muted,Foreground=Ink,Margin=new Thickness(0,7,0,0)};s.Children.Add(tone);
            tone.Checked+=SkinTone;tone.Unchecked+=SkinTone;
            removeCustom=Op("移除导入",DeleteCustom);
            s.Children.Add(Row(Op("导入形象…",ImportCustom,true),Op("恢复默认",()=>SelectLook(Looks.Default)),removeCustom,StopButton()));
            s.Children.Add(T("支持 PNG、JPG 单图或 ZIP 动作包。导入会沿用当前大小、活动与双击设置；没带动作帧时也可以走动、躲藏、趴靠和打盹。形象仅保存在这台电脑。",12,Dim));
            if(!Skin.Embedded){
                s.Children.Add(T("小龙女和女仆装首次选用时从原项目获取，之后可离线使用。仅限个人非商业使用。",12,Dim,false,new Thickness(0,8,0,0)));
                s.Children.Add(Row(Op("导入小龙女 ZIP…",ImportSkin),Op("临时载入饭盆头",()=>DownloadWhale(Looks.BasinId))));
            }
            SkinHint();
            wrap.Children.Add(T("小龙女和大肥鱼的立绘来自「白饭鱼 & 小龙女」，仅限个人非商业使用。",12,Dim,false,new Thickness(1,12,0,0)));
            wrap.Children.Add(Row(Button("查看原项目美术许可 ↗",()=>Link(Skin.LicenseUrl))));
            return Scroll(wrap);
        }
        void SkinTone(object sender,RoutedEventArgs e){pet.Options.Muted=Skin.Muted=tone.IsChecked==true;pet.Save();RefreshLook();}
        void SelectLook(string id){pet.Choose(id);if(pet.Panel!=this)RefreshLook();}
        void SkinHint(){
            choices.Children.Clear();
            foreach(var key in Looks.All){
                var id=key;
                if(!Looks.Available(id)){
                    if(!CommunityArt.Offered(id))continue;
                    var get=Button(Looks.Label(id),()=>GetCommunityArt(id));
                    get.Margin=new Thickness(0,0,6,6);get.Padding=new Thickness(2,6,2,6);
                    var card=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
                    var mark=T("↓",28,Accent,true);mark.TextAlignment=TextAlignment.Center;card.Children.Add(mark);
                    var caption=T("首次下载",12,Dim,false,new Thickness(0,0,0,13));caption.TextAlignment=TextAlignment.Center;card.Children.Add(caption);
                    card.Children.Add(T(Looks.Label(id),12,Deep,true));get.Content=card;
                    AutomationProperties.SetName(get,Looks.Label(id)+" · 首次下载");choices.Children.Add(get);continue;
                }
                bool active=Looks.Current==id;
                var button=Button(Looks.Label(id),()=>SelectLook(id));button.Margin=new Thickness(0,0,6,6);button.Padding=new Thickness(2,6,2,6);
                var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
                var preview=new Image{Source=Dragon.Render(192,Mood.Calm,false,id),Width=74,Height=80};
                RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.HighQuality);content.Children.Add(preview);
                content.Children.Add(T((active?"✓  ":"")+Looks.Label(id),12,active?Deep:Ink,true));button.Content=content;
                if(active){button.Background=Frost;button.BorderBrush=Accent;}
                AutomationProperties.SetName(button,Looks.Label(id)+(active?" · 已选":""));choices.Children.Add(button);
            }
            tone.Visibility=Looks.Current==Looks.DragonId?Visibility.Visible:Visibility.Collapsed;
            removeCustom.Visibility=Looks.Custom!=null?Visibility.Visible:Visibility.Collapsed;
            var custom=Looks.Custom;
            string hint=Looks.IsWhale(Looks.Current)?Looks.Label(Looks.Current)+" · "+Whale.SizeDescription(Looks.Current)+" · 十种表情、交替抬脚、趴靠":
                Looks.Current==Looks.CloudId?"云朵挂件 · 内置矢量外观":
                Looks.Current==Looks.CustomId?"自定义 · "+custom.Expressions+" 张表情 · "+(custom.StepCount>0?custom.StepCount+" 帧行走":"轻跳步")+" · "+(custom.HasRest?"专属趴姿":"通用趴靠"):
                Skin.Hd?"白露 · 2304 × 2880 · 十种表情 · 已优化透明边缘":"白露 · 十种表情";
            Say(skinState,hint,Success);
        }
        async void ImportCustom(){
            var dialog=new OpenFileDialog{Filter="形象或动作包|*.png;*.jpg;*.jpeg;*.zip",Title="选择形象图片或 ZIP 动作包",CheckFileExists=true};
            if(dialog.ShowDialog(this)!=true)return;
            string file=dialog.FileName;
            if(Looks.Custom!=null && MessageBox.Show(this,"用新形象替换上次导入的形象？原始文件不受影响。","导入形象",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            await Run(skinState,"正在检查并导入形象…",async ct=>{
                var value=await Task.Run(()=>CustomSkin.Import(file,ct),ct);
                pet.UseImported(value);if(pet.Panel!=this)RefreshLook();
            });
        }
        void DeleteCustom(){
            if(MessageBox.Show(this,"只移除桌宠保存的自定义副本，不删除你选择的源文件。继续吗？","移除形象",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{CustomSkin.Reset();Looks.Custom=null;SelectLook(Looks.Valid(Looks.Current));}catch(Exception ex){Say(skinState,Net.Error(ex),ErrorInk);}
        }
        internal async void GetCommunityArt(string id){
            if(!CommunityArt.Offered(id) || busy!=null)return;
            if(Looks.Available(id)){SelectLook(id);return;}
            if(MessageBox.Show(this,"从原作者的 GitHub 项目获取「"+Looks.Label(id)+"」的七张立绘？\n\n仅限个人非商业使用。校验后会为当前 Windows 用户加密保存，重启和离线时都能使用。","下载并使用形象",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            await Run(skinState,"正在下载并校验「"+Looks.Label(id)+"」…",async ct=>{
                var pics=await (id==Looks.DragonId?Skin.Download(ct):Whale.Download(id,ct));
                await Task.Run(()=>CommunityArt.Save(id,pics,ct),ct);
                if(closing)return;
                if(id==Looks.DragonId)Skin.Use(pics);else Whale.Use(id,pics);
                SelectLook(id);
            },150000);
        }
        async void DownloadWhale(string id){
            if(Whale.Has(id)){SelectLook(id);return;}
            if(MessageBox.Show(this,"从原项目载入「"+Looks.Label(id)+"」的七张透明立绘？仅供本次运行、个人非商业使用。","大肥鱼外观",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            await Run(skinState,"正在载入并校验鲸鱼娘立绘…",async ct=>{var pics=await Whale.Download(id,ct);Whale.Use(id,pics);SelectLook(id);});
        }
        void ImportSkin(){
            var dialog=new OpenFileDialog{Filter="原版皮肤 ZIP (*.zip)|*.zip",Title="选择 reference-skin.zip",CheckFileExists=true};if(dialog.ShowDialog(this)!=true)return;
            try{var pics=Skin.Import(dialog.FileName);CommunityArt.Save(Looks.DragonId,pics,System.Threading.CancellationToken.None);Skin.Use(pics);SelectLook(Looks.DragonId);}catch(Exception ex){Say(skinState,Net.Error(ex),ErrorInk);}
        }
    }
}
