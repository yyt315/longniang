using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Web;
using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace Bailu {
    // OpenAI's public native / locally hosted flow. No login form or browser cookie access.
    internal static class OAuth {
        const string Issuer="https://auth.openai.com", Auth=Issuer+"/api/accounts/", Resource="https://api.openai.com/v1";
        const string Scopes="openid profile email offline_access resource.invoke chatgpt.tokens.use.direct";
        static string Url64(byte[] b){return Convert.ToBase64String(b).Replace('+','-').Replace('/','_').TrimEnd('=');}
        static byte[] Un64(string text){return Convert.FromBase64String(text.Replace('-','+').Replace('_','/').PadRight((text.Length+3)/4*4,'='));}
        static string RandomText(){byte[] b=new byte[32];using(var r=RandomNumberGenerator.Create()){r.GetBytes(b);}return Url64(b);}
        static string Hash(string s){using(var sha=SHA256.Create()){return Url64(sha.ComputeHash(Encoding.ASCII.GetBytes(s)));}}
        static async Task<Dictionary<string,object>> Tokens(Dictionary<string,string> fields,CancellationToken ct){
            fields["resource"]=Resource;
            var obj=Data.Parse(await Net.Http(Auth+"oauth/token",new FormUrlEncodedContent(fields),null,ct,true));
            if(obj.Str("access_token")=="" || obj.Num("expires_in")<=0 || !obj.Str("token_type").Equals("Bearer",StringComparison.OrdinalIgnoreCase))throw new Notice("授权未完成，请重新登录。");
            if((obj.Str("scope")!="" || fields["grant_type"]=="authorization_code") && !obj.Str("scope").Split(' ').Contains("chatgpt.tokens.use.direct"))
                throw new Notice("只获得身份登录，未获准使用 ChatGPT 套餐。请检查工作区权限或改用 API。");
            return obj;
        }
        static void Assign(Account a,Dictionary<string,object> t){
            a.Access=t.Str("access_token");a.Until=Store.Now+t.Num("expires_in");
            if(t.Str("refresh_token")!="")a.Refresh=t.Str("refresh_token");
            if(t.Str("scope")!="")a.Scope=t.Str("scope");
        }
        internal static async Task Refresh(Account a,CancellationToken ct){
            if(a.Refresh=="")throw new Notice("授权已过期，请重新登录 ChatGPT。");
            var t=await Tokens(new Dictionary<string,string>{{"client_id",a.Client},{"grant_type","refresh_token"},{"refresh_token",a.Refresh}},ct);
            Assign(a,t);
        }
        internal static async Task Revoke(Account a,CancellationToken ct){
            if(a.Refresh=="" && a.Access=="")return;
            string token=a.Refresh!=""?a.Refresh:a.Access;
            var form=new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",a.Client},{"token",token},{"token_type_hint",a.Refresh!=""?"refresh_token":"access_token"}});
            await Net.Http(Auth+"oauth/revoke",form,null,ct,true);
        }
        internal static Dictionary<string,object> Verify(string jwt,string client,string nonce,Dictionary<string,object> keys){
            var a=jwt.Split('.'); var bad=new Notice("登录身份校验未通过。请确认系统时间正确后重试。");
            if(a.Length!=3)throw bad;
            var h=Data.Parse(Encoding.UTF8.GetString(Un64(a[0])));
            if(h.Str("alg")!="RS256" || h.Str("kid")=="")throw bad;
            var key=keys.Items("keys").Select(Data.Obj).FirstOrDefault(k=>k.Str("kid")==h.Str("kid") && k.Str("kty")=="RSA" && (k.Str("use")=="" || k.Str("use")=="sig"));
            if(key==null)throw bad;
            using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
                rsa.PersistKeyInCsp=false;
                rsa.ImportParameters(new RSAParameters{Modulus=Un64(key.Str("n")),Exponent=Un64(key.Str("e"))});
                if(rsa.KeySize<2048 || !rsa.VerifyData(Encoding.ASCII.GetBytes(a[0]+"."+a[1]),"SHA256",Un64(a[2])))throw bad;
            }
            var p=Data.Parse(Encoding.UTF8.GetString(Un64(a[1])));
            if(p.Str("iss")!=Issuer || (p.Str("aud")!=client && !p.Items("aud").Contains(client)) || p.Num("exp")<=Store.Now || p.Num("nbf")>Store.Now+60 || p.Num("iat")>Store.Now+60 || p.Str("nonce")!=nonce || p.Str("sub")=="")throw bad;
            if((p.Str("azp")!="" || p.Items("aud").Length>1) && p.Str("azp")!=client)throw bad;
            return p;
        }
        static async Task<Dictionary<string,string>> Callback(TcpListener server,string state,string oldClient,CancellationToken ct){
            using(ct.Register(()=>server.Stop())){
                while(true){
                    ct.ThrowIfCancellationRequested();
                    using(var connection=await server.AcceptTcpClientAsync().ConfigureAwait(false))
                    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct))
                    using(timeout.Token.Register(()=>connection.Close())){
                        timeout.CancelAfter(5000);
                        try {
                            var stream=connection.GetStream();
                            byte[] buf=new byte[16384];int n=0;string request="";
                            while(n<buf.Length){int got=await stream.ReadAsync(buf,n,buf.Length-n,ct).ConfigureAwait(false);if(got==0)break;
                                n+=got;request=Encoding.ASCII.GetString(buf,0,n); if(request.Contains("\r\n\r\n"))break;}
                            string[] first=request.Split('\r')[0].Split(' ');
                            if(first.Length!=3 || first[0]!="GET" || !first[1].StartsWith("/auth/callback?",StringComparison.Ordinal))continue;
                            var q=HttpUtility.ParseQueryString(first[1].Substring(first[1].IndexOf('?')+1));
                            if(q["state"]!=state) continue;
                            string client=q["client_id"]??oldClient;
                            bool accepted=q["error"]==null && !String.IsNullOrEmpty(q["code"]) && !String.IsNullOrEmpty(client) && client!="dynamic_agent_client" && (oldClient=="" || oldClient==client);
                            string text=accepted?"已收到授权信息，请回到白露桌宠查看验证结果。":"授权未完成，请回到白露桌宠重试。";
                            byte[] page=Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'\r\nConnection: close\r\n\r\n<!doctype html><title>白露桌宠</title><h2>白露桌宠</h2><p>"+text+"</p>");
                            await stream.WriteAsync(page,0,page.Length,ct).ConfigureAwait(false);
                            if(!accepted)throw new Notice("本次授权未完成或已取消。可重新登录或选择 API / 网关。");
                            return new Dictionary<string,string>{{"client_id",client},{"code",q["code"]}};
                        } catch(IOException){ct.ThrowIfCancellationRequested();} catch(ObjectDisposedException){ct.ThrowIfCancellationRequested();}
                    }
                }
            }
        }
        internal static async Task<Account> SignIn(Account old,CancellationToken ct){
            var server=new TcpListener(IPAddress.Loopback,0);
            string state=RandomText(),nonce=RandomText(),verifier=RandomText(),redirect;
            Dictionary<string,string> result;
            try {
                server.Start(4);
                redirect="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/auth/callback";
                var q=new Dictionary<string,string>{{"client_id",old.Client==""?"dynamic_agent_client":old.Client},{"response_type","code"},{"redirect_uri",redirect},
                    {"scope",Scopes},{"resource",Resource},{"state",state},{"nonce",nonce},{"code_challenge_method","S256"},{"code_challenge",Hash(verifier)},{"ext_agent_host_id",old.Host}};
                if(old.Client=="")q.Add("agent_name_hint","白露桌宠");
                else if(old.Display!="")q.Add("login_hint",old.Display);
                Store.Browse(Auth+"authorize?"+string.Join("&",q.Select(k=>k.Key+"="+Uri.EscapeDataString(k.Value))));
                result=await Callback(server,state,old.Client,ct);
            }finally{server.Stop();}
            result.Add("grant_type","authorization_code");result.Add("code_verifier",verifier);result.Add("redirect_uri",redirect);
            var tokens=await Tokens(result,ct);
            var keys=Data.Parse(await Net.Http(Issuer+"/.well-known/jwks.json",null,null,ct));
            var identity=Verify(tokens.Str("id_token"),result["client_id"],nonce,keys);
            if(old.Subject!="" && old.Subject!=identity.Str("sub"))throw new Notice("授权的账户不同。请先断开原账户，再添加新账户。");
            var a=new Account{Client=result["client_id"],Host=old.Host,Subject=identity.Str("sub"),Display=identity.Str("email"),IdToken=tokens.Str("id_token")};
            Assign(a,tokens);return a;
        }
    }
}
