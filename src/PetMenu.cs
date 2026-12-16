using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace Bailu {
    // One native menu for both entry points: keep the tray's keyboard, click-away,
    // scrolling and submenu behavior, and paint only the presentation layer.
    internal sealed class PetMenuRenderer : Forms.ToolStripProfessionalRenderer {
        internal readonly Color Ink,Accent,Edge,Inner,Pale,Highlight;
        internal readonly bool Whale;
        internal readonly float Scale;
        PetMenuRenderer(Color tint,bool whale,float scale){
            Whale=whale;Scale=scale;RoundedEdges=false;
            Ink=Blend(Color.FromArgb(30,38,53),tint,.18);Accent=Blend(Color.FromArgb(22,31,54),tint,.60);
            Edge=Blend(Color.White,tint,.61);Inner=Blend(Color.White,tint,.31);Pale=Blend(Color.White,tint,.045);Highlight=Blend(Color.White,tint,.12);
        }
        internal static PetMenuRenderer For(string look,Bitmap portrait,float scale){
            bool whale=Looks.IsWhale(look);
            var tint=whale?Color.FromArgb(76,136,188):look==Looks.CloudId?Color.FromArgb(103,144,184):Color.FromArgb(152,123,187);
            if(look==Looks.CustomId && portrait!=null)tint=SampleTint(portrait,tint);
            return new PetMenuRenderer(tint,whale,scale);
        }
        static Color SampleTint(Bitmap image,Color fallback){
            const int count=12;var colors=new Color[count];var score=new float[count];var sample=new float[count];
            int dx=Math.Max(1,image.Width/18),dy=Math.Max(1,image.Height/18);
            for(int y=dy/2;y<image.Height;y+=dy)for(int x=dx/2;x<image.Width;x+=dx){
                Color c=image.GetPixel(x,y);float sat=c.GetSaturation(),light=c.GetBrightness();
                if(c.A<180 || sat<.28f || light<.22f || light>.84f)continue;
                int k=(int)c.GetHue()/30%count;score[k]+=sat;
                if(sat*(1-Math.Abs(light-.5f))>sample[k]){sample[k]=sat*(1-Math.Abs(light-.5f));colors[k]=c;}
            }
            int best=0;for(int k=1;k<count;k++)if(score[k]>score[best])best=k;
            return score[best]>=3?colors[best]:fallback;
        }
        internal static Color Blend(Color a,Color b,double amount){
            return Color.FromArgb((int)(a.R+(b.R-a.R)*amount),(int)(a.G+(b.G-a.G)*amount),(int)(a.B+(b.B-a.B)*amount));
        }
        internal static GraphicsPath Round(RectangleF r,float radius){
            float d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));var p=new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        internal void Apply(Forms.ToolStrip strip){
            if(Forms.SystemInformation.HighContrast){strip.RenderMode=Forms.ToolStripRenderMode.System;return;}
            strip.Renderer=this;
        }
        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e){
            using(var b=new SolidBrush(Pale))e.Graphics.FillRectangle(b,e.AffectedBounds);
        }
        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e){
            if(e.ToolStrip.Width<14 || e.ToolStrip.Height<14)return;
            var g=e.Graphics;var prev=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
            var r=new RectangleF(1.5f,1.5f,e.ToolStrip.Width-3,e.ToolStrip.Height-3);
            using(var border=new Pen(Edge,Math.Max(1,Scale)))using(var inner=new Pen(Inner,1)){
                using(var p=Round(r,9*Scale))g.DrawPath(border,p);
                r.Inflate(-2.8f*Scale,-2.8f*Scale);if(r.Width>2 && r.Height>2)using(var p=Round(r,6*Scale))g.DrawPath(inner,p);
                // Fine scallops only at the four corners so the active rows stay clear.
                float s=Scale, right=e.ToolStrip.Width, bottom=e.ToolStrip.Height;
                foreach(int side in new[]{-1,1})foreach(int row in new[]{-1,1}){
                    float x=side<0?7*s:right-7*s,y=row<0?8*s:bottom-8*s;
                    for(int k=0;k<3;k++)g.DrawArc(inner,x-2*s,y+row*k*4*s-2*s,4*s,4*s,side<0?245:65,230);
                }
            }
            g.Restore(prev);
        }
        protected override void OnRenderImageMargin(Forms.ToolStripRenderEventArgs e){}
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e){
            if(!e.Item.Selected && !e.Item.Pressed)return;
            var r=new RectangleF(5*Scale,0,e.Item.Width-10*Scale,e.Item.Height-1);
            if(r.Width<=1 || r.Height<=1)return;
            var g=e.Graphics;var prev=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=Round(r,6*Scale))using(var b=new SolidBrush(Highlight))using(var pen=new Pen(Inner,1)){
                g.FillPath(b,p);g.DrawPath(pen,p);
            }
            g.Restore(prev);
        }
        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
            e.TextColor=e.Item.Enabled?Ink:SystemColors.GrayText;base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e){
            var r=e.ImageRectangle;float s=Math.Min(Scale,Math.Min(r.Width,r.Height)/15f);
            if(s<=0){base.OnRenderItemCheck(e);return;}
            var g=e.Graphics;var saved=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
            float x=r.Left+(r.Width-14*s)/2,y=r.Top+(r.Height-14*s)/2;
            using(var p=Round(new RectangleF(x,y,14*s,14*s),4*s))using(var light=new SolidBrush(Highlight))using(var edge=new Pen(Edge,1))
            using(var ink=new Pen(Accent,Math.Max(1.4f,1.4f*s)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                g.FillPath(light,p);g.DrawPath(edge,p);g.DrawLines(ink,new[]{new PointF(x+3.5f*s,y+7*s),new PointF(x+6.2f*s,y+9.5f*s),new PointF(x+10.6f*s,y+4.5f*s)});
            }
            g.Restore(saved);
        }
        protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e){e.ArrowColor=Accent;base.OnRenderArrow(e);}
        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e){
            if(e.Vertical){base.OnRenderSeparator(e);return;}
            using(var pen=new Pen(Inner,1))e.Graphics.DrawLine(pen,14*Scale,e.Item.Height/2f,e.Item.Width-14*Scale,e.Item.Height/2f);
        }
    }

    internal sealed class PetMenuPortrait : Forms.ToolStripLabel {
        readonly PetMenuRenderer theme;
        Bitmap portrait;
        readonly string title,outfit;
        internal static Bitmap MakePortrait(string look){
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(Dragon.Render(192,Mood.Calm,true,look)));
            using(var s=new MemoryStream()){
                enc.Save(s);s.Position=0;using(var image=Image.FromStream(s))return new Bitmap(image);
            }
        }
        internal PetMenuPortrait(string look,Bitmap portrait,PetMenuRenderer theme){
            this.portrait=portrait;this.theme=theme;
            string label=Looks.Label(look);int at=label.IndexOf(" · ",StringComparison.Ordinal);
            title=at<0?label:look==Looks.DragonId?label.Substring(at+3):label.Substring(0,at);
            outfit=at<0?"":look==Looks.DragonId?label.Substring(0,at):label.Substring(at+3);
            AccessibleName=label;AccessibleRole=Forms.AccessibleRole.StaticText;
            AutoSize=false;IsLink=false;Name="petMenuPortrait";Margin=new Forms.Padding(0,2,0,3);
            Size=new Size((int)(233*theme.Scale),(int)(72*theme.Scale));
        }
        internal bool HasPicture {get{return portrait!=null;}}
        protected override void OnPaint(Forms.PaintEventArgs e){
            var g=e.Graphics;float s=theme.Scale;
            if(Width<40*s || Height<40*s)return;
            var prev=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            bool contrast=Forms.SystemInformation.HighContrast;
            var card=new RectangleF(8*s,3*s,Width-16*s,Height-7*s);
            using(var c=PetMenuRenderer.Round(card,12*s))using(var edge=new Pen(contrast?SystemColors.WindowText:theme.Inner))
            using(var b=new LinearGradientBrush(card,contrast?SystemColors.Window:theme.Highlight,contrast?SystemColors.Window:Color.White,17)){
                g.FillPath(b,c);g.DrawPath(edge,c);
            }
            var frame=new RectangleF(17*s,9*s,54*s,54*s);
            using(var p=PetMenuRenderer.Round(frame,16*s))using(var ink=new Pen(contrast?SystemColors.WindowText:theme.Edge,Math.Max(1,s)))
            using(var bg=new SolidBrush(contrast?SystemColors.Window:theme.Pale)){
                g.FillPath(bg,p);
                if(portrait!=null){var saved=g.Save();g.SetClip(p,CombineMode.Intersect);g.DrawImage(portrait,frame);g.Restore(saved);}
                g.DrawPath(ink,p);
            }
            if(!contrast)Ornament(g,Width-30*s,33*s,s);
            g.Restore(prev);
            int left=(int)(82*s), textWidth=Width-left-(int)(46*s);
            if(textWidth<1)return;
            var flags=Forms.TextFormatFlags.EndEllipsis|Forms.TextFormatFlags.SingleLine|Forms.TextFormatFlags.VerticalCenter|Forms.TextFormatFlags.NoPadding;
            Color fg=contrast?SystemColors.WindowText:theme.Ink, shade=contrast?fg:theme.Accent;
            using(var large=new Font(Font.FontFamily,16*s,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var small=new Font(Font.FontFamily,12*s,FontStyle.Regular,GraphicsUnit.Pixel)){
                Forms.TextRenderer.DrawText(g,title,large,new Rectangle(left,(int)((outfit.Length==0?22:13)*s),textWidth,(int)(29*s)),fg,flags);
                if(outfit.Length>0)Forms.TextRenderer.DrawText(g,outfit,small,new Rectangle(left,(int)(40*s),textWidth,(int)(17*s)),shade,flags);
            }
        }
        void Ornament(Graphics g,float x,float y,float s){
            using(var p=new Pen(theme.Edge,1.15f*s))using(var b=new SolidBrush(theme.Inner)){
                if(theme.Whale){
                    for(int k=0;k<2;k++){float dy=(k-1)*5*s;g.DrawBezier(p,x-9*s,y+dy,x-4*s,y+dy-8*s,x+3*s,y+dy+7*s,x+9*s,y+dy);}
                    g.FillEllipse(b,x+3*s,y-16*s,5*s,5*s);
                }else{
                    for(int i=0;i<4;i++){
                        var saved=g.Save();g.TranslateTransform(x,y);g.RotateTransform(i*90+45);
                        g.DrawEllipse(p,-2.4f*s,-9*s,4.8f*s,8*s);g.Restore(saved);
                    }
                    g.FillEllipse(b,x-2*s,y-2*s,4*s,4*s);
                }
            }
        }
        protected override void Dispose(bool disposing){if(disposing && portrait!=null){portrait.Dispose();portrait=null;}base.Dispose(disposing);}
    }
}
