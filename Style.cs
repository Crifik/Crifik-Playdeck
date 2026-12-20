using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;

namespace CrifikPlaydeck {
class Surface:Form {
 protected Graphics g;
 protected static Color C(int x){return Color.FromArgb(255,Color.FromArgb(x));}
 protected Color bg=C(0x0b0c14),panel=C(0x151722),edge=C(0x252837),light=C(0xf5f6ff),sub=C(0x9ea5bf),muted=C(0x737e9e),mint=C(0x50efd0),pink=C(0xff709e),accent=C(0xaa8aff),deep=C(0x754af2);
 protected static Color A(Color c,int a){return Color.FromArgb(a,c);}
 protected Color[] themes={C(0xab8bff),C(0x4fe9da),C(0xff78b8),C(0x66bfff)};
 protected void Theme(int i){accent=themes[i];deep=C(new[]{0x7244e9,0x087d82,0xc03883,0x255ac9}[i]);}
 protected static GraphicsPath Round(Rectangle r,int n){
  int d=n*2;var p=new GraphicsPath();
  p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 protected void Box(int x,int y,int w,int h,int r,Color fill,Color border){
  using(var p=Round(new Rectangle(x,y,w,h),r))using(var b=new SolidBrush(fill))using(var pen=new Pen(border)){g.FillPath(b,p);g.DrawPath(pen,p);}
 }
 protected void Grad(Rectangle r,Color a,Color b,float angle){
  using(var br=new LinearGradientBrush(r,a,b,angle))g.FillRectangle(br,r);
 }
 protected void Glow(int x,int y,int radius,Color col){
  using(var p=new GraphicsPath()){
   p.AddEllipse(x-radius,y-radius,2*radius,2*radius);
   using(var b=new PathGradientBrush(p){CenterColor=col,SurroundColors=new[]{A(col,0)}})g.FillPath(b,p);
  }
 }
 protected void T(string text,int x,int y,int width,int size,Color c,bool bold=false,int align=0,string font="Segoe UI"){
  if(string.IsNullOrEmpty(text)||width<=0)return;
  using(var f=new Font(font,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(c))using(var fmt=new StringFormat{Alignment=(StringAlignment)align,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   g.DrawString(text,f,b,new RectangleF(x,y-size,width,size*2+2),fmt);
 }
 protected void L(float x,float y,float a,float b,Color c,float w=1){using(var p=new Pen(c,w){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(p,x,y,a,b);}
 protected void Dot(int x,int y,int r,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 protected void Glyph(string code,int x,int y,Color color,int size=19){
  T(code,x-19,y,38,size,color,false,1,"Segoe MDL2 Assets");
 }
 protected void Setup(Graphics graphics){g=graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;g.PixelOffsetMode=PixelOffsetMode.HighQuality;}
 protected static string Val(int n,string unit){return n<0?"—":n+unit;}
}
class Images:IDisposable {
 Dictionary<string,Bitmap> cache=new Dictionary<string,Bitmap>();
 Queue<string> order=new Queue<string>();
 public Bitmap Load(string file,int w,int h){
  if(string.IsNullOrEmpty(file))return null;
  string k=file+"|"+w+"|"+h;Bitmap b;if(cache.TryGetValue(k,out b))return b;
  try{
   using(var stream=File.OpenRead(file))using(var im=Image.FromStream(stream,false,false)){
    if(im.Width*(long)im.Height>50000000)return null;
    b=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(b)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     float f=Math.Max(w/(float)im.Width,h/(float)im.Height);
     g.DrawImage(im,(w-f*im.Width)/2,(h-f*im.Height)/2,f*im.Width,f*im.Height);
    }
   }
  }catch{if(b!=null)b.Dispose();b=null;}
  while(order.Count>23){var old=order.Dequeue();if(cache[old]!=null)cache[old].Dispose();cache.Remove(old);}
  order.Enqueue(k);cache[k]=b;return b;
 }
 public void Dispose(){foreach(var b in cache.Values)if(b!=null)b.Dispose();cache.Clear();order.Clear();}
}
class Hud:Surface {
 public Meter Data=new Meter();
 public string Play="";
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
 public Hud(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;Opacity=.92;StartPosition=FormStartPosition.Manual;
  ClientSize=new Size(270,78);BackColor=bg;DoubleBuffered=true;
 }
 public void Place(Rectangle b,int corner,int theme,Color tint){
  Theme(theme);accent=tint;Location=new Point(corner%2==0?b.Left+16:b.Right-Width-16,corner<2?b.Top+16:b.Bottom-Height-16);
 }
 protected override void OnPaint(PaintEventArgs e){
  Setup(e.Graphics);g.Clear(bg);L(1,1,1,77,accent,3);
  T("CRIFIK PLAYDECK",12,15,131,12,accent,true);T(Play,144,15,112,12,light,true,2);
  T("CPU  "+Val(Data.CPU,"%")+"   "+Val(Data.Chip,"°"),12,40,130,14,light,true);
  T("GPU  "+Val(Data.GPU,"%")+"   "+Val(Data.Hot,"°"),138,40,130,14,mint,true);
  T("RAM  "+Val(Data.RAM,"%"),12,63,110,13,light,true);
  T("Ctrl + Shift + O",126,63,130,12,sub,false,2);
 }
}
}
