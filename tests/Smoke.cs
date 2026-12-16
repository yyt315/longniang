using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bailu {
    internal static class Smoke {
        static void Check(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name); Console.WriteLine("PASS: "+name);}
        static void Reject(Action run,string name){try{run();}catch(Notice){Check(true,name);return;}throw new Exception("Accepted invalid input: "+name);}
        static string Hex(string path){using(var s=File.OpenRead(path))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
        static string B64(byte[] b){return Convert.ToBase64String(b).Replace('+','-').Replace('/','_').TrimEnd('=');}
        static string B64(string s){return B64(Encoding.UTF8.GetBytes(s));}
        static void OAuthTest(){
            const string jwtHeader="{\"alg\":\"RS256\",\"kid\":\"sample-test\"}";
            using(var rsa=new RSACryptoServiceProvider(2048,new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
                rsa.PersistKeyInCsp=false;var k=rsa.ExportParameters(false);
                var keys=Data.Parse(Store.Json.Serialize(new {keys=new[]{new {kid="sample-test",kty="RSA",use="sig",n=B64(k.Modulus),e=B64(k.Exponent)}}}));
                var claims=Store.Json.Serialize(new {iss="https://auth.openai.com",aud="client-example",exp=Store.Now+500,iat=Store.Now,nonce="expected",sub="subject-example"});
                var head=B64(jwtHeader)+"."+B64(claims);string jwt=head+"."+B64(rsa.SignData(Encoding.ASCII.GetBytes(head),"SHA256"));
                Check(OAuth.Verify(jwt,"client-example","expected",keys).Str("sub")=="subject-example","OAuth identity signature, issuer, audience and nonce");
                Reject(()=>OAuth.Verify(jwt,"client-example","wrong-nonce",keys),"OAuth rejects another nonce");
                Reject(()=>OAuth.Verify(jwt,"other-client","expected",keys),"OAuth rejects another client");
                Reject(()=>OAuth.Verify(jwt.Substring(0,jwt.LastIndexOf('.')+1)+B64(new byte[256]),"client-example","expected",keys),"OAuth rejects invalid signature");
            }
        }
        static void StorageTest(){
            var book=new Book{Active=2}; book.Api.Key="fake-api-key";book.Gateway.Key="fake-gateway-key";
            Store.Save("test-credentials.bin",book,true);var raw=File.ReadAllBytes(Path.Combine(Store.Root,"test-credentials.bin"));var restored=Store.Load<Book>("test-credentials.bin",true);
            Check(!Encoding.UTF8.GetString(raw).Contains("fake-gateway-key") && restored.Gateway.Key=="fake-gateway-key" && restored.Api.Key=="fake-api-key","Windows DPAPI credential storage");
            Store.SavePrefs(new Prefs{CheckStartup=false,Repository=Updates.DefaultRepo});Check(Store.Load<Prefs>("desktop.json",false).Repository==Updates.DefaultRepo,"desktop preferences round trip");
        }
        static void UpdateTests(string msi,string newer){
            Check(Updates.PetMsi(msi,Store.Release),"MSI product family and version match the app");
            Check(!Updates.PetMsi(msi,new Version(232,111,7)),"wrong MSI version rejected");
            Check(Updates.Repo("https://github.com/yyt315/longniang/")=="yyt315/longniang","GitHub repository accepts URL or slug");
            Reject(()=>Updates.Repo("https://github.com/"),"GitHub homepage cannot be used as a repo");
            string old=Store.Json.Serialize(new {tag_name="v"+Store.Release,assets=new string[0]});
            Check(Updates.ReadRelease(old,"yyt315/longniang",CancellationToken.None)==null,"current Release is not a downgrade or new install");
            string higher="v"+Store.Release.Major+"."+Store.Release.Minor+"."+(Store.Release.Build+1);
            Reject(()=>Updates.ReadRelease(Store.Json.Serialize(new {tag_name=higher,assets=new string[0]}),"yyt315/longniang",CancellationToken.None),"newer tag with no MSI is not installable");
            var record=new {name="Bailu-"+higher.Substring(1)+"-x64.msi",digest="sha256:"+Hex(msi),browser_download_url="https://untrusted.example/MSI",size=new FileInfo(msi).Length};
            Reject(()=>Updates.ReadRelease(Store.Json.Serialize(new {tag_name=higher,assets=new[]{record}}),"yyt315/longniang",CancellationToken.None),"third-party Release asset URL rejected");
            Check(Updates.Valid(msi,Hex(msi))&&!Updates.Valid(msi,new string('0',64)),"file SHA-256 accepted and invalid SHA-256 rejected");
            if(newer!=null){
                var file="Bailu-"+higher.Substring(1)+"-x64.msi";
                var cached=Path.Combine(Store.Root,"Updates","yyt315","longniang",file);Directory.CreateDirectory(Path.GetDirectoryName(cached));File.Copy(newer,cached,true);
                var good=new {name=file,digest="sha256:"+Hex(newer),browser_download_url="https://github.com/yyt315/longniang/releases/download/"+higher+"/"+file,size=new FileInfo(newer).Length};
                var found=Updates.ReadRelease(Store.Json.Serialize(new{tag_name=higher,assets=new[]{good}}),"yyt315/longniang",CancellationToken.None);
                Check(found.FilePath==cached && found.Version.ToString(3)==higher.Substring(1),"OTA accepts verified higher-version MSI in staging cache");
            }
        }
        static void ParserTests(){
            Check(Net.Base("http://127.0.0.1:9001/v1/chat/completions")=="http://127.0.0.1:9001/v1","custom gateway full endpoint normalizes");
            Reject(()=>Net.Base("http://gateway.example/v1"),"remote clear-text gateway rejected");
            Reject(()=>Net.Base("https://secret@gateway.example/v1"),"credentials in a URL rejected");
            var plan=Net.ModelCatalog(Data.Parse("{\"models\":[{\"slug\":\"test-invisible\",\"visibility\":\"hidden\"},{\"slug\":\"gpt-test-mini\",\"visibility\":\"list\",\"display_name\":\"Test display\"}]}"),0);
            Check(plan.Count==1&&plan[0].Id=="gpt-test-mini"&&plan[0].Label.Contains("Test display"),"plan model list honors visibility, display name, and slug");
            var feed="event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"delta\":\"白\"}\n\ndata: {\"type\":\"response.output_text.delta\",\"delta\":\"露\"}\n\ndata: {\"type\":\"response.completed\",\"response\":{}}\n\n";
            var reply=Net.Events(new StringReader(feed),null,CancellationToken.None).GetAwaiter().GetResult();Check(Net.Extract(Data.Parse(reply))=="白露","Responses SSE streaming and completion");
            Reject(()=>Net.Events(new StringReader(feed.Substring(0,feed.IndexOf("data: {\"type\":\"response.completed\"",StringComparison.Ordinal))),null,CancellationToken.None).GetAwaiter().GetResult(),"interrupted OAuth response is not successful");
        }
        static Task Stub(TcpListener server,string methodPath,string auth,string json,string expectBody=null,int status=200){return Task.Run(async ()=>{
            using(var client=await server.AcceptTcpClientAsync()){
                client.ReceiveTimeout=6000; client.SendTimeout=6000;
                var stream=client.GetStream();var bytes=new List<byte>();int next;
                while((next=stream.ReadByte())!=-1){bytes.Add((byte)next);int i=bytes.Count;if(i>=4 && bytes[i-4]==13&&bytes[i-3]==10&&bytes[i-2]==13&&bytes[i-1]==10)break;if(i>10000)throw new Exception("test header too large");}
                string head=Encoding.ASCII.GetString(bytes.ToArray());
                bool valid=head.StartsWith(methodPath,StringComparison.Ordinal) && head.IndexOf("Authorization: Bearer "+auth+"\r\n",StringComparison.OrdinalIgnoreCase)>=0;
                if(expectBody!=null){
                    var line=head.Split('\n').First(x=>x.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase));int len=int.Parse(line.Substring(15).Trim());
                    var body=new byte[len];int offset=0;while(offset<len){int count=stream.Read(body,offset,len-offset);if(count==0)break;offset+=count;}
                    valid=valid&&Encoding.UTF8.GetString(body).Contains(expectBody);
                }
                var raw=Encoding.UTF8.GetBytes(json);string extra=status==307?"Location: https://untrusted.example/\r\n":"";
                var reply=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" "+(status==200?"OK":"Redirect")+"\r\nContent-Type: application/json\r\n"+extra+"Content-Length: "+raw.Length+"\r\nConnection: close\r\n\r\n");
                stream.Write(reply,0,reply.Length);stream.Write(raw,0,raw.Length);if(!valid)throw new Exception("Mock gateway saw wrong request, JSON or credential");
            }
        });}
        static async Task GatewayTest(){
            var server=new TcpListener(IPAddress.Loopback,0);server.Start();
            using(var timeout=new CancellationTokenSource(12000))try{
                var b=new Book{Active=2};b.Gateway.Base="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/v1";b.Gateway.Key="gateway-fixture";b.Api.Key="must-not-forward";
                var stub=Stub(server,"GET /v1/models ",b.Gateway.Key,"{\"data\":[{\"id\":\"test-text\"}]}");
                var models=await Net.Models(b,2,timeout.Token);await stub;Check(models.Count==1 && models[0].Id=="test-text","HTTP model listing and credential routing");
                b.Gateway.Model=models[0].Id;var messages=new List<Line>{new Line("user","未保存的测试消息")};
                stub=Stub(server,"POST /v1/chat/completions ",b.Gateway.Key,"{\"choices\":[{\"message\":{\"content\":\"连通\"}}]}","\"messages\"");
                var text=await Net.Reply(b,2,messages,null,timeout.Token);await stub;Check(text=="连通","real request to mock Chat Completions gateway");
                b.Gateway.Responses=true;stub=Stub(server,"POST /v1/responses ",b.Gateway.Key,"{\"output\":[{\"content\":[{\"type\":\"output_text\",\"text\":\"连通\"}]}]}","\"store\":false");
                text=await Net.Reply(b,2,messages,null,timeout.Token);await stub;Check(text=="连通","real request to mock Responses gateway");
                stub=Stub(server,"GET /v1/models ",b.Gateway.Key,"{}",null,307);bool stopped=false;try{await Net.Models(b,2,timeout.Token);}catch(Notice ex){stopped=ex.Message.Contains("重定向");}await stub;
                Check(stopped,"HTTP redirect is not followed with credentials");
            }finally{server.Stop();}
        }
        static BitmapSource Pose(int edge,double fold,bool walking,bool nap,double t){
            var visual=new DrawingVisual();using(var c=visual.RenderOpen()){PetCanvas.DrawPose(c,nap?Mood.Sleep:Mood.Calm,t,walking,1,nap,false,false,edge,fold);}
            var b=new RenderTargetBitmap(256,280,96,96,PixelFormats.Pbgra32);b.Render(visual);return b;
        }
        static int Pixels(BitmapSource b){var p=new byte[256*280*4];b.CopyPixels(p,256*4,0);return Enumerable.Range(0,p.Length/4).Count(i=>p[4*i+3]>64);}
        static void PoseTests(string skin){
            if(skin!=null){
                Skin.Use(Skin.Import(skin));Check(Skin.Present,"original PNG hashes and package import");
                int count=0;for(int i=0;i<7;i++){var b=Skin.Get((Mood)i);if(b.PixelWidth==384 && b.PixelHeight==480)count++;}
                Check(count==7,"all seven original expressions loaded");
                var a=new byte[384*480*4];var f=new byte[a.Length];Skin.Muted=true;Skin.Get(Mood.Calm).CopyPixels(a,384*4,0);Skin.Muted=false;Skin.Get(Mood.Calm).CopyPixels(f,384*4,0);
                Check(!a.SequenceEqual(f)&&Enumerable.Range(0,a.Length/4).All(i=>a[i*4+3]==f[i*4+3]),"display colors can be softened without changing PNG opacity");Skin.Muted=true;
            }
            var frame=Pose(0,0,false,false,.2);var walking=Pose(0,0,true,false,.73);
            var a1=new byte[256*280*4];var a2=new byte[a1.Length];frame.CopyPixels(a1,256*4,0);walking.CopyPixels(a2,256*4,0);
            Check(!a1.SequenceEqual(a2),"walking motion changes the transparent pose");
            Check(Pixels(Pose(0,0,false,true,.5))>2500,"sleeping pose and cloud render");
            int stand=Pixels(frame);
            Check(stand>3000,"transparent idle pose renders");
            for(int edge=-1;edge<=1;edge++){
                int peek=Pixels(Pose(edge,1,false,false,.2));Check(peek>1000 && peek<stand*.68,"peek clips body at edge "+edge);
            }
            if(skin!=null){
                string folder=Path.Combine(Store.Root,"poses");Directory.CreateDirectory(folder);
                Dragon.Save(Path.Combine(folder,"stand.png"),Pose(0,0,false,false,.2));
                Dragon.Save(Path.Combine(folder,"nap.png"),Pose(0,0,false,true,.5));
                Dragon.Save(Path.Combine(folder,"left.png"),Pose(-1,1,false,false,.2));
                Dragon.Save(Path.Combine(folder,"bottom.png"),Pose(0,1,false,false,.2));
                Dragon.Save(Path.Combine(folder,"right.png"),Pose(1,1,false,false,.2));
                Dragon.Save(Path.Combine(folder,"walk.png"),Pose(0,0,true,false,.73));
                for(int i=0;i<7;i++)Dragon.Save(Path.Combine(folder,"face"+i+".png"),Dragon.Render(384,(Mood)i,false));
            }
        }
        static void PanelTests(bool preview){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var pet=new Pet();var panel=new Panel(pet);
            var frame=(FrameworkElement)panel.Content;
            var size=new Size(610,650);bool pass=true;
            for(int page=0;page<4;page++){
                panel.Select(page);frame.Measure(size);frame.Arrange(new Rect(new Point(0,0),size));frame.UpdateLayout();
                pass=pass && frame.ActualWidth==610 && frame.ActualHeight==650;
                if(preview){
                    var visual=new RenderTargetBitmap(610,650,96,96,PixelFormats.Pbgra32);visual.Render(frame);
                    Dragon.Save(Path.Combine(Store.Root,"poses","panel-"+page+".png"),visual);
                }
            }
            Check(pass,"all four WPF pages can build and lay out");
            panel.Stop();
        }
        [STAThread] public static int Main(string[] args){
            Console.OutputEncoding=Encoding.UTF8;
            try{
                OAuthTest();StorageTest();ParserTests();GatewayTest().GetAwaiter().GetResult();
                UpdateTests(args[0],args.Length>2?args[2]:null);
                PoseTests(args.Length>1?args[1]:null);
                PanelTests(args.Length>1);
                return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
        }
    }
}
