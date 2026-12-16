using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace Bailu {
    internal sealed class Line {
        public string role, content;
        public Line(string r,string c){role=r;content=c;}
    }
    internal sealed class ModelChoice {
        public string Id {get;private set;}
        public string Label {get;private set;}
        internal ModelChoice(string id,string display){Id=id;Label=String.IsNullOrWhiteSpace(display)||display==id?id:display+"  ·  "+id;}
    }
    internal static class Net {
        internal const string Official="https://api.openai.com/v1";
        internal static string Prompt {get{return "你是"+Looks.Persona+"，住在用户的 Windows 桌面上。自然亲切，默认用简短中文回复，认真回答问题，不声称能看到屏幕、操作电脑或读取文件。";}}
        static string Root(Book book,int id){return id==2?Base(book.Gateway.Base):Official;}
        static readonly HttpClient Client=new HttpClient(new HttpClientHandler {
            AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
        }){Timeout=TimeSpan.FromSeconds(100),MaxResponseContentBufferSize=8*1024*1024};
        internal static string Base(string raw) {
            raw=(raw??"").Trim().TrimEnd('/'); Uri u;
            if(!Uri.TryCreate(raw,UriKind.Absolute,out u) || u.Host=="" || u.UserInfo!="" || u.Query!="" || u.Fragment!="" || raw.Contains("\\"))
                throw new Notice("请填完整的网关地址，如 https://你的网关/v1，不要包含密钥或参数。");
            if(u.Scheme!="https" && !(u.Scheme=="http" && u.IsLoopback))
                throw new Notice("远程网关只接受 HTTPS；仅本机 localhost 可用 HTTP。");
            string s=u.GetLeftPart(UriPartial.Path).TrimEnd('/');
            foreach(string tail in new[]{"/chat/completions","/responses","/models"})
                if(s.EndsWith(tail,StringComparison.OrdinalIgnoreCase)) s=s.Substring(0,s.Length-tail.Length);
            if(new Uri(s).AbsolutePath=="/") s+="/v1";
            return s;
        }
        const string ProxyAuth="代理需要身份验证 (407)，请检查 Windows 代理设置。";
        // Never show exception messages, request paths, proxy addresses or response bodies.
        static string TransportError(Exception error){
            WebExceptionStatus? status=null;
            for(var inner=error;inner!=null;inner=inner.InnerException){
                var web=inner as WebException;
                if(web!=null){
                    var response=web.Response as HttpWebResponse;
                    if(response!=null && (int)response.StatusCode==407)return ProxyAuth;
                    status=web.Status;
                    switch(web.Status){
                        case WebExceptionStatus.NameResolutionFailure:return "域名解析失败 (DNS)，请检查服务地址和网络。";
                        case WebExceptionStatus.ProxyNameResolutionFailure:return "代理地址解析失败，请检查 Windows 代理设置。";
                        case WebExceptionStatus.TrustFailure:return "证书验证失败，请核对系统时间与服务地址。";
                        case WebExceptionStatus.SecureChannelFailure:return "无法建立安全连接 (TLS)，请检查系统更新和代理设置。";
                        case WebExceptionStatus.Timeout:return "连接超时，请稍后再试。";
                    }
                }
                if(inner is AuthenticationException)return "TLS 握手失败，请检查服务器证书和系统时间。";
                var socket=inner as SocketException;
                if(socket!=null)switch(socket.SocketErrorCode){
                    case SocketError.HostNotFound:case SocketError.TryAgain:return "域名解析失败 (DNS)，请检查服务地址和网络。";
                    case SocketError.ConnectionRefused:return "连接被拒绝，请检查服务是否启动、端口和代理设置。";
                    case SocketError.TimedOut:return "连接超时，请稍后再试。";
                    case SocketError.NetworkUnreachable:case SocketError.HostUnreachable:return "无法到达服务器，请检查网络和代理设置。";
                    case SocketError.ConnectionReset:return "连接被重置，请检查服务和代理后重试。";
                }
            }
            if(status==WebExceptionStatus.ConnectFailure)return "连接失败，请检查网络、服务端口和代理设置。";
            if(status.HasValue)return "网络请求中断 ("+status+")，请检查网络和代理后重试。";
            return error is HttpRequestException || error is SocketException ? "网络请求失败，请检查网络和代理后重试。":null;
        }
        internal static string Error(Exception e){
            if(e is Notice) return e.Message;
            if(e is OperationCanceledException) return "请求已取消或超时。请检查网络，再试一次。";
            string reason=TransportError(e);if(reason!=null)return reason;
            if(e is CryptographicException || e is UnauthorizedAccessException) return "Windows 无法验证或保存此用户的凭据，请重新连接。";
            if(e is IOException) return "读写失败，请检查文件权限或网络连接。";
            return "无法解析服务返回的内容。请检查模型、网关地址与接口类型。";
        }
        internal static string ReleaseError(int status){
            if(status==404)return "GitHub 未找到公开正式版 (404)，请检查仓库地址与发布状态。";
            if(status==403 || status==429)return "GitHub 限制了本次访问 ("+status+")，请稍后再试。";
            return "GitHub 更新请求失败 ("+status+")，请稍后再试。";
        }
        static async Task<HttpResponseMessage> Send(HttpRequestMessage req,CancellationToken cancel){
            try{return await Client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);}
            catch(HttpRequestException ex){
                cancel.ThrowIfCancellationRequested();
                string host=req.RequestUri.Host;
                string service=host=="api.github.com" || host=="api.openai.com" || host=="auth.openai.com" ? host:"自定义网关";
                throw new Notice(service+"："+Error(ex));
            }
        }
        internal static async Task<string> Http(string url,HttpContent body,string key,CancellationToken cancel,bool plan=false,Action<string> emit=null){
            using(var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url)) {
                req.Headers.UserAgent.ParseAdd("BailuPet/"+Store.Release);
                if(!String.IsNullOrWhiteSpace(key)) req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                req.Content=body;
                using(var reply=await Send(req,cancel).ConfigureAwait(false)) {
                    int status=(int)reply.StatusCode;
                    if(status==407)throw new Notice(ProxyAuth);
                    if(!reply.IsSuccessStatusCode && req.RequestUri.Host=="api.github.com")throw new Notice(ReleaseError(status));
                    if(status>=300 && status<400)throw new Notice("接口要求重定向。为保护账号，请直接填写最终地址。");
                    if(status==401) throw new Notice(plan?"ChatGPT 授权无效或已过期，请重新登录。":"认证失败 (401)，请检查该服务的密钥。");
                    if(status==402) throw new Notice("API 余额不足 (402)，请检查当前开放平台账户的余额。");
                    if(status==403) throw new Notice(plan?"该账户或工作区未允许使用 ChatGPT 套餐，请检查授权或改用 API。":"没有访问权限 (403)，请检查账号、网关与模型权限。");
                    if(status==429) throw new Notice("用量已达上限或请求过快 (429)，请检查当前套餐或余额。");
                    if(status==404) throw new Notice("找不到接口或模型 (404)。请检查路径、接口类型和模型 ID。");
                    if(status>=500) throw new Notice("服务暂时不可用 ("+status+")，请稍后重试。");
                    if(!reply.IsSuccessStatusCode) throw new Notice("请求被拒绝 ("+status+")，请检查授权、接口与模型配置。");
                    if(reply.Content.Headers.ContentLength>8*1024*1024) throw new Notice("服务返回内容过大。");
                    bool sse=reply.Content.Headers.ContentType!=null && reply.Content.Headers.ContentType.MediaType=="text/event-stream";
                    using(cancel.Register(()=>reply.Dispose()))
                    using(var input=await reply.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(var reader=new StreamReader(input,Encoding.UTF8)){
                        if(sse || (plan && emit!=null)) return await Events(reader,emit,cancel).ConfigureAwait(false);
                        char[] buf=new char[4096]; int count; var text=new StringBuilder();
                        while((count=await reader.ReadAsync(buf,0,buf.Length).ConfigureAwait(false))!=0){
                            cancel.ThrowIfCancellationRequested(); text.Append(buf,0,count);
                            if(text.Length>4*1024*1024) throw new Notice("服务返回内容过大。");
                        }
                        return text.ToString();
                    }
                }
            }
        }
        internal static async Task<string> Events(TextReader reader,Action<string> emit,CancellationToken ct){
            var text=new StringBuilder(); string line; int length=0; bool completed=false;
            while((line=await reader.ReadLineAsync().ConfigureAwait(false))!=null){
                ct.ThrowIfCancellationRequested();
                if((length+=line.Length)>8*1024*1024) throw new Notice("流式返回过长。");
                if(!line.StartsWith("data:",StringComparison.Ordinal)) continue;
                string s=line.Substring(5).Trim(); if(s=="[DONE]") break;
                var e=Data.Parse(s); var type=e.Str("type");
                if(type=="response.failed" || type=="error" || type=="response.incomplete" || e.Val("error")!=null)throw new Notice("本次回答未完成。请检查模型与套餐额度后重试。");
                if(type=="response.output_text.delta" || type=="response.refusal.delta") {
                    string part=e.Str("delta"); text.Append(part); if(emit!=null)emit(part);
                }
                if(type=="response.completed") {
                    completed=true; if(text.Length==0)text.Append(Extract(Data.Obj(e.Val("response"))));break;
                }
            }
            if(!completed)throw new Notice("回复流意外中断，未收到完成确认。请重试。");
            return Store.Json.Serialize(new {output_text=text.ToString()});
        }
        internal static string Extract(Dictionary<string,object> o){
            if(o.Val("error")!=null || o.Str("status")=="failed" || o.Str("status")=="incomplete")throw new Notice("请求未完成，请检查当前模型和使用额度。");
            if(!String.IsNullOrWhiteSpace(o.Str("output_text")))return o.Str("output_text");
            var sb=new StringBuilder();
            foreach(object v in o.Items("output")) foreach(object raw in Data.Obj(v).Items("content")) {
                var part=Data.Obj(raw); if(part.Str("type")=="output_text") sb.Append(part.Str("text"));
                if(part.Str("type")=="refusal")sb.Append(part.Str("refusal"));
            }
            var choice=o.Items("choices").FirstOrDefault();
            if(choice!=null){var m=Data.Obj(Data.Obj(choice).Val("message"));sb.Append(m.Str("content"));}
            return sb.ToString().Trim();
        }
        internal static async Task<string> Token(Book book,int id,CancellationToken ct){
            book.Pin(); var p=book.Get(id);
            if(id==0){
                if(book.Chat.Access=="") throw new Notice("请先使用 ChatGPT 登录，或切换到 API / 网关。");
                if(book.Chat.Until<Store.Now+90){await OAuth.Refresh(book.Chat,ct);Store.SaveBook(book);}
                return book.Chat.Access;
            }
            string url=Root(book,id);
            if(String.IsNullOrWhiteSpace(p.Key) && !new Uri(url).IsLoopback)throw new Notice("请填写该服务的 API Key。");
            return p.Key;
        }
        internal static List<ModelChoice> ModelCatalog(Dictionary<string,object> o,int id){
            IEnumerable<ModelChoice> raw;
            if(id==0)raw=o.Items("models").Select(Data.Obj).Where(x=>x.Str("visibility")=="list").Select(x=>new ModelChoice(x.Str("slug"),x.Str("display_name")));
            else raw=o.Items("data").Select(x=>new ModelChoice(Data.Obj(x).Str("id"),""));
            var r=raw.Where(x=>x.Id.Length>0 && x.Id.Length<=180).GroupBy(x=>x.Id).Select(g=>g.First()).Take(800).ToList();
            if(r.Count==0)throw new Notice("服务没有返回可用模型，请手动填写模型 ID。");
            return r;
        }
        internal static async Task<List<ModelChoice>> Models(Book b,int id,CancellationToken ct){
            string key=await Token(b,id,ct);
            return ModelCatalog(Data.Parse(await Http(Root(b,id)+"/models",null,key,ct,id==0)),id);
        }
        internal static string Pick(List<ModelChoice> models){
            if(models.Count==0)return "";
            var options=models.Select(x=>x.Id).Where(x=>!(new[]{"image","audio","transcribe","embed","realtime","moderation","whisper","dall-e","tts"}.Any(x.Contains))).ToList();
            return options.FirstOrDefault(x=>x.StartsWith("gpt-") && x.EndsWith("-mini")) ?? options.FirstOrDefault(x=>x.StartsWith("gpt-")) ?? options.FirstOrDefault() ?? "";
        }
        internal static async Task<string> Reply(Book b,int id,List<Line> history,Action<string> emit,CancellationToken ct){
            Profile p=b.Get(id); if(p.Model.Trim().Length==0)throw new Notice("请选择模型，或先获取模型列表。");
            string persona=Prompt;
            string key=await Token(b,id,ct);
            object body;
            if(p.Responses)body=new {model=p.Model,instructions=persona,input=history,store=false,stream=id==0};
            else {
                var lines=new List<Line>{new Line("system",persona)};lines.AddRange(history);
                body=new {model=p.Model,messages=lines,stream=false};
            }
            string path=Root(b,id)+(p.Responses?"/responses":"/chat/completions");
            var payload=new StringContent(Store.Json.Serialize(body),Encoding.UTF8,"application/json");
            string result=Extract(Data.Parse(await Http(path,payload,key,ct,id==0,id==0?(emit??(s=>{})):null)));
            if(String.IsNullOrWhiteSpace(result))throw new Notice("服务未返回文字，不能确认连接。请检查模型是否支持文本聊天。");
            return result;
        }
    }
}
