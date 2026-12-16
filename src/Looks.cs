using System;
using System.Windows;
using System.Windows.Media;

namespace Bailu {
    // Artwork selection is local and independent of the active AI provider.
    internal static class Looks {
        internal const string DragonId="dragon", MaidId="whale-maid", BasinId="whale-basin", CustomId="custom", CloudId="cloud";
        internal static string Current=DragonId;
        internal static CustomSkin Custom;
        internal static readonly string[] All={DragonId,MaidId,BasinId,CloudId,CustomId};
        internal static bool IsWhale(string id){return id==MaidId || id==BasinId;}
        internal static string Default {get{return Skin.Present?DragonId:CloudId;}}
        internal static string Name {get{return IsWhale(Current)?"大肥鱼":"白露";}}
        internal static string Persona {get{return IsWhale(Current)?"名叫大肥鱼的鲸鱼娘":Current==DragonId?"名叫白露的白色小龙娘":"名叫白露的桌面伙伴";}}
        internal static string Label(string id){
            switch(id){case MaidId:return "大肥鱼 · 女仆装";case BasinId:return "大肥鱼 · 饭盆头";case CustomId:return "自定义形象";
                case CloudId:return "云朵挂件";default:return "小龙女 · 白露";}
        }
        internal static bool Available(string id){
            return id==CustomId?Custom!=null:id==DragonId?Skin.Present:IsWhale(id)?Whale.Has(id):id==CloudId && !Skin.Embedded;
        }
        internal static string Valid(string id){return Available(id)?id:Default;}
        internal static void Load(Prefs prefs){
            Skin.Muted=prefs.Muted;Skin.Load();Whale.Load();Custom=CustomSkin.Restore();Current=Valid(prefs.Appearance);
        }
        // Unknown silhouettes are fitted, not cut using the dragon's limb masks.
        internal static void DrawCustom(DrawingContext c,Mood mood,double time,bool walk,int dir,bool nap,bool drag,bool greet,bool portrait,bool lean,double phase){
            var image=Custom.Picture(walk?Mood.Calm:nap?Mood.Sleep:mood,walk,lean,phase);
            double breath=portrait?0:Math.Sin(time*(nap?1.55:2.45));
            bool stride=walk && Custom.StepCount==0,perch=lean && !Custom.HasRest;
            bool effect=Expressions.Extra(mood) && !Custom.HasExpression(mood) && !walk && !nap && !portrait && !lean;
            double step=stride?Math.Sin(phase):0;
            double hop=Math.Abs(step)*6+(greet?Math.Max(0,Math.Sin(time*8))*4:0);
            double maxHeight=portrait?243:lean?(Custom.HasRest?182:156):nap?171:244;
            double scale=Math.Min((portrait?243:214.0)/image.PixelWidth,maxHeight/image.PixelHeight);
            double w=image.PixelWidth*scale,h=image.PixelHeight*scale;
            double bottom=portrait?128+h*.5:lean?280:nap?229:256-hop;
            c.PushTransform(new ScaleTransform(dir<0?-1:1,(perch?.82:1)+breath*.015,128,bottom));
            if(!portrait && !lean)c.PushTransform(new RotateTransform(drag?Math.Sin(time*8)*7:step*2+(nap?-6:effect?(mood==Mood.Wink?3:-3):0),128,bottom-h*.5));
            if(stride)c.PushTransform(Gait.Torso(128,bottom,.91,.09,2,0));
            c.DrawImage(image,new Rect(128-w*.5,bottom-h,w,h));
            if(stride)c.Pop();
            if(effect)Expressions.ForUnknownShape(c,mood,time);
            if(!portrait && !lean)c.Pop();c.Pop();
            if(nap)Dragon.Sleeping(c,time);
        }
    }
}
