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
using System.Net.Http;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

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
            var book=new Book{Active=2}; book.Api.Key="fake-api-key";book.Gateway.Key="fake-gateway-key";book.DeepSeek.Key="fake-deepseek-key";
            Store.Save("test-credentials.bin",book,true);var raw=File.ReadAllBytes(Path.Combine(Store.Root,"test-credentials.bin"));var restored=Store.Load<Book>("test-credentials.bin",true);
            Check(!Encoding.UTF8.GetString(raw).Contains("fake-gateway-key") && restored.Gateway.Key=="fake-gateway-key" && restored.Api.Key=="fake-api-key" && restored.DeepSeek.Key=="fake-deepseek-key" && !Encoding.UTF8.GetString(raw).Contains("fake-deepseek-key"),"Windows DPAPI credential storage");
            Store.SavePrefs(new Prefs{CheckStartup=false,Repository=Updates.DefaultRepo,SizePercent=157,PhysicalPosition=true,X=-900,Y=460,DisplayId="left",Appearance=Looks.MaidId,ActivityInterval=180});var prefs=Store.Load<Prefs>("desktop.json",false);
            Check(prefs.Repository==Updates.DefaultRepo && prefs.SizePercent==157 && prefs.PhysicalPosition && prefs.X==-900 && prefs.Y==460 && prefs.DisplayId=="left" && prefs.Appearance==Looks.MaidId && Rhythm.Read(prefs)==180,"size, motion interval, physical position, display and appearance round trip");
        }
        static void ClientTests(){
            const string storeApp="Example.ChatGPT_0123456789abc!ChatGPT";
            const string codex="OpenAI.Codex_2p2nqsd0c76g0!App";
            string local=Path.Combine(Store.Root,"DeepSeek test client.exe");File.WriteAllBytes(local,new byte[]{0});
            var started=new List<string>();Action<string> launch=started.Add;
            var prefs=new Prefs();
            Store.Save("legacy-click-prefs.json",new {SizePercent=150},false);prefs=Store.Load<Prefs>("legacy-click-prefs.json",false);
            ClientApps.Dispatch(prefs,launch);prefs.DoubleClick=27;ClientApps.Dispatch(prefs,launch);
            Check(ClientApps.Read(prefs)==DoubleClickAction.Chat && started.Count==0,"older and malformed preferences default to internal chat without launching anything");
            prefs.DoubleClick=(int)DoubleClickAction.ChatGPT;
            Reject(()=>ClientApps.Dispatch(prefs,launch),"unset client does not launch an app or website");
            ClientApps.SetTarget(prefs,DoubleClickAction.ChatGPT,storeApp);
            ClientApps.SetTarget(prefs,DoubleClickAction.DeepSeek,local);
            Store.Save("client-prefs.json",prefs,false);prefs=Store.Load<Prefs>("client-prefs.json",false);
            ClientApps.Dispatch(prefs,launch);ClientApps.Dispatch(prefs,launch);
            prefs.DoubleClick=(int)DoubleClickAction.DeepSeek;
            Store.Save("client-prefs.json",prefs,false);prefs=Store.Load<Prefs>("client-prefs.json",false);
            ClientApps.Dispatch(prefs,launch);
            Check(started.SequenceEqual(new[]{storeApp,storeApp,local}) && ClientApps.Target(prefs,DoubleClickAction.ChatGPT)==storeApp,"mode and both targets persist; repeated clicks go straight to the saved client only");
            File.Delete(local);
            Reject(()=>ClientApps.Dispatch(prefs,launch),"removed client is not launched");
            foreach(string invalid in new[]{"https://chatgpt.com","https://chatgpt.com/i.exe","chatgpt://open","C:\\chatgpt.url","C:\\chatgpt.exe -arg","\\\\server\\share\\client.exe",codex})
                Reject(()=>ClientApps.Validate(invalid),"rejected URL, shortcut, command line, UNC or mistaken Codex target");
            Check(ClientApps.IsCandidate(DoubleClickAction.ChatGPT,"ChatGPT",storeApp) &&
                  !ClientApps.IsCandidate(DoubleClickAction.ChatGPT,"ChatGPT",codex) &&
                  !ClientApps.IsCandidate(DoubleClickAction.DeepSeek,"ChatGPT",storeApp),"start menu labels alone cannot mistake Codex for ChatGPT");
            Check(Entry.RaiseName!=@"Local\BailuPet.Show.7BBAE7DE","smoke tests are isolated from the running app's single-instance event");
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
        static async Task NetworkTests(){
            Entry.ConfigureNetworking();
            Check(String.IsNullOrEmpty(AppDomain.CurrentDomain.SetupInformation.TargetFrameworkName) &&
                ServicePointManager.SecurityProtocol==SecurityProtocolType.SystemDefault && ServicePointManager.ServerCertificateValidationCallback==null,
                "unversioned host uses Windows TLS negotiation and certificate validation");
            // v1.3.0 opened the socket but failed before sending a TLS handshake. This local
            // listener never provides a certificate; no account, DNS, or public service needed.
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
            using(var timeout=new CancellationTokenSource(8000))try{
                var accept=listener.AcceptTcpClientAsync();
                var request=Net.Http("https://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/test",null,null,timeout.Token);
                await Task.WhenAny(accept,request);
                Check(accept.IsCompleted,"HTTPS transport connects to local fixture");
                using(var client=await accept){
                    client.ReceiveTimeout=4000;
                    Check(client.GetStream().ReadByte()==22,"HTTPS starts a TLS handshake from the real HTTP client");
                    listener.Stop();
                }
                Reject(()=>request.GetAwaiter().GetResult(),"closed TLS handshake cannot return a successful response");
            }finally{listener.Stop();}
            const string secret="must-not-appear";
            Func<WebExceptionStatus,string> reason=s=>Net.Error(new HttpRequestException(secret,new WebException(secret,s)));
            Check(reason(WebExceptionStatus.NameResolutionFailure).Contains("DNS") && reason(WebExceptionStatus.ProxyNameResolutionFailure).Contains("代理") &&
                reason(WebExceptionStatus.SecureChannelFailure).Contains("TLS") && reason(WebExceptionStatus.TrustFailure).Contains("证书") &&
                reason(WebExceptionStatus.Timeout).Contains("超时") && !reason(WebExceptionStatus.ReceiveFailure).Contains(secret),"DNS, proxy, TLS, certificate and timeout diagnostics exclude exception details");
            Check(Net.Error(new HttpRequestException(secret,new WebException(secret,new SocketException((int)SocketError.ConnectionRefused),WebExceptionStatus.ConnectFailure,null))).Contains("拒绝"),"nested socket refusal is distinguishable from TLS");
            Check(Net.ReleaseError(403).Contains("GitHub") && Net.ReleaseError(429).Contains("429") && Net.ReleaseError(404).Contains("仓库"),"GitHub response errors are not model or API key errors");
        }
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
                stub=Stub(server,"GET /v1/models ",b.Gateway.Key,"{}",null,401);bool denied=false;
                try{await Net.Models(b,2,timeout.Token);}catch(Notice ex){denied=ex.Message.Contains("401") && !ex.Message.Contains(b.Gateway.Key);}await stub;
                Check(denied,"model authentication failures are distinct from transport errors");
            }finally{server.Stop();}
        }
        static BitmapSource Pose(int edge,double fold,bool walking,bool nap,double t,bool lean=false,int scale=1,int dir=1,Mood mood=Mood.Calm,Gesture gesture=Gesture.None,double progress=.43){
            var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using(var c=visual.RenderOpen()){
                c.PushTransform(new ScaleTransform(scale,scale));
                PetCanvas.DrawPose(c,nap?Mood.Sleep:mood,t,walking,dir,nap,false,false,edge,fold,lean,t,scale*320,gesture,progress);
                c.Pop();
            }
            var b=new RenderTargetBitmap(256*scale,280*scale,96,96,PixelFormats.Pbgra32);b.Render(visual);return b;
        }
        static int Pixels(BitmapSource b){var p=new byte[256*280*4];b.CopyPixels(p,256*4,0);return Enumerable.Range(0,p.Length/4).Count(i=>p[4*i+3]>64);}
        static int Sole(BitmapSource b,bool right,int from=105,int at=128,int to=151){
            int w=b.PixelWidth;var p=new byte[w*b.PixelHeight*4];b.CopyPixels(p,w*4,0);
            for(int y=b.PixelHeight-1;y>=0;y--)for(int x=(right?at:from)*3;x<(right?to:at)*3;x++)if(p[(y*w+x)*4+3]>160)return y;
            return -1;
        }
        static byte[] PoseBytes(BitmapSource image){int stride=image.PixelWidth*4;var data=new byte[stride*image.PixelHeight];image.CopyPixels(data,stride,0);return data;}
        static double UpperCenter(BitmapSource bitmap){
            var px=PoseBytes(bitmap);int w=bitmap.PixelWidth,h=bitmap.PixelHeight;long weight=0,total=0;
            for(int y=0;y<(int)(h*.41);y++)for(int x=0;x<w;x++){int a=px[(y*w+x)*4+3];total+=a;weight+=a*x;}
            return weight/(double)total;
        }
        static void CharacterMotion(string look){
            var neutral=Pose(0,0,false,false,.6,false,2);
            var key=PoseBytes(neutral);var used=new List<byte[]>{key};
            foreach(var mood in new[]{Mood.Wink,Mood.Squint,Mood.Yawn}){
                var picture=Pose(0,0,false,false,.6,false,2,1,mood);var bytes=PoseBytes(picture);
                Check(!used.Any(p=>p.SequenceEqual(bytes)),"visibly distinct "+mood+" expression: "+look);used.Add(bytes);
                if(Preview)SavePose(look+"-"+mood,picture);
            }
            foreach(var motion in new[]{Gesture.Nod,Gesture.Shake,Gesture.Look,Gesture.Stretch,Gesture.Hop}){
                var picture=Pose(0,0,false,false,.6,false,2,1,Mood.Calm,motion);var bytes=PoseBytes(picture);
                Check(!used.Any(p=>p.SequenceEqual(bytes)),"visibly distinct "+motion+" gesture: "+look);used.Add(bytes);
                if(Preview)SavePose(look+"-"+motion,picture);
            }
            if(look!=Looks.CustomId){
                var right=Pose(0,0,true,false,Math.PI*.5,false,2,1);var left=Pose(0,0,true,false,Math.PI*.5,false,2,-1);
                Check(UpperCenter(right)>UpperCenter(left)+5,"upper body leads in both walking directions: "+look);
                if(Preview){SavePose(look+"-heading-right",right);SavePose(look+"-heading-left",left);SavePose(look+"-neutral",neutral);}
            }
        }
        static void SavePose(string key,BitmapSource bitmap){var folder=Path.Combine(Store.Root,"poses");Directory.CreateDirectory(folder);Dragon.Save(Path.Combine(folder,key+".png"),bitmap);}
        static void PoseTests(string skin){
            if(skin!=null){
                Skin.InspectHost(skin);Whale.InspectHost(skin);Check(Skin.Load() && Skin.Embedded,"verified original artwork in the actual EXE");
                int count=0;int w=Skin.Hd?2304:384;Skin.Muted=false;
                for(int i=0;i<7;i++){var b=Skin.Get((Mood)i,w);if(b.PixelWidth==w && b.PixelHeight==w*5/4)count++;}
                Check(count==7,"all seven expressions decode at "+w+" x "+w*5/4);
                int width=Skin.Get(Mood.Calm).PixelWidth;var a=new byte[width*width*5];var f=new byte[a.Length];Skin.Muted=true;Skin.Get(Mood.Calm).CopyPixels(a,width*4,0);Skin.Muted=false;Skin.Get(Mood.Calm).CopyPixels(f,width*4,0);
                Check(!a.SequenceEqual(f)&&Enumerable.Range(0,a.Length/4).All(i=>a[i*4+3]==f[i*4+3]),"display colors can be softened without changing PNG opacity");Skin.Muted=true;
                var left=Pose(0,0,true,false,Math.PI/2,false,3);var right=Pose(0,0,true,false,3*Math.PI/2,false,3);
                int farA=Sole(left,false,117,123,141),nearA=Sole(left,true,117,134,141),farB=Sole(right,false,117,123,141),nearB=Sole(right,true,117,134,141);
                Check(nearA>farA+17 && farB>nearB+17,"dragon shoes alternately leave the ground, without static feet behind them ("+farA+","+nearA+" / "+farB+","+nearB+")");
                var leaning=Pose(0,0,false,false,0,true,3);
                Check(Sole(leaning,false)>=837 && Sole(leaning,true)>=837,"both hands touch the ledge");
            }else{
                var host=Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BailuPet.exe"));
                Check(!host.GetManifestResourceNames().Any(x=>x.StartsWith("Bailu.")),"public host includes no artwork");
            }
            var frame=Pose(0,0,false,false,.2);var walking=Pose(0,0,true,false,.73);
            CharacterMotion(Skin.Present?Looks.DragonId:Looks.CloudId);
            var a1=new byte[256*280*4];var a2=new byte[a1.Length];frame.CopyPixels(a1,256*4,0);walking.CopyPixels(a2,256*4,0);
            Check(!a1.SequenceEqual(a2),"walking motion changes the transparent pose");
            Check(Pixels(Pose(0,0,false,true,.5))>2500,"sleeping pose and cloud render");
            int stand=Pixels(frame);
            Check(stand>3000,"transparent idle pose renders");
            for(int edge=-1;edge<=1;edge++){
                int peek=Pixels(Pose(edge,1,false,false,.2));Check(peek>1000 && peek<stand*.68,"peek clips body at edge "+edge);
            }
            if(Preview){
                string folder=Path.Combine(Store.Root,"poses");Directory.CreateDirectory(folder);
                for(int i=0;i<8;i++)Dragon.Save(Path.Combine(folder,"stride"+i+".png"),Pose(0,0,true,false,Math.PI*i/4,false,3));
                Dragon.Save(Path.Combine(folder,"rest.png"),Pose(0,0,false,false,0,true,3));
                Dragon.Save(Path.Combine(folder,"still.png"),Pose(0,0,false,false,0,false,3));
                Dragon.Save(Path.Combine(folder,"stand.png"),Pose(0,0,false,false,.2));
                Dragon.Save(Path.Combine(folder,"nap.png"),Pose(0,0,false,true,.5));
                Dragon.Save(Path.Combine(folder,"left.png"),Pose(-1,1,false,false,.2));
                Dragon.Save(Path.Combine(folder,"bottom.png"),Pose(0,1,false,false,.2));
                Dragon.Save(Path.Combine(folder,"right.png"),Pose(1,1,false,false,.2));
                Dragon.Save(Path.Combine(folder,"walk.png"),Pose(0,0,true,false,.73));
                for(int i=0;i<7;i++)Dragon.Save(Path.Combine(folder,"face"+i+".png"),Dragon.Render(384,(Mood)i,false));
            }
        }
        static void WhaleTests(bool embedded){
            Whale.Load();
            Check(embedded==Whale.Has(Looks.MaidId) && embedded==Whale.Has(Looks.BasinId),"both whale outfits bundled only in personal host");
            if(!embedded)return;
            string old=Looks.Current;
            try{
                foreach(var costume in new[]{Looks.MaidId,Looks.BasinId}){
                    Looks.Current=costume;bool maid=costume==Looks.MaidId;
                    int width=maid?2263:2381;
                    var faces=new HashSet<string>();
                    for(int i=0;i<7;i++){
                        var art=Whale.Get(costume,(Mood)i,4000);
                        if(art.PixelWidth!=width || art.PixelHeight!=2880 || art.Format!=PixelFormats.Pbgra32)throw new Exception("Whale HD decode");
                        var thumb=Dragon.Render(120,(Mood)i,true);
                        var buf=new byte[120*120*4];thumb.CopyPixels(buf,120*4,0);
                        using(var sha=SHA256.Create())faces.Add(Convert.ToBase64String(sha.ComputeHash(buf)));
                    }
                    Check(Whale.HasHD(costume) && faces.Count==7 && Whale.Get(costume,Mood.Calm,400).PixelWidth==768,"seven distinct HD expressions and DPI decode tiers: "+costume);
                    var left=Pose(0,0,true,false,Math.PI/2,false,3);
                    var right=Pose(0,0,true,false,3*Math.PI/2,false,3);
                    int from=maid?102:114,leftEdge=maid?113:124,rightEdge=maid?121:134,to=maid?137:146;
                    int a=Sole(left,false,from,leftEdge,to),b=Sole(left,true,from,rightEdge,to),d=Sole(right,false,from,leftEdge,to),e=Sole(right,true,from,rightEdge,to);
                    Check(b>a+11 && d>e+11,"whale shoes alternately leave the ground: "+costume+" ("+a+","+b+" / "+d+","+e+")");
                    CharacterMotion(costume);
                    var lean=Pose(0,0,false,false,0,true,3);
                    Check(Sole(lean,false,102,128,154)>=837 && Sole(lean,true,102,128,154)>=837,"whale supports both hands at the ledge: "+costume);
                    Check(Pixels(Pose(0,1,false,false,0))<Pixels(Pose(0,0,false,false,0))*.55,"whale supports edge hiding: "+costume);
                    if(Preview){
                        string folder=Path.Combine(Store.Root,"poses");
                        Dragon.Save(Path.Combine(folder,costume+"-walk-a.png"),left);Dragon.Save(Path.Combine(folder,costume+"-walk-b.png"),right);
                        Dragon.Save(Path.Combine(folder,costume+"-perch.png"),lean);
                        Dragon.Save(Path.Combine(folder,costume+"-idle.png"),Pose(0,0,false,false,.2,false,3));
                    }
                }
            }finally{Looks.Current=old;}
        }
        static void FixtureImage(string name,int w,int h,bool jpeg=false){
            int stride=w*4, len=stride*h;var p=new byte[len];
            for(int i=0;i<len;i+=4){p[i]=230;p[i+1]=155;p[i+2]=205;p[i+3]=255;}
            var image=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,p,stride);
            if(jpeg){var enc=new JpegBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));using(var f=File.Create(name))enc.Save(f);}
            else Dragon.Save(name,image);
        }
        static void CustomTests(){
            var root=Path.Combine(Store.Root,"test-art");Directory.CreateDirectory(root);
            string tall=Path.Combine(root,"figure.png"),wide=Path.Combine(root,"wide.jpg"),zip=Path.Combine(root,"valid.zip"),bad=Path.Combine(root,"bad.zip");
            FixtureImage(tall,134,314);FixtureImage(wide,180,78,true);
            foreach(string file in new[]{zip,bad})if(File.Exists(file))File.Delete(file);
            var single=CustomSkin.Import(wide,CancellationToken.None);
            Check(single.Picture(Mood.Grumpy,false,false,0).PixelWidth==180 && single.Picture(Mood.Yawn,false,false,0).PixelWidth==180 && single.StepCount==0,"JPG imports with fallback poses and preserved aspect ratio");
            using(var a=ZipFile.Open(zip,ZipArchiveMode.Create)){
                a.CreateEntryFromFile(tall,"sub/stand.png");a.CreateEntryFromFile(wide,"rest.jpg");a.CreateEntryFromFile(wide,"walk_10.jpg");a.CreateEntryFromFile(tall,"walk_2.png");a.CreateEntryFromFile(wide,"sad.jpg");a.CreateEntryFromFile(wide,"wink.jpg");
            }
            var custom=CustomSkin.Import(zip,CancellationToken.None);
            Check(custom.StepCount==2 && custom.Expressions==3 && custom.HasRest && custom.Picture(Mood.Calm,true,false,.01).PixelWidth==134 && custom.Picture(Mood.Calm,true,false,-.1).PixelWidth==180 && custom.Picture(Mood.Wink,false,false,0).PixelWidth==180,"ZIP uses its own sorted walk, rest and expression frames first");
            var old=Looks.Current; Looks.Custom=custom;
            try{
                Looks.Current=Looks.CustomId;
                Check(Pixels(Pose(0,0,false,true,2))>1500 && Pixels(Pose(0,0,false,false,0,true))>2000,"custom sleep and rest render without a dragon rig");
                Looks.Custom=single;
                Check(!PoseBytes(Pose(0,0,true,false,.85)).SequenceEqual(PoseBytes(Pose(0,0,true,false,1.7))) &&
                    Pixels(Pose(-1,1,false,false,.6))<Pixels(Pose(0,0,false,false,.6)),"single image gets generic directional walking and edge hiding");
                CharacterMotion(Looks.CustomId);
                using(var a=ZipFile.Open(bad,ZipArchiveMode.Create))a.CreateEntryFromFile(tall,"../stand.png");
                Reject(()=>CustomSkin.Import(bad,CancellationToken.None),"ZIP with traversal is rejected without touching active skin");
                var restored=CustomSkin.Restore();Check(restored!=null && restored.StepCount==2 && restored.Picture(Mood.Tears,false,false,0).PixelWidth==180,"custom skin can be restored from local DPAPI cache");
                CustomSkin.Reset();Check(CustomSkin.Restore()==null && File.Exists(tall) && File.Exists(zip),"removal clears cache, not original files");
            }finally{Looks.Current=old;Looks.Custom=null;CustomSkin.Reset();}
        }
        static async Task DeepSeekTests(){
            var book=Store.Json.Deserialize<Book>("{\"Active\":2,\"Gateway\":{\"Key\":\"gateway-fixture\"}}");book.Pin();
            Check(book.Active==2 && book.Get(2).Key=="gateway-fixture" && book.DeepSeek!=null,"older gateway profiles retain the provider index");
            book.DeepSeek.Key="old-test-value";book.DeepSeek.Model="old-model";book.Active=Book.DeepSeekWeb;book.Pin();
            Reject(()=>book.Get(3),"DeepSeek web profile cannot be used as an API endpoint");
            try{await Net.Models(book,3,CancellationToken.None);throw new Exception("Unexpected DeepSeek API model list");}
            catch(Notice){Check(true,"DeepSeek never requests an API model list");}
            try{await Net.Reply(book,3,new List<Line>(),null,CancellationToken.None);throw new Exception("Unexpected DeepSeek API chat");}
            catch(Notice){Check(true,"DeepSeek web chat does not submit legacy credentials");}
            Check(DeepSeekPage.Trusted(DeepSeekPage.Home) && DeepSeekPage.Trusted("https://chat.deepseek.com/sign_in") &&
                new[]{"http://chat.deepseek.com/","https://chat.deepseek.com:8080/","https://chat.deepseek.com.example.org/",
                "https://test@chat.deepseek.com/","https://example.org/","file:///document.html",null}.All(x=>!DeepSeekPage.Trusted(x)),"web login is limited to the official HTTPS origin");
        }
        static void PackTests(string skin){
            Reject(()=>CommunityArt.Save(Looks.BasinId,null,CancellationToken.None),"unknown cache type rejected");
            Reject(()=>CommunityArt.Save(Looks.DragonId,new byte[0][],CancellationToken.None),"incomplete expression set rejected");
            if(skin==null)return;
            var host=Assembly.ReflectionOnlyLoadFrom(skin);
            foreach(string id in new[]{Looks.DragonId,Looks.MaidId}){
                bool dragon=id==Looks.DragonId;
                var names=dragon?new[]{"stand","happy","shy","surprised","angry","sad_teary","sleepy_confused"}:
                    new[]{"pet_stand","pet_face_happy","pet_face_shy","pet_face_surprised","pet_face_angry","pet_face_sad","pet_face_confused"};
                var pack=names.Select(name=>{
                    using(var stream=host.GetManifestResourceStream((dragon?"Bailu.original.":"Bailu.whale.maid.original.")+name+".png"))
                    using(var ms=new MemoryStream()){stream.CopyTo(ms);return ms.ToArray();}
                }).ToArray();
                var output=Path.Combine(Store.Root,"art-"+id+".bin");
                try{
                    CommunityArt.Save(id,pack,CancellationToken.None);
                    var stored=CommunityArt.Read(id);
                    Check(stored!=null && stored.Length==7 && Enumerable.Range(0,7).All(i=>stored[i].SequenceEqual(pack[i])),id+": public art survives a verified cache reload");
                    pack[6][32]^=1;
                    Reject(()=>CommunityArt.Save(id,pack,CancellationToken.None),id+": a corrupt final expression cannot replace the cache");
                    try{CommunityArt.Save(id,pack,new CancellationToken(true));throw new Exception("Cancellation ignored");}catch(OperationCanceledException){}
                    Check(CommunityArt.Read(id)[6].SequenceEqual(stored[6]),id+": cancelled downloads preserve the last good pack");
                    File.WriteAllBytes(output,new byte[]{1,2,3});Check(CommunityArt.Read(id)==null,id+": damaged cache falls back to a new download");
                }finally{if(File.Exists(output))File.Delete(output);}
            }
        }
        static bool In(Rect outer,Rect inner){return inner.Left>=outer.Left && inner.Top>=outer.Top && inner.Right<=outer.Right && inner.Bottom<=outer.Bottom;}
        static bool Preview{get{return Environment.GetEnvironmentVariable("BAILU_PREVIEW")=="1";}}
        static void DesktopTests(){
            Check(Rhythm.Read(new Prefs())==240 && Rhythm.Read(new Prefs{ActivityInterval=0})==240 &&
                Rhythm.Limit(1)==30 && Rhythm.Limit(99999)==900 && Rhythm.Label(75)=="1 分钟 15 秒","activity interval default, bounds and readable units");
            var center=new Display("A",new Rect(0,0,1920,1080),new Rect(0,0,1920,1040),true,96);
            var left=new Display("B",new Rect(-1600,-200,1600,1000),new Rect(-1600,-200,1600,960),false,120);
            var right=new Display("C",new Rect(1920,270,1440,900),new Rect(1920,270,1440,852),false,144);
            var above=new Display("D",new Rect(280,-900,1280,900),new Rect(280,-900,1280,852),false,168);
            var below=new Display("E",new Rect(-400,1080,1600,900),new Rect(-400,1080,1600,850),false,192);
            var away=new Display("F",new Rect(3500,0,800,600),Rect.Empty,false,96);
            var tiny=new Display("I",new Rect(0,0,138,125),new Rect(0,0,138,110),false,240);
            var map=new DisplayMap(new List<Display>{left,center,right,above,below,away});
            Check(map.Primary==center && map.At(new Point(-500,-50))==left && map.At(new Point(0,200))==center && map.At(new Point(1920,300))==right,"negative physical coordinates and exclusive screen seams");
            Check(map.HasNeighborAt(center,-1,new Point(1,240)) && !map.HasNeighborAt(center,-1,new Point(1,850)) && map.HasNeighborAt(center,0,new Point(450,1039)),"interior edge detection does not hide a pet at a screen seam");
            var r=new Random(33);bool local=true;
            foreach(var d in map.All)foreach(int percent in new[]{50,100,200}){
                var sz=d.Fit(percent);var pt=DisplayMap.Home(d,sz);
                for(int j=0;j<1000;j++){
                    var q=Rhythm.Stroll(d,sz,pt,r);
                    local&=In(d.Work,DisplayMap.Frame(q,sz)) && q.Y==pt.Y && Math.Abs(pt.X-q.X)<=Rhythm.Reach(d,sz);
                    pt=q;
                }
            }
            Check(local,"18,000 local short strolls stay on-screen");
            double f=.14*Gait.Cycle,w=205,distance=13,advance=Gait.Advance(f,distance,w);
            var previous=Gait.Foot(f,false);var plant=Gait.Foot(advance,false);var swing=Gait.Foot(advance,true);
            Check(Math.Abs((plant.X-previous.X)*w/256+distance)<.0001 && plant.Lift==0 && swing.Lift>.3,
                "planted foot stays at the same world X while the other leg swings forward");
            int[] naps=Enumerable.Range(0,2000).Select(i=>Rhythm.NapLength(r)).ToArray();
            Check(naps.Min()==95 && naps.Max()==155,"automatic naps last 95–155 seconds");
            var original=new Point(400,580);Size oldSize=center.Fit(100),newSize=center.Fit(177);
            Check(center.Fit(50).Width==90 && center.Fit(200).Width==360 && right.Fit(100).Width==270 && tiny.Fit(200).Height<=110,"scale endpoints, monitor DPI and fit on tiny work areas");
            Check(DisplayMap.Dock(center,newSize,original)==original && DisplayMap.Frame(original,oldSize).Bottom==DisplayMap.Frame(original,newSize).Bottom,"resize keeps feet anchored on the current screen");
            var cursor=new Point(1940,485);Point grip=new Point(.3,.65);Size size=right.Fit(130);
            var dragged=DisplayMap.Frame(DisplayMap.DragFeet(cursor,grip,size),size);
            var actual=DisplayMap.Grab(dragged,cursor);
            Check(Math.Abs(actual.X-grip.X)<.01 && Math.Abs(actual.Y-grip.Y)<.01 && dragged.Left<1920,"drag keeps the grabbed point attached across DPI and may straddle a seam");
            var settled=DisplayMap.Dock(right,size,DisplayMap.DragFeet(cursor,grip,size));
            Check(In(right.Work,DisplayMap.Frame(settled,size)),"drop settles fully onto the pointer's display");
            var remaining=new DisplayMap(new List<Display>{center});
            Check(remaining.AtFeet(settled)==center && In(center.Work,DisplayMap.Frame(DisplayMap.Dock(center,oldSize,settled),oldSize)),"unplugged screen position falls back to a surviving work area");
            var old=Store.Json.Deserialize<Prefs>("{\"X\":-300,\"Y\":400,\"Size\":3,\"CrossDisplays\":true}");
            Check(PetSizing.Read(old)==170 && old.DisplayId=="" && PetSizing.SavedFeet(old,1.25)==new Point((-300+153)*1.25,(400+306*PetSizing.Aspect)*1.25),"v1.0 size and legacy logical desktop position migrate");
        }
        static object CallPet(Pet pet,string method,params object[] args){return typeof(Pet).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(pet,args);}
        static object PetField(Pet pet,string name){return typeof(Pet).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(pet);}
        static void PetField(Pet pet,string name,object value){typeof(Pet).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pet,value);}
        static double PetTime(Pet pet){return ((System.Diagnostics.Stopwatch)PetField(pet,"watch")).Elapsed.TotalSeconds;}
        static void PetBehaviorTests(Pet pet){
            var display=new Display("fixture",new Rect(-1600,0,1600,920),new Rect(-1600,0,1600,880),true,144);
            PetField(pet,"displays",new DisplayMap(new List<Display>{display}));
            Point home=new Point(-520,800);CallPet(pet,"OnDisplay",display,home);
            CallPet(pet,"Sleep",false);
            var end=(double)PetField(pet,"until")-PetTime(pet);
            Check((Act)PetField(pet,"mode")==Act.Nap && end>=Rhythm.MinNap-.1 && end<=Rhythm.MaxNap,"long nap uses its own clock, not the idle timer");
            PetField(pet,"until",0d);CallPet(pet,"Tick",pet,EventArgs.Empty);
            var art=(PetCanvas)PetField(pet,"art");
            Check((Act)PetField(pet,"mode")==Act.Wake && art.Mood==Mood.Yawn && !art.Walk,"natural wake starts with a stationary yawn/stretch");
            PetField(pet,"until",0d);CallPet(pet,"Tick",pet,EventArgs.Empty);
            var at=(Point)PetField(pet,"goal");var size=display.Fit(pet.ScalePercent);
            Check((Act)PetField(pet,"mode")==Act.Walk && art.Direction==Math.Sign(at.X-home.X) && (Perch)PetField(pet,"perch")==Perch.None &&
                at.Y==home.Y && (at-home).Length<=Rhythm.Reach(display,size)*.51+.01 && In(display.Work,DisplayMap.Frame(at,size)),"wake walks a short distance on the same screen, facing the destination");
            CallPet(pet,"WalkStep",PetTime(pet),12d);
            end=(double)PetField(pet,"until");
            Check((Act)PetField(pet,"mode")==Act.Idle && end-PetTime(pet)>239,"after the wake walk the configured idle interval starts again");
            CallPet(pet,"Fidget");Check((double)PetField(pet,"until")==end && (Point)PetField(pet,"feet")==at,"an in-place fidget does not move the window or restart the idle countdown");
            pet.Options.Roam=false;CallPet(pet,"Sleep",true);
            Check(double.IsPositiveInfinity((double)PetField(pet,"until")),"manual nap waits until the user wakes the pet");
            CallPet(pet,"BuildMenu");var menu=(Forms.ContextMenuStrip)PetField(pet,"menu");
            menu.Items.OfType<Forms.ToolStripMenuItem>().Single(x=>x.Text=="叫醒她").PerformClick();
            Check((Act)PetField(pet,"mode")==Act.Wake,"menu wake takes the same wake-up animation path");
            CallPet(pet,"FinishWake");
            Check((Act)PetField(pet,"mode")==Act.Idle && (Point)PetField(pet,"feet")==at,"waking with automatic roaming disabled stays put");
            pet.Options.Roam=true;PetField(pet,"displays",null);
        }
        static void MenuTests(Pet pet){
            var menu=(Forms.ContextMenuStrip)PetField(pet,"menu");var tray=(Forms.NotifyIcon)PetField(pet,"tray");
            CallPet(pet,"BuildMenu");
            var oldLook=Looks.Current;var header=(PetMenuPortrait)menu.Items[0];
            Check(menu==tray.ContextMenuStrip && header.HasPicture && header.AccessibleName==Looks.Label(oldLook) && !header.CanSelect,
                "shared tray and pet menu photocard follows the selected character and does not consume keyboard navigation");
            var labels=menu.Items.OfType<Forms.ToolStripMenuItem>().ToDictionary(i=>i.Text);
            Check(labels["换个表情"].DropDownItems.Count==10 && labels["做个动作"].DropDownItems.Count==5 && labels.ContainsKey("检查更新…"),
                "both right-click entry points offer ten expressions, five gestures and the update shortcut");
            var before=pet.Options;
            pet.Options=new Prefs{Appearance=oldLook,SizePercent=155,ActivityInterval=420,DoubleClick=2,Roam=false,Nap=false,Always=false,DisplayId="fixture",X=-625,Y=688,
                PhysicalPosition=true,CheckStartup=false,DeepSeekClient=@"C:\Example\DeepSeek.exe"};
            var expected=Store.Json.Deserialize<Prefs>(Store.Json.Serialize(pet.Options));expected.Appearance=Looks.CustomId;
            try{
                var skin=CustomSkin.Import(Path.Combine(Store.Root,"test-art","figure.png"),CancellationToken.None);
                pet.UseImported(skin);CallPet(pet,"BuildMenu");
                var actual=Store.Load<Prefs>("desktop.json",false);
                Check(Store.Json.Serialize(expected)==Store.Json.Serialize(actual) && Looks.Custom==skin,"import only changes appearance and inherits every saved behavior option and position");
                Check(((PetMenuPortrait)menu.Items[0]).AccessibleName=="自定义形象" && ((PetMenuPortrait)menu.Items[0]).HasPicture && !header.HasPicture,
                    "imported portrait replaces the old picture; old menu bitmaps are disposed");
            }finally{CustomSkin.Reset();Looks.Custom=null;Looks.Current=oldLook;pet.Options=before;pet.Save();}
        }
        static void UiWait(int ms){
            var frame=new DispatcherFrame();var end=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromMilliseconds(ms)};
            end.Tick+=(s,e)=>{end.Stop();frame.Continue=false;};end.Start();Dispatcher.PushFrame(frame);
        }
        static void PlaceForTest(Pet pet,Display d){
            CallPet(pet,"Idle");CallPet(pet,"OnDisplay",d,DisplayMap.Home(d,d.Fit(pet.ScalePercent)));
        }
        static void NativeDesktopTests(Pet pet,Panel panel){
            pet.Options=new Prefs{CheckStartup=false,Roam=false,Nap=false};pet.Panel=panel;
            pet.Show();UiWait(160);var hwnd=new WindowInteropHelper(pet).Handle;var screens=Desktop.Snapshot();
            foreach(var display in screens.All)Console.WriteLine("DISPLAY: "+display.Id+" / "+display.Bounds+" / work "+display.Work+" / "+display.Dpi+" DPI");
            RectangleChecks(pet,hwnd,screens.Primary);
            var testDisplay=screens.All.Last();
            PlaceForTest(pet,testDisplay);UiWait(150);var before=Desktop.WindowRect(hwnd);
            panel.Select(3);
            var slider=(Slider)typeof(Panel).GetField("petScale",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(panel);
            slider.Value=177;UiWait(470);
            var after=Desktop.WindowRect(hwnd);var saved=Store.Load<Prefs>("desktop.json",false);
            Check(before.Bottom==after.Bottom && after.Width==testDisplay.Fit(177).Width && In(testDisplay.Work,after) && saved.SizePercent==177,"live slider resizes on the selected display, anchors the bottom and saves");
            pet.ScaleTo(100);Check(slider.Value==100,"preset size change updates the existing slider");
            panel.Open(3,testDisplay,new Point(after.Left,after.Top));UiWait(150);
            var panelHwnd=new WindowInteropHelper(panel).Handle;
            Check(In(testDisplay.Work,Desktop.WindowRect(panelHwnd)) && Desktop.Dpi(panelHwnd)==testDisplay.Dpi,"settings panel opens within the pet's display at the correct DPI");
            var gear=(Button)typeof(Panel).GetField("gear",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(panel);
            gear.Focus();gear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UiWait(120);
            Check(gear.ContextMenu.IsOpen && gear.ContextMenu.IsVisible,"gear button opens the anchored WPF menu");
            gear.ContextMenu.IsOpen=false;
            var context=(Forms.ContextMenuStrip)PetField(pet,"menu");
            CallPet(pet,"ShowPetMenu",new Point(testDisplay.Work.Left+30,testDisplay.Work.Top+50));UiWait(100);
            Check(context.Visible && context.Items[0] is PetMenuPortrait && context.Height>100,"desktop right-click opens the shared themed menu via the native popup");
            context.Close();
            panel.Select(0);UiWait(120);
            Point at;Size small;bool found=panel.ChatLedge(testDisplay,testDisplay.Fit(100),out at,out small);
            Check(found,"composer reports a physical top edge on its own display");
            CallPet(pet,"OnDisplay",testDisplay,at);CallPet(pet,"Rest",Perch.Chat,false);UiWait(200);
            Check((Act)PetField(pet,"mode")==Act.Rest && Desktop.WindowRect(hwnd).Bottom==at.Y,"nearby pet rests exactly above typing area");
            pet.ChatReaction(Mood.Happy);pet.ScaleTo(200);UiWait(150);
            Check((Act)PetField(pet,"mode")==Act.Rest && Desktop.WindowRect(hwnd).Bottom==at.Y,"reply and resize keep the perch");
            var pr=Desktop.WindowRect(panelHwnd);Desktop.Move(panelHwnd,new Point(pr.Left-18,pr.Top-10));UiWait(150);
            panel.ChatLedge(testDisplay,testDisplay.Fit(200),out at,out small);
            Check(Desktop.WindowRect(hwnd).Bottom==at.Y && Math.Abs(Desktop.WindowRect(hwnd).Right-at.X-small.Width/2)<2,"hands follow the moving composer on the same display");
            pet.ScaleTo(100);
            var room=Desktop.WindowRect(panelHwnd);
            var offset=room.Left>testDisplay.Work.Left+105?-80:80;
            Desktop.Move(panelHwnd,new Point(room.Left+offset,room.Top));UiWait(160);
            panel.ChatLedge(testDisplay,testDisplay.Fit(100),out at,out small);
            var lastAt=(Point)PetField(pet,"feet");
            CallPet(pet,"FinishVisit");
            Check((Act)PetField(pet,"mode")==Act.Walk &&
                ((Point)PetField(pet,"feet")-lastAt).Length<2 &&
                ((Point)PetField(pet,"goal")-lastAt).Length<=Rhythm.Reach(testDisplay,testDisplay.Fit(100))+2,
                "an automatic visit ends with a short step, never a teleport");
            CallPet(pet,"Idle");pet.ScaleTo(100);
            CallPet(pet,"OnDisplay",testDisplay,at);CallPet(pet,"Rest",Perch.Chat,false);UiWait(110);
            panel.Hide();UiWait(150);
            double remaining=(double)PetField(pet,"until")-((System.Diagnostics.Stopwatch)PetField(pet,"watch")).Elapsed.TotalSeconds;
            Check((Act)PetField(pet,"mode")==Act.Idle && remaining>238 && remaining<=240,"hiding chat starts a 240-second rest");
            pet.SetActivityInterval(90);
            remaining=(double)PetField(pet,"until")-((System.Diagnostics.Stopwatch)PetField(pet,"watch")).Elapsed.TotalSeconds;
            Check(remaining>89 && remaining<=90,"adjusting the interval restarts an active idle countdown");
            pet.ScaleTo(100);
            foreach(var display in screens.All){
                RectangleChecks(pet,hwnd,display);
                CallPet(pet,"Rest",Perch.Taskbar,true);UiWait(90);
                Check((Act)PetField(pet,"mode")==Act.Rest && Desktop.WindowRect(hwnd).Bottom==display.Work.Bottom,"hands align with work-area bottom on "+display.Id);
                pet.SetActivityInterval(105);
                Check((Act)PetField(pet,"mode")==Act.Rest && double.IsPositiveInfinity((double)PetField(pet,"until")),"setting interval does not interrupt a manual ledge pose");
                CallPet(pet,"Idle");
            }
            if(screens.All.Length<2){Console.WriteLine("SKIP: host has only one real monitor");return;}
            var source=screens.Primary;var target=screens.All[1];
            PlaceForTest(pet,source);UiWait(100);before=Desktop.WindowRect(hwnd);
            Point grabbed=new Point(before.Left+before.Width*.5,before.Top+before.Height*.5);
            Point pointer=new Point(target.Work.Left+target.Work.Width*.4,target.Work.Top+target.Work.Height*.45);
            CallPet(pet,"BeginGrab",grabbed);
            if(source.Bounds.Left==target.Bounds.Right || source.Bounds.Right==target.Bounds.Left){
                double seamX=source.Bounds.Left==target.Bounds.Right?target.Bounds.Right-2:target.Bounds.Left+2;
                Point edge=new Point(seamX,(Math.Max(source.Work.Top,target.Work.Top)+Math.Min(source.Work.Bottom,target.Work.Bottom))*.5);
                CallPet(pet,"Drag",edge);UiWait(100);Rect seam=Desktop.WindowRect(hwnd);
                Check(seam.Contains(edge) && seam.IntersectsWith(source.Bounds) && seam.IntersectsWith(target.Bounds),"live drag can straddle a seam");
            }
            CallPet(pet,"Drag",pointer);UiWait(150);after=Desktop.WindowRect(hwnd);
            Check(after.Contains(pointer) && after.Width==target.Fit(100).Width,"live HWND drag moves to the other display at its DPI");
            CallPet(pet,"DropGrab",pointer);UiWait(160);
            Check(In(target.Work,Desktop.WindowRect(hwnd)),"live HWND remains on the destination after mouse release");
            CallPet(pet,"Recall");UiWait(140);
            Check(In(target.Work,Desktop.WindowRect(hwnd)),"recall does not transport the pet to another screen");
            panel.Open(0,source,DisplayMap.Home(source,source.Fit(100)));UiWait(160);
            Check(!(bool)CallPet(pet,"Rest",Perch.Chat,false) && In(target.Work,Desktop.WindowRect(hwnd)),"chat on a different display cannot attract the pet");
            panel.Hide();
            bool safe=true;
            for(int j=0;j<150;j++){
                CallPet(pet,"Go",true);
                if((Act)PetField(pet,"mode")==Act.Walk){
                    var dest=(Point)PetField(pet,"goal");var pos=(Point)PetField(pet,"feet");
                    safe&=In(target.Work,DisplayMap.Frame(dest,target.Fit(100))) && (dest-pos).Length<=Rhythm.Reach(target,target.Fit(100))+.6;
                }
                CallPet(pet,"Idle");
            }
            Check(safe,"150 live automatic decisions stay close to the last manual drop");
            CallPet(pet,"Go",false);UiWait(220);
            Check((Act)PetField(pet,"mode")==Act.Walk && In(target.Work,Desktop.WindowRect(hwnd)),"manual stroll also stays on the current display");
            CallPet(pet,"Idle");panel.Hide();
            var tray=(System.Windows.Forms.NotifyIcon)PetField(pet,"tray");
            var rightClick=new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Right,1,0,0,0);
            var leftClick=new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,0,0,0);
            var idleAt=Desktop.WindowRect(hwnd);
            var listed=ClientApps.Find(DoubleClickAction.ChatGPT);
            Check(listed.All(x=>!x.Id.StartsWith("OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)),"Windows installed-app picker never lists Codex as ChatGPT");
            var selected=new List<string>();Action<string> start=selected.Add;
            CallPet(pet,"HandleDoubleClick",start);UiWait(80);
            Check(pet.Panel.IsVisible && selected.Count==0,"double-click defaults to the internal chat on desktop");
            pet.Panel.Hide();
            pet.Options.DoubleClick=(int)DoubleClickAction.ChatGPT;
            CallPet(pet,"HandleDoubleClick",start);UiWait(80);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Check(pet.Panel.IsVisible && (int)typeof(Panel).GetField("page",flags).GetValue(pet.Panel)==3 && selected.Count==0,
                "unconfigured external action opens settings without running a client");
            pet.Panel.Hide();
            pet.Options.ChatGPTClient="Example.ChatGPT_0123456789abc!ChatGPT";
            CallPet(pet,"HandleDoubleClick",start);UiWait(80);
            Check(selected.SequenceEqual(new[]{pet.Options.ChatGPTClient}) && !pet.Panel.IsVisible,"configured double-click launches only the selected external client");
            idleAt=Desktop.WindowRect(hwnd);
            CallPet(pet,"TrayClick",tray,rightClick);
            Check(pet.Panel==null || !pet.Panel.IsVisible,"tray right-click does not open the main window");
            CallPet(pet,"TrayClick",tray,leftClick);UiWait(130);
            var opened=pet.Panel;
            int page=(int)typeof(Panel).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(opened);
            Check(opened.IsVisible && page==0 && Desktop.WindowRect(hwnd)==idleAt,"tray left-click opens chat without moving the pet");
            opened.Select(3);opened.WindowState=WindowState.Minimized;UiWait(80);
            CallPet(pet,"TrayClick",tray,leftClick);UiWait(130);
            page=(int)typeof(Panel).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(opened);
            Check(opened==pet.Panel && opened.IsVisible && opened.WindowState==WindowState.Normal && page==0 && Desktop.WindowRect(hwnd)==idleAt,
                "tray left-click restores the existing window and returns to chat");
        }
        static void RectangleChecks(Pet pet,IntPtr hwnd,Display display){
            PlaceForTest(pet,display);UiWait(150);var actual=Desktop.WindowRect(hwnd);var size=display.Fit(pet.ScalePercent);
            Check(actual==DisplayMap.Frame(DisplayMap.Home(display,size),size) && Desktop.Dpi(hwnd)==display.Dpi && Math.Abs(pet.ActualWidth*VisualTreeHelper.GetDpi(pet).DpiScaleX-actual.Width)<2,
                "native frame and WPF rendering agree on "+display.Id+" at "+display.Dpi+" DPI");
        }
        static void PanelTests(bool preview){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Store.SaveBook(new Book());Store.SavePrefs(new Prefs());
            var pet=new Pet();pet.SetActivityInterval(Rhythm.DefaultPause);var panel=new Panel(pet);
            PetBehaviorTests(pet);MenuTests(pet);
            var frame=(FrameworkElement)panel.Content;
            var size=new Size(610,650);bool pass=true;
            for(int page=Panel.ChatPage;page<=Panel.HelpPage;page++){
                panel.Select(page);frame.Measure(size);frame.Arrange(new Rect(new Point(0,0),size));frame.UpdateLayout();
                pass=pass && frame.ActualWidth==610 && frame.ActualHeight==650;
                if(preview){
                    var visual=new RenderTargetBitmap(610,650,96,96,PixelFormats.Pbgra32);visual.Render(frame);
                    Dragon.Save(Path.Combine(Store.Root,"poses","panel-"+page+".png"),visual);
                }
            }
            Check(pass,"all five WPF pages can build and lay out");
            panel.Select(3);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Func<string,object> field=name=>typeof(Panel).GetField(name,flags).GetValue(panel);
            var nav=(Button[])field("nav");var gear=(Button)field("gear");var gearMenu=(ContextMenu)field("gearMenu");
            Check(nav.Select(x=>(string)x.Content).SequenceEqual(new[]{"聊天","账号与连接","外观与活动"}) && gear.Focusable && gear.ContextMenu==gearMenu && gearMenu.PlacementTarget==gear,
                "right-hand gear is focusable and updates have been moved out of primary navigation");
            var routes=gearMenu.Items.OfType<MenuItem>().ToArray();var host=(ContentControl)field("host");
            Check(routes.Select(x=>(string)x.Header).SequenceEqual(new[]{"版本更新","使用教程与帮助"}),"gear contains the two advertised menu items");
            routes[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check((int)field("page")==Panel.UpdatePage && host.Content is ScrollViewer && field("repository")!=null,"gear opens the existing update controls");
            routes[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var guide=((ScrollViewer)host.Content).Content as StackPanel;
            Check((int)field("page")==Panel.HelpPage && guide!=null && guide.Children.OfType<Border>().Count()==5 && ((TextBlock)guide.Children[0]).Text=="使用教程与帮助",
                "gear opens the local five-section help guide without browser or sign-in");
            panel.Select(Panel.AppearancePage);
            var cards=(System.Windows.Controls.Primitives.UniformGrid)field("choices");
            var names=cards.Children.Cast<Button>().Select(b=>System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            Check(names.Count>=2 && names[0].StartsWith("小龙女 · 白露") && names[1].StartsWith("大肥鱼 · 女仆装") &&
                (Skin.Embedded || names.Take(2).All(n=>n.Contains("首次下载"))),"dragon and maid are the first two choices, including in the public build");
            var click=(ComboBox)typeof(Panel).GetField("doubleClickAction",flags).GetValue(panel);
            Check(click.Items.Count==3 && click.SelectedIndex==0,"three visible double-click options; initial selection is internal chat");
            click.SelectedIndex=1;
            Check(Store.Load<Prefs>("desktop.json",false).DoubleClick==1,"selecting ChatGPT immediately saves the preference");
            click.SelectedIndex=2;
            Check(Store.Load<Prefs>("desktop.json",false).DoubleClick==2,"later switching to DeepSeek replaces the preference");
            click.SelectedIndex=0;
            var interval=(Slider)typeof(Panel).GetField("activityInterval",flags).GetValue(panel);
            interval.Value=135;pet.Save();
            Check(pet.ActivityInterval==135 && Store.Load<Prefs>("desktop.json",false).ActivityInterval==135,"interval slider applies and saves the selected value");
            pet.SetActivityInterval(Rhythm.DefaultPause);
            panel.Select(1);
            var backend=(ComboBox)typeof(Panel).GetField("backend",flags).GetValue(panel);backend.SelectedIndex=3;
            var section=(WrapPanel)typeof(Panel).GetField("deepSeekFields",flags).GetValue(panel);
            var gateway=(StackPanel)typeof(Panel).GetField("gatewayFields",flags).GetValue(panel);
            Check(section.Visibility==Visibility.Visible && gateway.Visibility==Visibility.Collapsed &&
                ((StackPanel)field("keyFields")).Visibility==Visibility.Collapsed && ((StackPanel)field("modelFields")).Visibility==Visibility.Collapsed &&
                ((PasswordBox)field("keyField")).Password.Length==0,"DeepSeek offers web login without gateway, key or model fields");
            if(preview){frame.Measure(size);frame.Arrange(new Rect(new Point(0,0),size));frame.UpdateLayout();var vis=new RenderTargetBitmap(610,650,96,96,PixelFormats.Pbgra32);vis.Render(frame);Dragon.Save(Path.Combine(Store.Root,"poses","panel-deepseek.png"),vis);}
            panel.Select(0);
            Check(field("deepPage")!=null && ((ContentControl)field("host")).Content==field("deepPage") && Store.Load<Book>("account.bin",true).Active==3,"web chat replaces composer; choice saved");
            if(Environment.GetEnvironmentVariable("BAILU_WEB_SMOKE")=="1"){
                panel.Show();
                for(int i=0;i<300 && !panel.WebLoaded;i++)UiWait(100);
                var view=(Microsoft.Web.WebView2.Wpf.WebView2)field("webView");
                Check(panel.WebLoaded && view!=null && DeepSeekPage.Trusted(view.Source.AbsoluteUri),"official website opened in isolated WebView2: "+((TextBlock)field("webInfo")).Text);
                panel.Hide();
            }
            panel.Select(1);backend.SelectedIndex=0;panel.Select(0);
            Check(field("deepPage")==null && field("webView")==null && field("composer")!=null,"native composer returns after switching providers");
            if(Environment.GetEnvironmentVariable("BAILU_DISPLAY_SMOKE")=="1"){pet.Panel=panel;try{NativeDesktopTests(pet,panel);}finally{pet.Shutdown();UiWait(60);}}else panel.Stop();
        }
        [STAThread] public static int Main(string[] args){
            Console.OutputEncoding=Encoding.UTF8;
            try{
                NetworkTests().GetAwaiter().GetResult();DesktopTests();OAuthTest();StorageTest();ClientTests();ParserTests();GatewayTest().GetAwaiter().GetResult();
                UpdateTests(args[0],args.Length>2?args[2]:null);
                string skin=args.Length>1?args[1]:null;
                PoseTests(skin);WhaleTests(skin!=null);CustomTests();DeepSeekTests().GetAwaiter().GetResult();
                PackTests(skin);PanelTests(Preview);
                return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
        }
    }
}
