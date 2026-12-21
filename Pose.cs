using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MuseWall {
internal enum Gesture { Wave, Ears, Tail, Kick, Wink }

internal sealed class Pose : FrameworkElement {
 // Coordinates are in chibi.png's original 192 x 320 canvas. The rotating
 // pieces overlap the stationary drawing at the cuff, hairline or hem.
 static readonly Rect canvas=new Rect(0,0,192,320);
 readonly BitmapSource art;
 internal readonly RotateTransform Head=new RotateTransform(0,95,139);
 internal Gesture? Current {get;private set;}
 static readonly DependencyProperty Amount=DependencyProperty.Register("Amount",typeof(double),typeof(Pose),
  new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender,(s,e)=>{
   var pose=(Pose)s;
   pose.Head.Angle=pose.Current==Gesture.Wink?5.6*(double)e.NewValue:0;
  }));

 static Geometry Mask(string path){
  var shape=Geometry.Parse(path);
  shape.Freeze();
  return shape;
 }
 static Geometry Remainder(Geometry part){
  var rest=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(canvas),part);
  rest.Freeze();
  return rest;
 }
 static readonly Geometry hand=Mask("M0,96 H30 L32,112 L36,117 L40,118.9 L43,120 L48,130 Q44,153 18,154 L0,153 Z");
 static readonly Geometry sleeve=Remainder(Mask("M0,96 H30 L32,112 L36,117 L40,118.9 L43,120 L47,128 Q42,143 15,149 H0 Z"));
 static readonly Geometry earL=Mask("M29,14 H73 V58 Q59,66 48,70 H29 Z");
 static readonly Geometry earR=Mask("M108,0 H147 V59 L137,70 Q120,55 108,52 Z");
 static readonly Geometry hair=Remainder(Mask("M29,14 H73 V46 Q59,54 47,68 H29 Z M108,0 H147 V56 L137,66 Q121,49 108,45 Z"));
 static readonly Geometry tail=Mask("M131,227 L140,227 L152,232 L174,232 V260 H131 L129,251 Z");
 static readonly Geometry skirt=Remainder(Mask("M133.5,225.8 L145,229 L151,232 H174 V260 H130 L129.7,251 Q137,249 144.8,240 Z"));
 static readonly Geometry leg=Mask("M97,256.7 L117,255.7 L132,260 H146 V302 H104 L97,268 Z");
 static readonly Geometry hem=Remainder(Mask("M96,260 L120,256 L132,260 H146 V302 H104 L96,268 Z"));
 static readonly Geometry face=Mask("M22,0 H172 V101 L158,104 L164,120 L150,116 L141,114 Q134,130 115,139 Q95,150 71,137 L64,132 L53,129 L46,119 L38,118 L30,106 Z");
 static readonly Geometry neck=Remainder(Mask("M22,0 H172 V101 L158,104 L162,116 L149,113 L139,109 Q130,127 112,135 Q95,144 72,134 L62,128 L53,124 L46,119 L38,118 L30,106 Z"));
 static readonly Geometry star=Mask("M0,-1 Q.15,-.15 .8,0 Q.15,.15 0,1 Q-.15,.15 -.8,0 Q-.15,-.15 0,-1 Z");

 static DoubleAnimationUsingKeyFrames Keys(params double[] data){
  var anim=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  anim.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.Zero));
  for(int i=0;i<data.Length;i+=2)
   anim.KeyFrames.Add(new SplineDoubleKeyFrame(data[i+1],TimeSpan.FromMilliseconds(data[i]),new KeySpline(.36,0,.42,1)));
  Timeline.SetDesiredFrameRate(anim,30);
  anim.Freeze();
  return anim;
 }
 static readonly DoubleAnimationUsingKeyFrames wave=Keys(210,1,420,-.38,640,.95,840,-.28,1050,.52,1280,0);
 static readonly DoubleAnimationUsingKeyFrames twitch=Keys(100,1,230,-.22,350,.55,540,0,730,0,835,.85,1030,0);
 static readonly DoubleAnimationUsingKeyFrames wag=Keys(250,-.68,570,1,900,-.56,1200,.7,1470,-.3,1710,0);
 static readonly DoubleAnimationUsingKeyFrames kick=Keys(310,1,620,-.28,920,.64,1210,-.15,1490,0);
 static readonly DoubleAnimationUsingKeyFrames lean=Keys(360,1,740,1,1110,-.12,1320,0);
 internal static readonly DoubleAnimationUsingKeyFrames WinkTiming=Keys(205,0,320,1,630,1,795,0);

 internal Pose(BitmapSource source){art=source;}
 internal void Play(Gesture gesture){
  Current=gesture;
  DoubleAnimationUsingKeyFrames motion;
  switch(gesture){
   case Gesture.Wave:motion=wave;break;
   case Gesture.Ears:motion=twitch;break;
   case Gesture.Tail:motion=wag;break;
   case Gesture.Kick:motion=kick;break;
   default:motion=lean;break;
  }
  BeginAnimation(Amount,motion);
 }
 internal void Reset(){
  BeginAnimation(Amount,null);
  Head.Angle=0;
 }
 void Draw(DrawingContext dc,Geometry clip,Transform transform=null){
  if(transform!=null)dc.PushTransform(transform);
  dc.PushClip(clip);
  dc.DrawImage(art,canvas);
  dc.Pop();
  if(transform!=null)dc.Pop();
 }
 static void Spark(DrawingContext dc,double x,double y,double radius){
  dc.PushTransform(new MatrixTransform(radius,0,0,radius,x,y));
  dc.DrawGeometry(Brushes.Gold,new Pen(Brushes.FloralWhite,.16),star);
  dc.Pop();
 }
 protected override void OnRender(DrawingContext dc){
  double a=(double)GetValue(Amount);
  if(Math.Abs(a)<.0001){dc.DrawImage(art,canvas);return;}
  switch(Current){
   case Gesture.Wave:
    Draw(dc,sleeve);
    Draw(dc,hand,new RotateTransform(19*a,32,139));
    break;
   case Gesture.Ears:
    Draw(dc,earL,new RotateTransform(-18*a,54,55));
    Draw(dc,earR,new RotateTransform(12*a,125,49));
    Draw(dc,hair);
    break;
   case Gesture.Tail:
    Draw(dc,tail,new RotateTransform(18*a,133,241));
    Draw(dc,skirt);
    break;
   case Gesture.Kick:
    Draw(dc,leg,new RotateTransform(24*a,110,263));
    Draw(dc,hem);
    break;
   case Gesture.Wink:
    Draw(dc,neck);
    Draw(dc,face,Head);
    if(a>.05){
     Spark(dc,27,78-6*a,10*a);
     Spark(dc,16,87-3*a,5*a);
    }
    break;
  }
 }
}
}
