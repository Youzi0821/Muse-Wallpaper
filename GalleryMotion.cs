using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MuseWall {
// Preview playback is separate from the wallpaper. Only the current surface owns a decoder.
internal sealed class GalleryMotion {
 readonly DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
 readonly Window window;
 readonly Border full;
 MediaPlayer video;
 Border surface,indicator;
 Wall pending;
 public GalleryMotion(Window owner){
  window=owner;
  full=(Border)owner.FindName("FullVideo");
  delay.Tick+=(s,e)=>{delay.Stop();Play();};
  owner.Deactivated+=(s,e)=>Stop();
  owner.IsVisibleChanged+=(s,e)=>{if(!owner.IsVisible)Stop();};
  owner.StateChanged+=(s,e)=>{if(owner.WindowState==WindowState.Minimized)Stop();};
  owner.Activated+=(s,e)=>{
   if(full.IsVisible)Expand((Wall)full.Tag);
  };
 }
 static DoubleAnimation Ease(double from,double to,int ms){
  return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  };
 }
 static DoubleAnimationUsingKeyFrames Reveal(double from,double to,int wait,int duration){
  var keys=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  keys.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,TimeSpan.Zero));
  if(wait>0)keys.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,TimeSpan.FromMilliseconds(wait)));
  keys.KeyFrames.Add(new EasingDoubleKeyFrame(to,TimeSpan.FromMilliseconds(wait+duration),new CubicEase{EasingMode=EasingMode.EaseOut}));
  return keys;
 }
 public static void Enter(FrameworkElement view,int distance=9,int wait=0){
  if(!SystemParameters.ClientAreaAnimation)return;
  var offset=new TranslateTransform();
  view.RenderTransform=offset;
  offset.BeginAnimation(TranslateTransform.YProperty,Reveal(distance,0,wait,245));
  view.BeginAnimation(UIElement.OpacityProperty,Reveal(.1,1,wait,210));
 }
 public void Attach(Button card,Grid tile,Wall wall){
  var lift=new TranslateTransform();
  ((Border)card.Content).RenderTransform=lift;
  ToolTipService.SetInitialShowDelay(card,1800);
  var layer=new Border{CornerRadius=new CornerRadius(11),IsHitTestVisible=false};
  var label=new Border{Background=new SolidColorBrush(Color.FromArgb(192,18,17,34)),
   CornerRadius=new CornerRadius(6),Padding=new Thickness(8,3,8,3),Margin=new Thickness(10),
   HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
   Visibility=Visibility.Collapsed,IsHitTestVisible=false,
   Child=new TextBlock{Text="▶  静音预览",Foreground=Brushes.White,FontSize=11}};
  if(Panel.CanPlayDirect(wall)){
   tile.Children.Insert(1,layer);
   tile.Children.Add(label);
  }
  bool tried=false;
  Action start=()=>{
   if(tried||!Panel.CanPlayDirect(wall)||!window.IsActive||full.IsVisible||surface==layer)return;
   tried=true;
   Stop();
   surface=layer;indicator=label;pending=wall;
   delay.Start();
  };
  card.MouseEnter+=(s,e)=>{
   tried=false;
   if(SystemParameters.ClientAreaAnimation){
    lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-3,TimeSpan.FromMilliseconds(160)){EasingFunction=new CubicEase()});
   }
   start();
  };
  card.MouseMove+=(s,e)=>{if(surface==null)start();};
  card.MouseLeave+=(s,e)=>{
   tried=false;
   if(surface==layer)Stop();
   lift.BeginAnimation(TranslateTransform.YProperty,Ease(lift.Y,0,185));
  };
 }
 public void Expand(Wall wall){
  Stop();
  full.Tag=wall;
  if(!Panel.CanPlayDirect(wall)||!window.IsActive)return;
  surface=full;pending=wall;Play();
 }
 void Play(){
  if(surface==null||!surface.IsVisible||!window.IsActive||!Panel.CanPlayDirect(pending)){Stop();return;}
  var p=new MediaPlayer{IsMuted=true,Volume=0};
  video=p;
  p.MediaOpened+=(s,e)=>{
   if(video!=p)return;
   if(!p.HasVideo||p.NaturalVideoWidth<=0||p.NaturalVideoHeight<=0){Stop();return;}
   var drawing=new VideoDrawing{Player=p,Rect=new Rect(0,0,p.NaturalVideoWidth,p.NaturalVideoHeight)};
   surface.Background=new DrawingBrush(drawing){Stretch=surface==full?Stretch.Uniform:Stretch.UniformToFill};
   if(surface==full)((Image)window.FindName("FullImage")).Opacity=0;
   if(indicator!=null)indicator.Visibility=Visibility.Visible;
   if(SystemParameters.ClientAreaAnimation)surface.BeginAnimation(UIElement.OpacityProperty,Ease(0,1,240));
  };
  p.MediaFailed+=(s,e)=>{if(video==p)Stop();};
  p.MediaEnded+=(s,e)=>{if(video==p){p.Position=TimeSpan.Zero;p.Play();}};
  try{p.Open(new Uri(pending.VideoFile,UriKind.Absolute));p.Play();}
  catch(Exception){Stop();}
 }
 public void Stop(){
  delay.Stop();
  var previous=video;video=null;
  if(surface!=null){
   if(surface==full)((Image)window.FindName("FullImage")).Opacity=1;
   surface.BeginAnimation(UIElement.OpacityProperty,null);
   surface.Background=null;
  }
  if(indicator!=null)indicator.Visibility=Visibility.Collapsed;
  surface=indicator=null;pending=null;
  if(previous!=null)previous.Close();
 }
}
}
