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
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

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
            Store.SavePrefs(new Prefs{CheckStartup=false,Repository=Updates.DefaultRepo,SizePercent=157,PhysicalPosition=true,X=-900,Y=460,CrossDisplays=false});var prefs=Store.Load<Prefs>("desktop.json",false);
            Check(prefs.Repository==Updates.DefaultRepo && prefs.SizePercent==157 && prefs.PhysicalPosition && prefs.X==-900 && prefs.Y==460 && !prefs.CrossDisplays,"size, physical position and cross-screen preference round trip");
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
        static bool In(Rect outer,Rect inner){return inner.Left>=outer.Left && inner.Top>=outer.Top && inner.Right<=outer.Right && inner.Bottom<=outer.Bottom;}
        static void SafeCrossing(Display from,Display to,int percent,string name){
            var start=DisplayMap.Home(from,from.Fit(percent));var trip=DisplayMap.Plan(from,to,percent,start);
            Check(trip!=null && trip.Target==to && In(from.Work,DisplayMap.Frame(trip.Entry,trip.TravelSize)) && In(to.Work,DisplayMap.Frame(trip.Exit,trip.TravelSize)),name+" waypoint placement");
            bool staysVisible=true;
            for(int i=0;i<=80;i++){
                var box=DisplayMap.Frame(trip.Entry+(trip.Exit-trip.Entry)*(i/80.0),trip.TravelSize);
                foreach(double x in new[]{box.Left+.1,box.Right-.1})foreach(double y in new[]{box.Top+.1,box.Bottom-.1})
                    staysVisible &= from.Bounds.Contains(new Point(x,y)) || to.Bounds.Contains(new Point(x,y));
            }
            Check(staysVisible,name+" crosses only visible desktop pixels");
        }
        static void DesktopTests(){
            var center=new Display("A",new Rect(0,0,1920,1080),new Rect(0,0,1920,1040),true,96);
            var left=new Display("B",new Rect(-1600,-200,1600,1000),new Rect(-1600,-200,1600,960),false,120);
            var right=new Display("C",new Rect(1920,270,1440,900),new Rect(1920,270,1440,852),false,144);
            var above=new Display("D",new Rect(280,-900,1280,900),new Rect(280,-900,1280,852),false,168);
            var below=new Display("E",new Rect(-400,1080,1600,900),new Rect(-400,1080,1600,850),false,192);
            var away=new Display("F",new Rect(3500,0,800,600),Rect.Empty,false,96);
            var sliver=new Display("G",new Rect(1920,-900,800,910),Rect.Empty,false,96);
            var corner=new Display("H",new Rect(1920,1080,800,400),Rect.Empty,false,96);
            var tiny=new Display("I",new Rect(0,0,138,125),new Rect(0,0,138,110),false,240);
            var map=new DisplayMap(new List<Display>{left,center,right,above,below,away});
            Check(map.Primary==center && map.At(new Point(-500,-50))==left && map.At(new Point(0,200))==center && map.At(new Point(1920,300))==right,"negative physical coordinates and exclusive screen seams");
            Check(map.HasNeighborAt(center,-1,new Point(1,240)) && !map.HasNeighborAt(center,-1,new Point(1,850)) && map.HasNeighborAt(center,0,new Point(450,1039)),"interior edge detection does not hide a pet at a screen seam");
            SafeCrossing(center,left,200,"walk left to an offset 125% display");
            SafeCrossing(left,center,200,"walk right from an offset 125% display");
            SafeCrossing(center,right,100,"walk right to a lower 150% display");
            SafeCrossing(center,above,110,"walk up across a taskbar into negative desktop coordinates");
            SafeCrossing(center,below,200,"walk down across a taskbar with mixed DPI");
            Check(DisplayMap.Plan(right,away,100,new Point())==null && DisplayMap.Plan(center,sliver,50,new Point())==null && DisplayMap.Plan(center,corner,100,new Point())==null,"no automatic walk through a desktop gap, corner or too-narrow seam");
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
            var old=Store.Json.Deserialize<Prefs>("{\"X\":-300,\"Y\":400,\"Size\":3}");
            Check(PetSizing.Read(old)==170 && old.CrossDisplays && PetSizing.SavedFeet(old,1.25)==new Point((-300+153)*1.25,(400+306*PetSizing.Aspect)*1.25),"v1.0 size and legacy logical desktop position migrate");
        }
        static object CallPet(Pet pet,string method,params object[] args){return typeof(Pet).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(pet,args);}
        static object PetField(Pet pet,string name){return typeof(Pet).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(pet);}
        static void UiWait(int ms){
            var frame=new DispatcherFrame();var end=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromMilliseconds(ms)};
            end.Tick+=(s,e)=>{end.Stop();frame.Continue=false;};end.Start();Dispatcher.PushFrame(frame);
        }
        static void NativeDesktopTests(Pet pet,Panel panel){
            pet.Options=new Prefs{CheckStartup=false,Roam=false,Nap=false};pet.Panel=panel;
            pet.Show();UiWait(160);var hwnd=new WindowInteropHelper(pet).Handle;var screens=Desktop.Snapshot();
            foreach(var display in screens.All)Console.WriteLine("DISPLAY: "+display.Id+" / "+display.Bounds+" / work "+display.Work+" / "+display.Dpi+" DPI");
            RectangleChecks(pet,hwnd,screens.Primary);
            var testDisplay=screens.All.Last();
            pet.MoveToDisplay(testDisplay.Id);UiWait(150);var before=Desktop.WindowRect(hwnd);
            panel.Select(3);
            var slider=(Slider)typeof(Panel).GetField("petScale",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(panel);
            slider.Value=177;UiWait(470);
            var after=Desktop.WindowRect(hwnd);var saved=Store.Load<Prefs>("desktop.json",false);
            Check(before.Bottom==after.Bottom && after.Width==testDisplay.Fit(177).Width && In(testDisplay.Work,after) && saved.SizePercent==177,"live slider resizes on the selected display, anchors the bottom and saves");
            pet.ScaleTo(100);Check(slider.Value==100,"preset size change updates the existing slider");
            var crossToggle=(CheckBox)typeof(Panel).GetField("crossDisplays",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(panel);
            crossToggle.IsChecked=false;Check(!pet.Options.CrossDisplays,"settings can disable just the cross-screen walk");pet.SetCrossDisplays(true);
            Check(crossToggle.IsChecked==true,"menu-style cross-screen toggle updates the settings panel");
            panel.Open(3,testDisplay,new Point(after.Left,after.Top));UiWait(150);
            var panelHwnd=new WindowInteropHelper(panel).Handle;
            Check(In(testDisplay.Work,Desktop.WindowRect(panelHwnd)) && Desktop.Dpi(panelHwnd)==testDisplay.Dpi,"settings panel opens within the pet's display at the correct DPI");
            panel.Hide();
            foreach(var display in screens.All)RectangleChecks(pet,hwnd,display);
            if(screens.All.Length<2){Console.WriteLine("SKIP: host has only one real monitor");return;}
            var source=screens.Primary;var target=screens.All[1];
            var plan=screens.All.Skip(1).Select(x=>DisplayMap.Plan(source,x,100,DisplayMap.Home(source,source.Fit(100)))).FirstOrDefault(x=>x!=null);
            if(plan!=null)target=plan.Target;
            pet.MoveToDisplay(source.Id);UiWait(100);before=Desktop.WindowRect(hwnd);
            Point grabbed=new Point(before.Left+before.Width*.5,before.Top+before.Height*.5);
            Point pointer=new Point(target.Work.Left+target.Work.Width*.4,target.Work.Top+target.Work.Height*.45);
            CallPet(pet,"BeginGrab",grabbed);
            if(plan!=null){
                Rect box=source.Bounds,neighbor=target.Bounds;Point edge;
                if(box.Right==neighbor.Left)edge=new Point(neighbor.Left+2,plan.Exit.Y-plan.TravelSize.Height/2);
                else if(box.Left==neighbor.Right)edge=new Point(neighbor.Right-2,plan.Exit.Y-plan.TravelSize.Height/2);
                else if(box.Bottom==neighbor.Top)edge=new Point(plan.Exit.X,neighbor.Top+2);
                else edge=new Point(plan.Exit.X,neighbor.Bottom-2);
                CallPet(pet,"Drag",edge);UiWait(100);Rect seam=Desktop.WindowRect(hwnd);
                Check(seam.Contains(edge) && seam.IntersectsWith(box) && seam.IntersectsWith(neighbor),"live drag straddles the seam instead of clamping to the departing display");
            }
            CallPet(pet,"Drag",pointer);UiWait(150);after=Desktop.WindowRect(hwnd);
            Check(after.Contains(pointer) && after.Width==target.Fit(100).Width,"live HWND drag moves to the other display at its DPI");
            CallPet(pet,"DropGrab",pointer);UiWait(160);
            Check(In(target.Work,Desktop.WindowRect(hwnd)),"live HWND remains on the destination after mouse release");
            if(plan==null || screens.All.Length!=2){Console.WriteLine("SKIP: animated real-monitor test requires two displays with a walkable seam");return;}
            CallPet(pet,"OnDisplay",source,plan.Entry);UiWait(150);
            typeof(Pet).GetField("localWalks",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pet,2);
            typeof(Pet).GetField("until",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pet,0.0);
            pet.Options.Roam=true;UiWait(140);pet.Options.Roam=false;
            Check(PetField(pet,"crossing")!=null,"automatic walk chooses a real shared seam");
            var time=System.Diagnostics.Stopwatch.StartNew();bool sawSeam=false;
            while(PetField(pet,"crossing")!=null && time.ElapsedMilliseconds<14000){
                UiWait(35);Rect r=Desktop.WindowRect(hwnd);
                sawSeam|=r.IntersectsWith(source.Bounds)&&r.IntersectsWith(target.Bounds)&&!In(source.Bounds,r)&&!In(target.Bounds,r);
            }
            UiWait(100);after=Desktop.WindowRect(hwnd);
            Check(sawSeam && PetField(pet,"crossing")==null && In(target.Work,after) && after.Width==target.Fit(100).Width,"live timer walked across the seam and settled at the destination DPI");
        }
        static void RectangleChecks(Pet pet,IntPtr hwnd,Display display){
            pet.MoveToDisplay(display.Id);UiWait(150);var actual=Desktop.WindowRect(hwnd);var size=display.Fit(pet.ScalePercent);
            Check(actual==DisplayMap.Frame(DisplayMap.Home(display,size),size) && Desktop.Dpi(hwnd)==display.Dpi && Math.Abs(pet.ActualWidth*VisualTreeHelper.GetDpi(pet).DpiScaleX-actual.Width)<2,
                "native frame and WPF rendering agree on "+display.Id+" at "+display.Dpi+" DPI");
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
            if(Environment.GetEnvironmentVariable("BAILU_DISPLAY_SMOKE")=="1"){try{NativeDesktopTests(pet,panel);}finally{pet.Shutdown();UiWait(60);}}else panel.Stop();
        }
        [STAThread] public static int Main(string[] args){
            Console.OutputEncoding=Encoding.UTF8;
            try{
                DesktopTests();OAuthTest();StorageTest();ParserTests();GatewayTest().GetAwaiter().GetResult();
                UpdateTests(args[0],args.Length>2?args[2]:null);
                PoseTests(args.Length>1?args[1]:null);
                PanelTests(args.Length>1);
                return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
        }
    }
}
