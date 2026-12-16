using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Bailu {
    // The site owns both login and chat. No DOM access, script injection, cookie copying,
    // request interception, token extraction or API fallback.
    internal static class DeepSeekPage {
        internal const string Home="https://chat.deepseek.com/";
        internal static bool Trusted(string address){
            Uri uri;
            return Uri.TryCreate(address,UriKind.Absolute,out uri) && uri.Scheme==Uri.UriSchemeHttps &&
                uri.IsDefaultPort && uri.UserInfo.Length==0 && uri.IdnHost=="chat.deepseek.com";
        }
    }

    internal sealed partial class Panel {
        DockPanel deepPage;
        Grid webArea;
        WebView2 webView;
        TextBlock webInfo;
        Button retryWeb,webRuntime;
        bool initializingWeb;
#if TEST_BUILD
        internal bool WebLoaded;
#endif

        FrameworkElement DeepSeekChat(){
            if(deepPage!=null)return deepPage;
            deepPage=new DockPanel{Margin=new Thickness(12,6,12,12)};
            var bar=new DockPanel{Margin=new Thickness(5,0,5,6)};
            var browser=Button("浏览器打开 ↗",()=>Link(DeepSeekPage.Home));
            DockPanel.SetDock(browser,Dock.Right);bar.Children.Add(browser);
            retryWeb=Button("刷新",()=>OpenDeepSeek(true));retryWeb.Margin=new Thickness(0,0,7,0);
            DockPanel.SetDock(retryWeb,Dock.Right);bar.Children.Add(retryWeb);
            var name=T("DeepSeek  ·  chat.deepseek.com",12,Deep,true);name.VerticalAlignment=VerticalAlignment.Center;bar.Children.Add(name);
            DockPanel.SetDock(bar,Dock.Top);deepPage.Children.Add(bar);
            webArea=new Grid{Background=Paper,ClipToBounds=true};deepPage.Children.Add(webArea);
            var placeholder=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(25)};
            webInfo=T("正在打开 DeepSeek 官方页面…",14,Dim);webInfo.TextAlignment=TextAlignment.Center;
            placeholder.Children.Add(webInfo);
            webRuntime=Button("获取微软 WebView2 运行时 ↗",()=>Link("https://developer.microsoft.com/microsoft-edge/webview2/"));
            webRuntime.HorizontalAlignment=HorizontalAlignment.Center;webRuntime.Margin=new Thickness(0,16,0,0);
            webRuntime.Visibility=Visibility.Collapsed;placeholder.Children.Add(webRuntime);webArea.Children.Add(placeholder);
            deepPage.Loaded+=(s,e)=>{if(webView==null)OpenDeepSeek(false);};
            return deepPage;
        }
        async void OpenDeepSeek(bool reload){
            if(closing || initializingWeb || book.Active!=Book.DeepSeekWeb || deepPage==null || !deepPage.IsLoaded)return;
            if(webView!=null){
                if(!reload)return;
                try{webView.Visibility=Visibility.Visible;webView.CoreWebView2.Navigate(DeepSeekPage.Home);return;}
                catch{DropView();}
            }
            var area=webArea;
            initializingWeb=true;retryWeb.IsEnabled=false;webRuntime.Visibility=Visibility.Collapsed;
            Say(webInfo,"正在打开 DeepSeek 官方页面…");
            try{
                var view=new WebView2{AllowExternalDrop=false};webView=view;area.Children.Add(view);
                var options=new CoreWebView2EnvironmentOptions {Language="zh-CN"};
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Store.Root,"DeepSeekWeb"),options);
                if(view!=webView)return;
                await view.EnsureCoreWebView2Async(env);
                if(view!=webView)return;
                var core=view.CoreWebView2;
                core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;
                core.Settings.AreDevToolsEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsBuiltInErrorPageEnabled=false;
                core.NavigationStarting+=(s,e)=>{if(!DeepSeekPage.Trusted(e.Uri))e.Cancel=true;};
                core.NewWindowRequested+=(s,e)=>{
                    e.Handled=true;
                    if(!e.IsUserInitiated || view!=webView)return;
                    Uri url;
                    if(DeepSeekPage.Trusted(e.Uri))core.Navigate(e.Uri);
                    else if(Uri.TryCreate(e.Uri,UriKind.Absolute,out url) && url.Scheme=="https" && url.IsDefaultPort &&
                        url.UserInfo=="" && url.IdnHost.EndsWith(".deepseek.com",StringComparison.OrdinalIgnoreCase))Link(url.AbsoluteUri);
                };
                core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.NavigationCompleted+=(s,e)=>{
#if TEST_BUILD
                    if(view==webView && e.IsSuccess && e.HttpStatusCode==200)WebLoaded=true;
#endif
                    if(view!=webView || (e.IsSuccess && e.HttpStatusCode<400) || e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
                    view.Visibility=Visibility.Collapsed;Say(webInfo,"暂时无法载入 DeepSeek 官网。请检查网络后刷新，或在浏览器打开。",ErrorInk);
                };
                core.ProcessFailed+=(s,e)=>{
                    if(view==webView && e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited){
                        view.Visibility=Visibility.Collapsed;Say(webInfo,"网页进程已关闭，请点「刷新」重新打开。",ErrorInk);
                    }
                };
                core.Navigate(DeepSeekPage.Home);
            }catch(Exception ex){
                if(area!=webArea)return;
                DropView();webRuntime.Visibility=Visibility.Visible;
                Say(webInfo,(ex is WebView2RuntimeNotFoundException?"本机还没有微软 WebView2 运行时。":"无法启动内嵌网页，请检查 WebView2 运行时。")+
                    "\n可直接使用上方「浏览器打开」登录和聊天。",ErrorInk);
            }finally{if(area==webArea){initializingWeb=false;retryWeb.IsEnabled=true;}}
        }
        void DropView(){
            var view=webView;webView=null;
            if(view!=null){webArea.Children.Remove(view);view.Dispose();}
        }
        void ReleaseDeepSeek(){
            DropView();deepPage=null;webArea=null;initializingWeb=false;
        }
    }
}
