using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Bailu {
    internal sealed partial class Panel {
        ComboBox backend,model;
        PasswordBox keyField;
        TextBox baseField;
        CheckBox responses;
        TextBlock connectionState,credentialsHint;
        StackPanel planFields,keyFields,gatewayFields,modelFields;
        TextBlock apiNotice;
        Button removeLegacyKey;
        WrapPanel deepSeekFields;
        bool populating;
        readonly List<ModelChoice>[] catalogs=new List<ModelChoice>[Services.Length];
        static readonly string[] Services={"ChatGPT 套餐","OpenAI API","自定义网关","DeepSeek 账号登录"};
        FrameworkElement BuildConnect(){
            var layout=Form();Heading(layout,"连接模型","四种连接分别保存。选择服务不会改变桌宠形象。");
            var surface=new StackPanel();layout.Children.Add(Box(surface));
            backend=new ComboBox{MinHeight=35,ItemsSource=Services,SelectedIndex=book.Active,Padding=new Thickness(8,4,8,4)};
            backend.SelectionChanged+=(s,e)=>{
                if(populating || backend.SelectedIndex<0)return;
                TryFields();ResetChat();book.Active=backend.SelectedIndex;
                if(book.Active!=Book.DeepSeekWeb)ReleaseDeepSeek();
                PopulateConnection();RefreshChat();
                try{Store.SaveBook(book);}catch(Exception ex){Say(connectionState,Net.Error(ex),ErrorInk);}
            };
            Labeled(surface,"连接方式",backend);
            credentialsHint=T("",12,Dim,false,new Thickness(0,9,0,0));surface.Children.Add(credentialsHint);
            planFields=new StackPanel();surface.Children.Add(planFields);
            planFields.Children.Add(Row(Op("使用 ChatGPT 继续",Login,true),Op("断开 ChatGPT",SignOut),Button("管理套餐用量 ↗",()=>Link("https://chatgpt.com/settings/usage"))));
            keyFields=new StackPanel();surface.Children.Add(keyFields);
            gatewayFields=new StackPanel();keyFields.Children.Add(gatewayFields);
            baseField=Field();baseField.MaxLength=2000;Labeled(gatewayFields,"网关 Base URL（例：http://127.0.0.1:端口/v1）",baseField);
            responses=new CheckBox{Content="用 Responses 接口（不选则用 Chat Completions）",Foreground=Ink,Margin=new Thickness(0,8,0,4)};gatewayFields.Children.Add(responses);
            keyField=new PasswordBox{MinHeight=35,Padding=new Thickness(9,6,9,6),Foreground=Ink,Background=Paper,BorderBrush=Divider,BorderThickness=new Thickness(1),MaxLength=4096};
            Labeled(keyFields,"API Key / 网关 Bearer Token",keyField);
            removeLegacyKey=Op("清除旧版密钥",ForgetDeepSeek);
            deepSeekFields=Row(Button("登录并聊天",()=>Select(0),true),Button("浏览器打开 ↗",()=>Link(DeepSeekPage.Home)),removeLegacyKey);
            surface.Children.Add(deepSeekFields);
            modelFields=new StackPanel();surface.Children.Add(modelFields);
            model=new ComboBox{IsEditable=true,MinHeight=35,Padding=new Thickness(8,4,8,4),IsTextSearchEnabled=false};
            Labeled(modelFields,"模型（可手填 ID，或从列表中选）",model);
            modelFields.Children.Add(Row(Op("获取模型",ReadModels),Op("保存连接",SaveConnection),Op("测试连接",TestConnection,true),StopButton()));
            connectionState=T("",12,Dim,false,new Thickness(0,5,0,0));surface.Children.Add(connectionState);
            apiNotice=T("测试会发送一条短消息，可能消耗套餐或 API 用量。凭据用 Windows 当前用户加密，仅保存在本机。ChatGPT 套餐不等同于 API 余额。",12,Dim,false,new Thickness(1,14,0,0));layout.Children.Add(apiNotice);
            baseField.TextChanged+=(s,e)=>{if(!populating && book.Active==2 && keyField.Password.Length>0){
                string address="";try{address=Net.Base(baseField.Text);}catch(Notice){}
                if(address!=book.Gateway.Base)keyField.Clear();
            }};
            LockFields(backend,model,keyField,baseField,responses);
            PopulateConnection(); return Scroll(layout);
        }
        void PopulateConnection(){
            if(model==null)return;
            populating=true;int i=book.Active;bool web=i==Book.DeepSeekWeb;
            backend.SelectedIndex=i;planFields.Visibility=i==0?Visibility.Visible:Visibility.Collapsed;
            keyFields.Visibility=i==1 || i==2?Visibility.Visible:Visibility.Collapsed;
            gatewayFields.Visibility=i==2?Visibility.Visible:Visibility.Collapsed;
            deepSeekFields.Visibility=web?Visibility.Visible:Visibility.Collapsed;
            removeLegacyKey.Visibility=String.IsNullOrEmpty(book.DeepSeek.Key)?Visibility.Collapsed:Visibility.Visible;
            modelFields.Visibility=apiNotice.Visibility=web?Visibility.Collapsed:Visibility.Visible;
            baseField.Text=book.Gateway.Base;keyField.Password=web || i==0?"":book.Get(i).Key;responses.IsChecked=book.Gateway.Responses;
            SetModelList(i,web?"":book.Get(i).Model); Say(connectionState,"");populating=false;AccountHint();
        }
        void SetModelList(int id,string selected){
            model.ItemsSource=catalogs[id];model.DisplayMemberPath="Label";
            var opt=catalogs[id]==null?null:catalogs[id].FirstOrDefault(x=>x.Id==selected);
            model.SelectedItem=opt;model.Text=opt==null?selected:opt.Label;
        }
        void AccountHint(){if(credentialsHint==null)return;
            Say(credentialsHint,book.Active==0?(book.Chat.Access.Length==0?"尚未授权。在 OpenAI 官方页面完成登录，不在这里输入账号密码。":"已授权 · "+(book.Chat.Display.Length==0?"ChatGPT 账户":book.Chat.Display)):
                book.Active==Book.DeepSeekWeb?"在「聊天」里直接登录 DeepSeek 账号，无需 API 密钥。手机号、验证码等登录方式以官网实际显示为准。\n\n登录状态由独立的网页窗口保存，请在官网菜单退出或切换账号。对话按 DeepSeek 的设置保存，不会套用白露的角色提示。系统浏览器的登录状态与这里独立。":
                book.Active==1?"服务地址固定为 api.openai.com。请使用 OpenAI API 项目密钥。":"仅支持 OpenAI 兼容接口。密钥会发给这里填写的地址；无认证的本机网关可以留空。");
        }
        void ForgetDeepSeek(){
            if(book.Active!=3 || MessageBox.Show(this,"只清除本机的 DeepSeek 密钥和模型设置，不会在平台上撤销密钥。继续吗？","移除 DeepSeek 连接",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{book.DeepSeek=new Profile();Store.SaveBook(book);catalogs[3]=null;ResetChat();PopulateConnection();RefreshChat();Say(connectionState,"已移除本机 DeepSeek 密钥。",Success);}
            catch(Exception ex){Say(connectionState,Net.Error(ex),ErrorInk);}
        }
        void TryFields(){try{ReadFields(false);}catch(Notice){}}
        void ReadFields(bool required){
            if(model==null || book.Active==Book.DeepSeekWeb)return;
            int i=book.Active;var p=book.Get(i);string endpoint=p.Base;
            if(i==2){string raw=baseField.Text.Trim();if(raw.Length>0||required)endpoint=Net.Base(raw);else endpoint="";}
            string m=model.Text.Trim();var item=model.SelectedItem as ModelChoice;if(item!=null && m==item.Label)m=item.Id;
            if(m.Length>180)throw new Notice("模型 ID 太长。");
            if(p.Base!=endpoint || (i!=0 && p.Key!=keyField.Password.Trim())){ResetChat();catalogs[i]=null;}
            p.Base=endpoint;p.Model=m;
            if(i!=0)p.Key=keyField.Password.Trim();if(i==2)p.Responses=responses.IsChecked==true;book.Pin();
        }
        async void Login(){
            await Run(connectionState,"已打开浏览器，等待 OpenAI 授权…",async ct=>{
                if(book.Chat.Host.Length==0)book.Chat.Host="urn:uuid:"+Guid.NewGuid().ToString();Store.SaveBook(book);
                book.Chat=await OAuth.SignIn(book.Chat,ct);catalogs[0]=null;book.Plan.Model="";Store.SaveBook(book);ResetChat();AccountHint();RefreshChat();
                try{await LoadCatalog(0,ct);Say(connectionState,"授权成功。选定模型后点「测试连接」。",Success);}
                catch(Exception ex){Say(connectionState,"授权已保存。未能载入模型："+Net.Error(ex),ErrorInk);}
            },4*60*1000);
        }
        async void SignOut(){
            if(book.Chat.Access.Length==0){Say(connectionState,"当前没有已登录的 ChatGPT 账户。");return;}
            await Run(connectionState,"正在撤销 ChatGPT 授权…",async ct=>{
                string hostId=book.Chat.Host;bool revoked=true;
                try{await OAuth.Revoke(book.Chat,ct);}catch{revoked=false;}
                book.Chat=new Account{Host=hostId};catalogs[0]=null;book.Plan.Model="";Store.SaveBook(book);ResetChat();PopulateConnection();RefreshChat();
                Say(connectionState,revoked?"已断开账户并删除本机授权。":"已删除本机授权。未能在线撤销，请前往 ChatGPT 账号设置管理授权。",revoked?Success:ErrorInk);
            },16000);
        }
        async Task LoadCatalog(int id,CancellationToken ct){
            var choices=await Net.Models(book,id,ct);catalogs[id]=choices;
            var p=book.Get(id);if(p.Model.Length==0)p.Model=Net.Pick(choices);
            if(book.Active==id && model!=null)SetModelList(id,p.Model);Store.SaveBook(book);RefreshChat();
        }
        async void ReadModels(){await Run(connectionState,"正在读取该连接的模型列表…",async ct=>{ReadFields(true);await LoadCatalog(book.Active,ct);Say(connectionState,"已获取模型，可在下拉框中选择或手填 ID。",Success);});}
        void SaveConnection(){try{ReadFields(true);Store.SaveBook(book);Say(connectionState,"设置已保存。用「测试连接」验证账号与模型。",Success);RefreshChat();}catch(Exception ex){Say(connectionState,Net.Error(ex),ErrorInk);}}
        async void TestConnection(){
            await Run(connectionState,"正在请求模型回复…",async ct=>{
                ReadFields(true);int id=book.Active;if(book.Get(id).Model.Length==0)await LoadCatalog(id,ct);
                string reply=await Net.Reply(book,id,new List<Line>{new Line("user","这是连通测试，只回复：连接成功。")},null,ct);
                Store.SaveBook(book);Say(connectionState,"已收到模型回复："+reply.Substring(0,Math.Min(120,reply.Length)),Success);RefreshChat();pet.React(Mood.Happy,3);
            });
        }
        static void Link(string url){try{Store.Browse(url);}catch{MessageBox.Show("没有找到可用的浏览器。","白露桌宠");}}
    }
}
