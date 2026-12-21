using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MuseWall {
internal sealed class Mascot : Viewbox {
 readonly DispatcherTimer timer=new DispatcherTimer();
 readonly DispatcherTimer gestures=new DispatcherTimer();
 readonly Pose pose;
 readonly Gesture[] order=(Gesture[])Enum.GetValues(typeof(Gesture));
 int index;
 readonly Random rng=new Random();
 readonly ScaleTransform breath=new ScaleTransform();
 readonly RotateTransform tilt=new RotateTransform();
 readonly DoubleAnimationUsingKeyFrames blink=new DoubleAnimationUsingKeyFrames();
 readonly Eyelids lids;

 internal Mascot(BitmapSource art){
  Stretch=Stretch.Uniform;
  // Both layers share the illustration's coordinates, including at fractional DPI.
  var body=new Grid{Width=192,Height=320,UseLayoutRounding=false};
  pose=new Pose(art);
  body.Children.Add(pose);
  lids=new Eyelids(art){RenderTransform=pose.Head};
  body.Children.Add(lids);
  Child=body;
  var motion=new TransformGroup();
  motion.Children.Add(breath);
  motion.Children.Add(tilt);
  body.RenderTransformOrigin=new Point(.5,.98);
  body.RenderTransform=motion;

  blink.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.Zero));
  blink.KeyFrames.Add(new SplineDoubleKeyFrame(1,TimeSpan.FromMilliseconds(90),new KeySpline(.3,0,.55,1)));
  blink.KeyFrames.Add(new LinearDoubleKeyFrame(1,TimeSpan.FromMilliseconds(145)));
  blink.KeyFrames.Add(new SplineDoubleKeyFrame(0,TimeSpan.FromMilliseconds(285),new KeySpline(.25,0,.4,1)));
  blink.FillBehavior=FillBehavior.Stop;
  blink.Freeze();
  timer.Tick+=(s,e)=>{
   lids.BeginAnimation(Eyelids.Closure,blink);
   timer.Interval=TimeSpan.FromMilliseconds(rng.Next(3300,6900));
  };
  gestures.Tick+=(s,e)=>{
   if(index==order.Length)index=0;
   int pick=rng.Next(index,order.Length);
   if(index==0&&order[pick]==pose.Current)pick=(pick+1)%order.Length;
   Gesture next=order[pick];
   order[pick]=order[index];order[index++]=next;
   if(next==Gesture.Wink){
    // Leave time for the wink to finish before resuming normal blinks.
    timer.Stop();
    lids.BeginAnimation(Eyelids.Closure,null);
    timer.Interval=TimeSpan.FromMilliseconds(rng.Next(2100,4200));
    timer.Start();
    lids.BeginAnimation(Eyelids.Wink,Pose.WinkTiming);
   }
   pose.Play(next);
   gestures.Interval=TimeSpan.FromMilliseconds(rng.Next(5100,8200));
  };
 }
 internal void EnableHeadPat(Border owner){
  new HeadPat(owner,this,(Grid)Child,lids,Eyelids.Closure);
 }
 static DoubleAnimation Cycle(double from,double to){
  var cycle=new DoubleAnimation(from,to,TimeSpan.FromSeconds(2.1)){
   AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
   EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
  Timeline.SetDesiredFrameRate(cycle,24);
  return cycle;
 }
 internal void Run(bool enable){
  if(timer.IsEnabled==enable)return;
  if(enable){
   breath.BeginAnimation(ScaleTransform.ScaleYProperty,Cycle(1,1.019));
   breath.BeginAnimation(ScaleTransform.ScaleXProperty,Cycle(1,1.006));
   tilt.BeginAnimation(RotateTransform.AngleProperty,Cycle(0,-.45));
   timer.Interval=TimeSpan.FromMilliseconds(rng.Next(2200,4800));
   timer.Start();
   gestures.Interval=TimeSpan.FromMilliseconds(rng.Next(1600,3000));
   gestures.Start();
  }else{
   timer.Stop();
   gestures.Stop();
   pose.Reset();
   lids.BeginAnimation(Eyelids.Wink,null);
   lids.BeginAnimation(Eyelids.Closure,null);
   breath.BeginAnimation(ScaleTransform.ScaleYProperty,null);
   breath.BeginAnimation(ScaleTransform.ScaleXProperty,null);
   tilt.BeginAnimation(RotateTransform.AngleProperty,null);
  }
 }

 sealed class Eyelids : FrameworkElement {
  internal static readonly DependencyProperty Closure=DependencyProperty.Register("Closure",typeof(double),typeof(Eyelids),
   new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
  internal static readonly DependencyProperty Wink=DependencyProperty.Register("Wink",typeof(double),typeof(Eyelids),
   new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
  readonly BitmapSource art;
  // The hair overlaps the outside corners. Trace each eye separately on the tilted face.
  readonly Geometry left=Geometry.Parse("M62,118 L64,113 Q68,107 73,107 Q82,106 83.5,115 L83,122 Q81,126 71,125 L67,123 L65,120 Z");
  readonly Geometry right=Geometry.Parse("M101,109 Q102,101 111,101 Q120,99.5 124,105 L127.5,109 L124.5,112 Q122,120 111,120 Q105,119 104,112 Z");
  readonly Brush skin=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1),
   GradientStops={new GradientStop(Color.FromRgb(255,235,224),0),
    new GradientStop(Color.FromRgb(255,246,235),.66),new GradientStop(Color.FromRgb(255,222,214),1)}};
  readonly Brush lash=new SolidColorBrush(Color.FromRgb(88,52,54));
  readonly Pen edge;
  internal Eyelids(BitmapSource source){
   art=source;IsHitTestVisible=false;
   left.Freeze();right.Freeze();skin.Freeze();lash.Freeze();
   var fade=skin.Clone();
   fade.Opacity=.48;
   edge=new Pen(fade,2.4);
   edge.Freeze();
  }
  protected override void OnRender(DrawingContext dc){
   double wink=(double)GetValue(Wink);
   double t=Math.Max(wink,(double)GetValue(Closure));
   if(t<=.001)return;
   dc.PushOpacity(Math.Min(1,t*5));
   Eye(dc,left,t,new Point(63.7+.8*t,118),new Point(67,108+15*t),
    new Point(79,104.5+18*t),new Point(81.6,113+4*t),1);
   if(wink<=.001)Eye(dc,right,t,new Point(125-.9*t,109.2),new Point(121,100+16*t),
    new Point(106,100.5+17*t),new Point(103,108.5+4*t),-1);
   dc.Pop();
  }
  void Eye(DrawingContext dc,Geometry patch,double t,Point a,Point b,Point c,Point d,int side){
   dc.DrawGeometry(skin,edge,patch);
   // Move the upper lashes and lower lid together over the stationary iris.
   var opening=new StreamGeometry();
   using(var p=opening.Open()){
    p.BeginFigure(a,true,true);
    p.BezierTo(b,c,d,true,false);
    p.BezierTo(new Point(c.X,c.Y+22*(1-t)),new Point(b.X,b.Y+21*(1-t)),a,false,false);
   }
   if(t<.995){
    dc.PushClip(opening);
    dc.DrawImage(art,new Rect(0,0,192,320));
    dc.Pop();
   }
   var lashes=new StreamGeometry();
   using(var p=lashes.Open()){
    p.BeginFigure(new Point(a.X-side*2.6,a.Y-2.4),true,true);
    p.QuadraticBezierTo(new Point(a.X-side*1.4,a.Y-1),new Point(a.X+side*.5,a.Y-1.2),true,false);
    p.BezierTo(new Point(b.X,b.Y-1.6),new Point(c.X,c.Y-1.4),d,true,false);
    p.BezierTo(new Point(c.X,c.Y+1.3),new Point(b.X,b.Y+1.6),new Point(a.X,a.Y+1.1),true,false);
    p.QuadraticBezierTo(new Point(a.X-side*1.6,a.Y),new Point(a.X-side*2.6,a.Y-2.4),true,false);
   }
   dc.DrawGeometry(lash,null,lashes);
  }
 }
}
}
