using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Bailu {
    // Public downloads are opt-in. Keep one verified, current-user protected pack per
    // character, not a directory of PNGs. Never execute or unpack anything from a pack.
    internal static class CommunityArt {
        internal static bool Offered(string id){return id==Looks.DragonId || id==Looks.MaidId;}
        static string FileName(string id){
            if(!Offered(id))throw new Notice("未知形象。");
            return Path.Combine(Store.Root,"art-"+id+".bin");
        }
        static byte[] Salt(string id){return Encoding.UTF8.GetBytes("Bailu.art.v1/"+id);}
        static void Verify(string id,byte[] image,int i){
            if(id==Looks.DragonId)Skin.Verify(image,i);else Whale.VerifyMaid(image,i);
        }
        internal static void Save(string id,byte[][] pictures,CancellationToken ct){
            string dest=FileName(id),tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
            if(pictures==null || pictures.Length!=7)throw new Notice("请下载完整的七张表情。");
            using(var bytes=new MemoryStream())using(var data=new BinaryWriter(bytes)){
                for(int i=0;i<7;i++){
                    ct.ThrowIfCancellationRequested();Verify(id,pictures[i],i);
                    data.Write(pictures[i].Length);data.Write(pictures[i]);
                }
                Directory.CreateDirectory(Store.Root);
                try{
                    File.WriteAllBytes(tmp,ProtectedData.Protect(bytes.ToArray(),Salt(id),DataProtectionScope.CurrentUser));
                    ct.ThrowIfCancellationRequested();
                    if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
        }
        internal static byte[][] Read(string id){
            try{
                string file=FileName(id);int cap=id==Looks.DragonId?440000:2400000;
                if(!File.Exists(file) || new FileInfo(file).Length>7*cap+65536)return null;
                var raw=ProtectedData.Unprotect(File.ReadAllBytes(file),Salt(id),DataProtectionScope.CurrentUser);
                using(var b=new BinaryReader(new MemoryStream(raw,false))){
                    var pics=new byte[7][];
                    for(int i=0;i<7;i++){
                        int size=b.ReadInt32();if(size<=0 || size>cap)return null;
                        pics[i]=b.ReadBytes(size);Verify(id,pics[i],i);
                    }
                    return b.BaseStream.Position==b.BaseStream.Length?pics:null;
                }
            }catch(Exception){return null;} // Corruption or a different Windows account: offer a new download.
        }
    }
}
