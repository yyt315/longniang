using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Bailu {
    internal enum DoubleClickAction { Chat, ChatGPT, DeepSeek }

    internal sealed class InstalledClient {
        internal readonly string Name, Id;
        internal InstalledClient(string name,string id){Name=name;Id=id;}
        public string Label {get{return Name+" · "+Id;}}
    }

    internal static class ClientApps {
        static readonly Regex AppId=new Regex(@"\A[A-Za-z0-9.-]{3,50}_[A-Za-z0-9]{13}![A-Za-z0-9][A-Za-z0-9._-]{0,63}\z",RegexOptions.CultureInvariant);

        internal static DoubleClickAction Read(Prefs p){
            var action=(DoubleClickAction)p.DoubleClick;
            return action==DoubleClickAction.ChatGPT || action==DoubleClickAction.DeepSeek?action:DoubleClickAction.Chat;
        }
        internal static string Name(DoubleClickAction action){return action==DoubleClickAction.ChatGPT?"ChatGPT":"DeepSeek";}
        internal static string Target(Prefs p,DoubleClickAction action){
            return (action==DoubleClickAction.ChatGPT?p.ChatGPTClient:action==DoubleClickAction.DeepSeek?p.DeepSeekClient:null)??"";
        }
        internal static void SetTarget(Prefs p,DoubleClickAction action,string target){
            if(action==DoubleClickAction.ChatGPT)p.ChatGPTClient=target;
            else if(action==DoubleClickAction.DeepSeek)p.DeepSeekClient=target;
        }
        static bool Packaged(string target){return target!=null && target.Length<130 && AppId.IsMatch(target);}
        static bool IsCodex(string id){return id.StartsWith("OpenAI.Codex_",StringComparison.OrdinalIgnoreCase);}
        internal static bool IsCandidate(DoubleClickAction action,string name,string id){
            return action!=DoubleClickAction.Chat && Packaged(id) && !IsCodex(id) &&
                ((name??"").IndexOf(Name(action),StringComparison.OrdinalIgnoreCase)>=0 || id.IndexOf(Name(action),StringComparison.OrdinalIgnoreCase)>=0);
        }
        internal static string Validate(string target){
            if(Packaged(target)){
                if(IsCodex(target))throw new Notice("此应用是 Codex，不是 ChatGPT 或 DeepSeek 客户端。");
                return target;
            }
            // Only explicit drive-letter paths ending in .exe. No protocols, shortcuts, UNC paths or arguments.
            if(String.IsNullOrWhiteSpace(target) || target.Length<8 || target[1]!=':' || target[2]!='\\' ||
                !((target[0]>='A' && target[0]<='Z') || (target[0]>='a' && target[0]<='z')) || target.IndexOf(':',2)>=0 ||
                target.IndexOfAny(Path.GetInvalidPathChars())>=0 || !target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                throw new Notice("请选择本机客户端的 .exe 文件或已安装的 Microsoft Store 应用。");
            string file=Path.GetFullPath(target);
            if(!File.Exists(file))throw new Notice("找不到保存的客户端文件，可能已被移动或卸载。请重新选择。");
            return file;
        }
        internal static void Dispatch(Prefs p,Action<string> launch){
            var action=Read(p);
            if(action==DoubleClickAction.Chat)return;
            string target=Target(p,action);
            if(String.IsNullOrWhiteSpace(target))throw new Notice("尚未设置 "+Name(action)+" 客户端，请在下方选择一次。");
            launch(Validate(target));
        }

        static void Release(object obj){if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
        internal static InstalledClient[] Find(DoubleClickAction action){
            var result=new List<InstalledClient>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            dynamic shell=null,folder=null,items=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
                folder=shell.NameSpace("shell:AppsFolder");
                if((object)folder==null)return result.ToArray();
                items=folder.Items();int count=items.Count;
                for(int i=0;i<count;i++){
                    dynamic item=null;
                    try{
                        item=items.Item(i);if((object)item==null)continue;
                        string id=item.Path;if(!Packaged(id))continue;
                        string name=item.Name;
                        if(IsCandidate(action,name,id) && seen.Add(id))result.Add(new InstalledClient(name??Name(action),id));
                    }catch(COMException){}finally{Release((object)item);}
                }
                result.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.Label,b.Label));
                return result.ToArray();
            }finally{Release((object)items);Release((object)folder);Release((object)shell);}
        }

        [ComImport,Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IApplicationActivationManager {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string args,uint options,out uint pid);
        }
        [DllImport("ole32.dll")] static extern int CoAllowSetForegroundWindow([MarshalAs(UnmanagedType.IUnknown)]object app,IntPtr reserved);
        static readonly Guid ActivationManager=new Guid("45ba127d-10a8-46ea-8ab7-56ea9078943c");

        internal static void Launch(string target){
            if(Packaged(target)){
                var manager=Activator.CreateInstance(Type.GetTypeFromCLSID(ActivationManager,true));
                try{
                    CoAllowSetForegroundWindow(manager,IntPtr.Zero);
                    uint pid;
                    Marshal.ThrowExceptionForHR(((IApplicationActivationManager)manager).ActivateApplication(target,null,2,out pid)); // AO_NOERRORUI
                }finally{Release(manager);}
                return;
            }
            using(var process=Process.Start(new ProcessStartInfo(target){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(target)})){
                if(process==null)throw new Notice("客户端没有启动，请检查安装或重新选择程序。");
            }
        }
    }
}
