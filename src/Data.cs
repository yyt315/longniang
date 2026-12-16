using System;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Diagnostics;

// Smoke.exe must start with the same runtime compatibility defaults as Host.cs.
#if !TEST_BUILD
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName=".NET Framework 4.8")]
#endif
[assembly: AssemblyTitle("白露桌宠")]
[assembly: AssemblyProduct("Bailu Desktop Pet")]
[assembly: AssemblyCompany("BailuPet")]


namespace Bailu {
    // Network profiles and pet preferences have different lifetimes. Never serialize chat history.
    public sealed class Profile {
        public string Base = "", Key = "", Model = "";
        public bool Responses;
    }
    public sealed class Account {
        public string IdToken = "", Scope = "", Host = "", Client = "", Subject = "", Display = "", Access = "", Refresh = "";
        public long Until;
    }
    public sealed class Book {
        public int Active;
        public Account Chat = new Account();
        public Profile Plan = new Profile {Base = Net.Official, Responses = true};
        public Profile Api = new Profile {Base = Net.Official, Responses = true};
        public Profile Gateway = new Profile();
        // Keep the old slot for rollback and explicit removal. It is never an API route.
        public const int DeepSeekWeb=3;
        public Profile DeepSeek = new Profile();
        public Profile Get(int id) {
            switch(id){case 0:return Plan; case 1:return Api; case 2:return Gateway;
                case DeepSeekWeb:throw new Notice("请直接在 DeepSeek 官方页面登录和聊天。");}
            throw new Notice("请选择有效的连接方式。");
        }
        public void Pin() {
            if (Active<0 || Active>3) Active=0;
            if(Chat==null)Chat=new Account(); if(Plan==null)Plan=new Profile(); if(Api==null)Api=new Profile(); if(Gateway==null)Gateway=new Profile();
            if(DeepSeek==null)DeepSeek=new Profile();
            Plan.Base=Api.Base=Net.Official; Plan.Responses=Api.Responses=true; Plan.Key="";
        }
    }
    public sealed class Prefs {
        public double X=-99999, Y=-99999;
        public int Size=1, SizePercent=0, ActivityInterval=Rhythm.DefaultPause;
        public bool PhysicalPosition;
        public string DisplayId="", Appearance="";
        public int DoubleClick;
        public string ChatGPTClient="", DeepSeekClient="";
        public bool Roam=true, Always=true, Nap=true;
        public string Repository=Updates.DefaultRepo; public bool CheckStartup=true, Muted=true;
    }
    internal static class Store {
#if TEST_BUILD
        internal static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");
#else
        internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BailuPet");
#endif
        internal static readonly Version Release=new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
        internal static JavaScriptSerializer Json {get {return new JavaScriptSerializer{MaxJsonLength=8*1024*1024, RecursionLimit=60};}}
        static readonly byte[] Salt=Encoding.UTF8.GetBytes("BailuPet.user.v1");
        public static T Load<T>(string file,bool protect) where T : new() {
            string full=Path.Combine(Root,file);
            if(!File.Exists(full))return new T();
            byte[] raw=File.ReadAllBytes(full);
            if(protect)raw=ProtectedData.Unprotect(raw,Salt,DataProtectionScope.CurrentUser);
            return Json.Deserialize<T>(Encoding.UTF8.GetString(raw));
        }
        public static void Save(string file,object data,bool protect) {
            byte[] raw=Encoding.UTF8.GetBytes(Json.Serialize(data));
            if(protect)raw=ProtectedData.Protect(raw,Salt,DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Root);
            string full=Path.Combine(Root,file),temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllBytes(temp,raw);
                if(File.Exists(full)) File.Replace(temp,full,null); else File.Move(temp,full);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
        public static void SaveBook(Book b){b.Pin();Save("account.bin",b,true);}
        public static void SavePrefs(Prefs p){Save("desktop.json",p,false);}
        public static void Browse(string address){ Process.Start(new ProcessStartInfo(address){UseShellExecute=true}); }
        public static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
    }
    internal class Notice : Exception {public Notice(string text):base(text){}}
    internal static class Data {
        internal static Dictionary<string,object> Obj(object o){return o as Dictionary<string,object> ?? new Dictionary<string,object>();}
        internal static Dictionary<string,object> Parse(string s){return Obj(Store.Json.DeserializeObject(s));}
        internal static object Val(this Dictionary<string,object> d,string k){object v; return d.TryGetValue(k,out v)?v:null;}
        internal static string Str(this Dictionary<string,object> d,string k){return Convert.ToString(d.Val(k),CultureInfo.InvariantCulture)??"";}
        internal static long Num(this Dictionary<string,object> d,string k){long n; return long.TryParse(d.Str(k),out n)?n:0;}
        internal static object[] Items(this Dictionary<string,object> d,string k){return d.Val(k) as object[] ?? new object[0];}
    }
}
