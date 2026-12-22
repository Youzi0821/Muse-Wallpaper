using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Drawing=System.Drawing;
using Imaging=System.Drawing.Imaging;

namespace MuseWall {
internal sealed class SidebarGlow : IDisposable {
 // The navigation rail ends at 78 DIP and the conversation list has a
 // 12 DIP gutter. Verify the rounded row's upper seam and both side edges.
 public static Win.Rect Find(Drawing.Bitmap bmp,double scale,Win.Rect last){
  var data=bmp.LockBits(new Drawing.Rectangle(0,0,bmp.Width,bmp.Height),Imaging.ImageLockMode.ReadOnly,Imaging.PixelFormat.Format32bppRgb);
  try{
   Func<int,int,int> at=(x,y)=>Marshal.ReadByte(data.Scan0,y*data.Stride+x*4+1);
   int d=(int)Math.Round(4*scale),height=(int)Math.Round(36*scale);
   int x0=(int)Math.Round(84*scale),probe=(int)Math.Round(116*scale);
   var best=new Win.Rect();
   if(d<2||bmp.Width<probe+30*d)return best;
   var sheet=GlassMap.SettingsBounds(data,scale);
   bool dimmed=sheet.Width>0;
   int score=100;
   for(int t=(int)(86*scale);t+height+d<bmp.Height;t++){
    int bg=at(x0,t+d),fill=at(probe,t+d),contrast=Math.Abs(fill-bg);
    if(contrast<(dimmed?5:10)||contrast>21||Math.Abs(at(probe,t-1)-bg)>2||Math.Abs(at(probe,t)-fill)>2)continue;
    int b=t+height;
    while(b>t+height-3&&Math.Abs(at(probe,b-1)-fill)>2)b--;
    if(Math.Abs(at(probe,b-1)-fill)>2||Math.Abs(at(probe,b+2)-bg)>2)continue;
    int y=t+height/2,l=x0;
    while(l<probe&&Math.Abs(at(l,y)-fill)>2)l++;
    if(l<x0+d||l>probe-2*d||Math.Abs(at(l-d,y)-bg)>2||Math.Abs(at(l+2,t+2)-bg)>2)continue;
    int edge=probe;
    while(edge<bmp.Width-d&&Math.Abs(at(edge,t+d)-fill)<=2)edge++;
    if(edge-l<28*d||edge-l>100*d)continue;
    int r=edge;
    while(r<bmp.Width-d&&Math.Abs(at(r,y)-fill)<=2)r++;
    if(r>=bmp.Width-d||r-edge>2*d||Math.Abs(at(r+d,y)-bg)>2||Math.Abs(at(r-3,t+2)-bg)>2)continue;
    if(Math.Abs(at(l+d,y)-fill)>2||Math.Abs(at(r-d,y)-fill)>2||Math.Abs(at(r-4*d,b-3)-fill)>2)continue;
    if(dimmed&&r>sheet.L&&b>sheet.T&&t<sheet.B)continue;
    int cost=Math.Abs(contrast-(dimmed?8:14))*2+(Math.Abs(last.T-t)<3?0:1);
    if(cost<score){score=cost;best=new Win.Rect{L=l,T=t,R=r,B=b};}
   }
   return best;
  }finally{bmp.UnlockBits(data);}
 }
 readonly Window surface;
 readonly IntPtr handle;
 readonly Canvas canvas=new Canvas{ClipToBounds=true};
 readonly Grid row=new Grid();
 readonly TranslateTransform shift=new TranslateTransform();
 readonly TranslateTransform wash=new TranslateTransform();
 GlowPalette current;
 Win.Rect previous,frame;
 public SidebarGlow(IntPtr host){
  surface=new Window{Title="Muse Wallpaper Sidebar Glow",WindowStyle=WindowStyle.None,
   AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,
   IsHitTestVisible=false,Focusable=false,ResizeMode=ResizeMode.NoResize,Width=1,Height=1,Content=canvas};
  handle=new WindowInteropHelper(surface){Owner=host}.EnsureHandle();
  Win.SetWindowLong(handle,-20,Win.GetWindowLong(handle,-20)|Win.Flags);
  canvas.Children.Add(row);
  row.RenderTransform=shift;
  Recolor(GlowPalette.All[0]);
 }
 public void Recolor(GlowPalette palette){
  if(current==palette)return;
  current=palette;
  Paint(row,wash,palette);
 }
 public static void Paint(Grid row,TranslateTransform wash,GlowPalette palette){
  row.Children.Clear();
  var flash=new Border();
  var fill=new LinearGradientBrush(palette.Tint(1,34),palette.Tint(4,5),0);
  fill.GradientStops.Add(new GradientStop(palette.Tint(3,18),.35));
  row.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=fill,BorderThickness=new Thickness(.8),
   BorderBrush=new LinearGradientBrush(palette.Tint(1,69),palette.Tint(4,32),0)});
  var wave=new LinearGradientBrush(palette.Tint(1,0),palette.Tint(3,0),10);
  wave.GradientStops.Add(new GradientStop(palette.Tint(0,51),.5));
  wave.RelativeTransform=wash;
  flash.Background=wave;flash.CornerRadius=new CornerRadius(12);
  wash.X=-1;
  row.Children.Add(flash);
  var ember=palette.Strip(90);
  foreach(double w in new[]{14,10,6,2.6}){
   var bar=new Border{Width=w,Height=18+w*.5,CornerRadius=new CornerRadius(w/2),
    Margin=new Thickness(5-w/2,0,0,0),HorizontalAlignment=HorizontalAlignment.Left,
    VerticalAlignment=VerticalAlignment.Center,Background=ember,Opacity=w>12?.04:w>8?.08:w>5?.22:1};
   row.Children.Add(bar);
  }
 }
 public void Show(Win.Rect bounds,Win.Rect box,double scale){
  if(box.Width==0||(Win.GetWindowLong(handle,-20)&Win.Flags)!=Win.Flags){Hide();return;}
  bool same=surface.IsVisible&&frame.Equals(bounds)&&previous.L==box.L&&previous.Width==box.Width;
  if(same&&previous.Equals(box))return;
  int pad=(int)Math.Ceiling(5*scale);
  if(!surface.IsVisible)surface.Show();
  if(!same&&!Win.SetWindowPos(handle,IntPtr.Zero,bounds.L+box.L-pad,bounds.T,box.Width+2*pad,bounds.Height,0x54)){Hide();return;}
  Canvas.SetLeft(row,pad/scale);
  row.Width=box.Width/scale;row.Height=box.Height/scale;
  double from=shift.Y,to=box.T/scale;
  shift.BeginAnimation(TranslateTransform.YProperty,null);
  shift.Y=to;
  wash.BeginAnimation(TranslateTransform.XProperty,null);
  if(same&&Math.Abs(previous.T-box.T)>3&&SystemParameters.ClientAreaAnimation){
   var slide=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(285)){
    FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
   shift.BeginAnimation(TranslateTransform.YProperty,slide);
   wash.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-1,1,TimeSpan.FromMilliseconds(475)){FillBehavior=FillBehavior.Stop});
  }
  previous=box;frame=bounds;
 }
 public void Hide(){if(surface.IsVisible)surface.Hide();}
 public void Dispose(){surface.Close();}
}
}
