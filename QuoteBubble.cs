using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MuseWall {
// A separate layered surface keeps the mascot's input area and drag offsets unchanged.
internal sealed class QuoteBubble : IDisposable {
 readonly Window window;
 readonly TextBlock label;
 readonly Border card;
 readonly Canvas canvas;
 readonly Path tail;
 readonly IntPtr handle;
 readonly RotateTransform direction=new RotateTransform();
 double preferredWidth;
 Win.Rect previous;
 const int Pad=10;
 public QuoteBubble(IntPtr owner){
  var paper=new SolidColorBrush(Color.FromRgb(255,252,250));
  label=new TextBlock{FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14,
   Foreground=new SolidColorBrush(Color.FromRgb(63,54,79)),TextWrapping=TextWrapping.Wrap,
   LineHeight=21,VerticalAlignment=VerticalAlignment.Center};
  var row=new DockPanel();
  row.Children.Add(new Path{Data=Geometry.Parse("M 6,0 Q 6.6,5 12,6 Q 6.6,7 6,12 Q 5,7 0,6 Q 5,5 6,0 Z M 13,10 Q 13.5,12.5 16,13 Q 13.5,13.5 13,16 Q 12.5,13.5 10,13 Q 12.5,12.5 13,10 Z"),
   Fill=new SolidColorBrush(Color.FromRgb(147,116,202)),Width=16,Height=16,
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
  row.Children.Add(label);
  card=new Border{Background=paper,CornerRadius=new CornerRadius(15),Padding=new Thickness(13,9,15,9),Child=row};
  tail=new Path{Fill=paper,Data=Geometry.Parse("M -9,-1 Q -5,1 0,8 Q 5,1 9,-1 Z"),RenderTransform=direction};
  canvas=new Canvas{Opacity=0,IsHitTestVisible=false,
   Effect=new DropShadowEffect{BlurRadius=9,ShadowDepth=2,Opacity=.24,Color=Color.FromRgb(32,22,49)}};
  canvas.Children.Add(card);canvas.Children.Add(tail);
  Canvas.SetLeft(card,Pad);Canvas.SetTop(card,Pad);
  window=new Window{Title="Muse Wallpaper Quote",Content=canvas,WindowStyle=WindowStyle.None,
   AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,
   Focusable=false,ResizeMode=ResizeMode.NoResize,Width=1,Height=1};
  var helper=new WindowInteropHelper(window){Owner=owner};
  handle=helper.EnsureHandle();
  Win.SetWindowLong(handle,-20,Win.GetWindowLong(handle,-20)|Win.Flags);
  if((Win.GetWindowLong(handle,-20)&Win.Flags)!=Win.Flags){
   window.Close();throw new InvalidOperationException("语录气泡无法启用鼠标穿透");
  }
 }
 public void Show(string text){
  label.Text=text;
  // Balance short two-line quotes so the last word isn't stranded on a line.
  label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
  double natural=label.DesiredSize.Width;
  preferredWidth=natural>220&&natural<360?Math.Ceiling(natural*.55)+60:272;
  previous=new Win.Rect();
  canvas.BeginAnimation(UIElement.OpacityProperty,null);
  canvas.Opacity=0;
 }
 public void Place(Win.Rect host,Win.Rect avatar,double scale){
  // Prefer the space above the ears, then below the feet or beside the mascot.
  double space=Math.Max(avatar.L-host.L,host.R-avatar.R)/scale;
  double width=host.Width/scale,height=host.Height/scale;
  card.MaxWidth=Math.Max(1,Math.Min(preferredWidth,width-2*Pad));
  card.Measure(new Size(card.MaxWidth,double.PositiveInfinity));
  double w=Math.Ceiling(card.DesiredSize.Width),h=Math.Ceiling(card.DesiredSize.Height);
  double cx=((avatar.L+avatar.R)*.5-host.L)/scale;
  double above=(avatar.T-host.T)/scale,below=(host.B-avatar.B)/scale;
  double x=Math.Max(Pad,Math.Min(width-Pad-w,cx-w/2)),y,tx,ty,angle;
  if(Math.Max(above,below)>=h+2*Pad-6){
   bool up=above>=h+2*Pad-6;
   y=up?above-Pad-h+6:height-below+Pad-6;
   tx=Math.Max(18,Math.Min(w-18,cx-x));ty=up?h:0;angle=up?0:180;
  }else{
   card.MaxWidth=Math.Max(1,Math.Min(preferredWidth,space-2*Pad+6));
   card.Measure(new Size(card.MaxWidth,double.PositiveInfinity));
   w=Math.Ceiling(card.DesiredSize.Width);h=Math.Ceiling(card.DesiredSize.Height);
   bool left=avatar.L-host.L>=host.R-avatar.R;
   x=left?(avatar.L-host.L)/scale-Pad-w+6:(avatar.R-host.L)/scale+Pad-6;
   double cy=above+avatar.Height*.33/scale;
   y=Math.Max(Pad,Math.Min(height-Pad-h,cy-h*.5));
   tx=left?w:0;ty=Math.Max(18,Math.Min(h-18,cy-y));angle=left?-90:90;
  }
  if(w<60||h+2*Pad>height){Hide();return;}
  var r=new Win.Rect{L=host.L+(int)Math.Round((x-Pad)*scale),T=host.T+(int)Math.Round((y-Pad)*scale)};
  r.R=r.L+(int)Math.Ceiling((w+2*Pad)*scale);
  r.B=r.T+(int)Math.Ceiling((h+2*Pad)*scale);
  Canvas.SetLeft(tail,Pad+tx);Canvas.SetTop(tail,Pad+ty);
  direction.Angle=angle;
  if(previous.Equals(r)&&window.IsVisible)return;
  bool opening=previous.Width==0||!window.IsVisible;
  if(!window.IsVisible)window.Show();
  Win.SetWindowPos(handle,IntPtr.Zero,r.L,r.T,r.Width,r.Height,0x54);
  previous=r;
  if(opening){
   var fade=new DoubleAnimationUsingKeyFrames();
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.Zero));
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,TimeSpan.FromMilliseconds(180)));
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,TimeSpan.FromMilliseconds(4650)));
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.FromSeconds(5)));
   canvas.BeginAnimation(UIElement.OpacityProperty,fade);
  }
 }
 public void Hide(){if(window.IsVisible)window.Hide();}
 public void Dispose(){window.Close();}
}
}
