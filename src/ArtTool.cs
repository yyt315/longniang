using System;
using System.IO;
using System.Windows.Media.Imaging;
namespace Bailu {
    class ArtTool {
        [STAThread] static void Main(string[] args){
            using(var writer=new BinaryWriter(File.Create(args[0]))){
                int[] sizes={16,24,32,48,64,128,256}; writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int start=6+16*sizes.Length;
                using(var images=new MemoryStream()){
                    foreach(int s in sizes){
                        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(Dragon.Render(s,Mood.Calm,true)));
                        int p=(int)images.Position;enc.Save(images);
                        writer.Write((byte)s);writer.Write((byte)s);writer.Write((short)0);writer.Write((ushort)1);writer.Write((ushort)32);
                        writer.Write((int)images.Position-p);writer.Write(start+p);
                    }writer.Write(images.ToArray());
                }
            }
        }
    }
}
