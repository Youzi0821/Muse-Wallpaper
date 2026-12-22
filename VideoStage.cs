using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MuseWall {
internal sealed class ColorFilterEffect : ShaderEffect {
 static readonly object Sync=new object();
 static PixelShader cached;
 static bool attempted;

 const string HlslSource=@"
sampler2D implicitInput : register(s0);
float brightness : register(c0);
float contrast   : register(c1);
float saturation : register(c2);
float4 main(float2 uv : TEXCOORD) : COLOR {
 float4 col = tex2D(implicitInput, uv);
 float3 rgb = col.rgb * brightness;
 rgb = (rgb - 0.5) * contrast + 0.5;
 float luma = dot(rgb, float3(0.2126, 0.7152, 0.0722));
 rgb = lerp(float3(luma, luma, luma), rgb, saturation);
 return float4(saturate(rgb) * col.a, col.a);
}";

 [DllImport("d3dcompiler_47.dll",CallingConvention=CallingConvention.StdCall)]
 static extern int D3DCompile(
  byte[] srcData,IntPtr srcDataSize,string sourceName,
  IntPtr defines,IntPtr include,string entryPoint,string target,
  uint flags1,uint flags2,out IntPtr code,out IntPtr errorMsgs);

 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetPtrFn(IntPtr self);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetSizeFn(IntPtr self);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);

 internal static byte[] CompileBytecode(string source=HlslSource){
  byte[] src=Encoding.ASCII.GetBytes(source);
  IntPtr code=IntPtr.Zero,err=IntPtr.Zero;
  int hr=D3DCompile(src,(IntPtr)src.Length,"wallfilter.hlsl",IntPtr.Zero,IntPtr.Zero,"main","ps_2_0",0,0,out code,out err);
  if(err!=IntPtr.Zero){
   IntPtr evt=Marshal.ReadIntPtr(err);
   var rel=(ReleaseFn)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(evt,2*IntPtr.Size),typeof(ReleaseFn));
   rel(err);
  }
  if(hr!=0||code==IntPtr.Zero)return null;
  try{
   IntPtr vt=Marshal.ReadIntPtr(code);
   var gp=(GetPtrFn)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt,3*IntPtr.Size),typeof(GetPtrFn));
   var gs=(GetSizeFn)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt,4*IntPtr.Size),typeof(GetSizeFn));
   int sz=(int)gs(code);
   if(sz<=0)return null;
   byte[] bytes=new byte[sz];
   Marshal.Copy(gp(code),bytes,0,sz);
   return bytes;
  }finally{
   IntPtr vt=Marshal.ReadIntPtr(code);
   var rel=(ReleaseFn)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt,2*IntPtr.Size),typeof(ReleaseFn));
   rel(code);
  }
 }

 static PixelShader GetShader(){
  lock(Sync){
   if(!attempted){
    attempted=true;
    try{
     byte[] bc=CompileBytecode();
     if(bc!=null&&bc.Length>0){
      var ps=new PixelShader();
      ps.SetStreamSource(new MemoryStream(bc,false));
      ps.Freeze();
      cached=ps;
     }
    }catch{cached=null;}
   }
   return cached;
  }
 }

 public static bool Available {get{return GetShader()!=null;}}

 public static readonly DependencyProperty InputProperty=
  ShaderEffect.RegisterPixelShaderSamplerProperty("Input",typeof(ColorFilterEffect),0);
 public static readonly DependencyProperty BrightnessProperty=
  DependencyProperty.Register("Brightness",typeof(double),typeof(ColorFilterEffect),new UIPropertyMetadata(1.0,PixelShaderConstantCallback(0)));
 public static readonly DependencyProperty ContrastProperty=
  DependencyProperty.Register("Contrast",typeof(double),typeof(ColorFilterEffect),new UIPropertyMetadata(1.0,PixelShaderConstantCallback(1)));
 public static readonly DependencyProperty SaturationProperty=
  DependencyProperty.Register("Saturation",typeof(double),typeof(ColorFilterEffect),new UIPropertyMetadata(1.0,PixelShaderConstantCallback(2)));

 public Brush Input {get{return (Brush)GetValue(InputProperty);}set{SetValue(InputProperty,value);}}
 public double Brightness {get{return (double)GetValue(BrightnessProperty);}set{SetValue(BrightnessProperty,value);}}
 public double Contrast {get{return (double)GetValue(ContrastProperty);}set{SetValue(ContrastProperty,value);}}
 public double Saturation {get{return (double)GetValue(SaturationProperty);}set{SetValue(SaturationProperty,value);}}

 public ColorFilterEffect(){
  var ps=GetShader();
  if(ps!=null)PixelShader=ps;
  UpdateShaderValue(InputProperty);
  UpdateShaderValue(BrightnessProperty);
  UpdateShaderValue(ContrastProperty);
  UpdateShaderValue(SaturationProperty);
 }
}

internal sealed partial class VideoStage : IDisposable {
 readonly Grid glassHost=new Grid{ClipToBounds=true};
 readonly Window win;
 readonly Grid root;
 readonly Grid blurHost;
 readonly Canvas canvas;
 readonly MediaElement media;
 readonly Border scrim;
 readonly ScaleTransform scaleTf=new ScaleTransform(1,1);
 readonly TranslateTransform transTf=new TranslateTransform(0,0);
 ColorFilterEffect colorFx;
 BlurEffect blurFx;
 WallOptions opts=new WallOptions();
 IntPtr hwnd=IntPtr.Zero;
 double natW=1920,natH=1080;
 bool failed,paused,disposed;
 public event Action Failed;

 public IntPtr Handle {get{return hwnd;}}
 public bool IsFailed {get{return failed;}}

 public VideoStage(string videoPath,WallOptions initial,int backColor){
  opts=(initial??new WallOptions()).Clone();
  opts.Clamp();

  media=new MediaElement{
   LoadedBehavior=MediaState.Manual,
   UnloadedBehavior=MediaState.Manual,
   IsMuted=true,
   Volume=0,
   Stretch=Stretch.Fill,
   ScrubbingEnabled=false,
   RenderTransformOrigin=new Point(0.5,0.5)
  };
  var tg=new TransformGroup();
  tg.Children.Add(scaleTf);
  tg.Children.Add(transTf);
  media.RenderTransform=tg;

  media.MediaOpened+=(s,e)=>{
   if(disposed)return;
   if(media.NaturalVideoWidth>0&&media.NaturalVideoHeight>0){
    natW=media.NaturalVideoWidth;
    natH=media.NaturalVideoHeight;
   }
   ApplySpeed();
   LayoutMedia();
  };
  media.MediaEnded+=(s,e)=>{
   if(disposed)return;
   try{
    media.Position=TimeSpan.Zero;
    ApplySpeed();
    if(!paused)media.Play();
   }catch{}
  };
  media.MediaFailed+=(s,e)=>{
   if(disposed)return;
   failed=true;
   var cb=Failed;
   if(cb!=null)cb();
  };

  canvas=new Canvas{ClipToBounds=false,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch};
  canvas.Children.Add(media);

  blurHost=new Grid{ClipToBounds=false,Background=Brushes.Transparent};
  blurHost.Children.Add(canvas);

  scrim=new Border{Background=Brushes.Black,Opacity=0,IsHitTestVisible=false};

  root=new Grid{ClipToBounds=true,Background=BrushFromWin32(backColor)};
  var viewport=new Grid{ClipToBounds=true,Background=Brushes.Transparent};
  viewport.Children.Add(blurHost);
  glassHost.Children.Add(viewport);
  root.Children.Add(glassHost);
  root.Children.Add(scrim);
  root.SizeChanged+=(s,e)=>LayoutMedia();

  win=new Window{
   Title="MuseWall-VideoStage",
   WindowStyle=WindowStyle.None,
   ResizeMode=ResizeMode.NoResize,
   AllowsTransparency=false,
   ShowInTaskbar=false,
   ShowActivated=false,
   Topmost=false,
   Left=-32000,Top=-32000,Width=640,Height=360,
   Background=BrushFromWin32(backColor),
   Content=root
  };
  hwnd=new WindowInteropHelper(win).EnsureHandle();
  win.Show();
  Win.Prepare(hwnd,100);

  ApplyOptions(opts);
  media.Source=new Uri(videoPath,UriKind.Absolute);
  ApplySpeed();
  media.Play();
 }

 static Brush BrushFromWin32(int color){
  if(color<=0)return Brushes.Black;
  var c=System.Drawing.ColorTranslator.FromWin32(color);
  var b=new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));
  b.Freeze();
  return b;
 }

 public void SetBackColor(int color){
  if(disposed)return;
  var b=BrushFromWin32(color);
  root.Background=b;
  win.Background=b;
 }

 public void ApplyOptions(WallOptions next){
  if(disposed||next==null)return;
  opts=next.Clone();
  opts.Clamp();

  // 1. Color filter shader (Brightness / Contrast / Saturation)
  if(opts.NeedsColorShader&&ColorFilterEffect.Available){
   if(colorFx==null)colorFx=new ColorFilterEffect();
   colorFx.Brightness=opts.Brightness/100.0;
   colorFx.Contrast=opts.Contrast/100.0;
   colorFx.Saturation=opts.Saturation/100.0;
   if(media.Effect!=colorFx)media.Effect=colorFx;
  }else{
   if(media.Effect!=null)media.Effect=null;
  }

  // 2. Gaussian Blur
  if(opts.Blur>0){
   if(blurFx==null)blurFx=new BlurEffect{KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
   blurFx.Radius=opts.Blur;
   if(blurHost.Effect!=blurFx)blurHost.Effect=blurFx;
  }else{
   if(blurHost.Effect!=null)blurHost.Effect=null;
  }

  // 3. Opacity & Darken scrim
  blurHost.Opacity=(100-opts.Transparency)/100.0;
  scrim.Opacity=opts.Darken/100.0;

  // 4. Speed & Framing
  ApplySpeed();
  LayoutMedia();
 }

 void ApplySpeed(){
  if(disposed)return;
  try{
   if(Math.Abs(media.SpeedRatio-opts.Speed)>0.001)media.SpeedRatio=opts.Speed;
  }catch{}
 }

 double GetDpiScale(){
  try{
   var src=PresentationSource.FromVisual(win);
   if(src!=null&&src.CompositionTarget!=null)return Math.Max(0.5,src.CompositionTarget.TransformToDevice.M11);
  }catch{}
  return 1.0;
 }

 internal static void ComputeLayout(
  double vw,double vh,double nw,double nh,double dpi,WallOptions o,
  out double bw,out double bh,out double sx,out double sy,out double tx,out double ty){
  if(vw<1)vw=640; if(vh<1)vh=360;
  if(nw<1)nw=1920; if(nh<1)nh=1080;
  if(dpi<0.5)dpi=1.0;

  switch(o.Fit){
   case "contain":{
    double s=Math.Min(vw/nw,vh/nh);
    bw=nw*s; bh=nh*s;
    break;
   }
   case "center":{
    bw=nw/dpi; bh=nh/dpi;
    break;
   }
   case "stretch":{
    bw=vw; bh=vh;
    break;
   }
   default:{ // cover
    double s=Math.Max(vw/nw,vh/nh);
    bw=nw*s; bh=nh*s;
    break;
   }
  }

  double z=o.Zoom/100.0;
  double blurPad=1.0;
  if(o.Blur>0&&(o.Fit=="cover"||o.Fit=="stretch")){
   blurPad=1.0+(o.Blur*2.0)/Math.Max(100.0,Math.Min(vw,vh));
  }
  double mag=z*blurPad;
  sx=o.FlipX?-mag:mag;
  sy=mag;

  double sw=bw*mag,sh=bh*mag;
  if(sw>vw+2.0)tx=(0.5-o.PosX/100.0)*(sw-vw);
  else tx=(o.PosX/100.0-0.5)*Math.Max(vw-sw,vw*0.5);

  if(sh>vh+2.0)ty=(0.5-o.PosY/100.0)*(sh-vh);
  else ty=(o.PosY/100.0-0.5)*Math.Max(vh-sh,vh*0.5);
 }

 void LayoutMedia(){
  if(disposed)return;
  double vw=root.ActualWidth,vh=root.ActualHeight;
  if(vw<1||vh<1)return;
  double bw,bh,sx,sy,tx,ty;
  ComputeLayout(vw,vh,natW,natH,GetDpiScale(),opts,out bw,out bh,out sx,out sy,out tx,out ty);
  media.Width=bw;
  media.Height=bh;
  Canvas.SetLeft(media,(vw-bw)*0.5);
  Canvas.SetTop(media,(vh-bh)*0.5);
  scaleTf.ScaleX=sx;
  scaleTf.ScaleY=sy;
  transTf.X=tx;
  transTf.Y=ty;
 }

 public void Pause(){
  if(disposed)return;
  if(!paused){
   paused=true;
   try{media.Pause();}catch{}
  }
  if(hwnd!=IntPtr.Zero&&Win.IsWindowVisible(hwnd))Win.ShowWindow(hwnd,0);
 }

 public void Resume(){
  if(disposed)return;
  if(paused){
   paused=false;
   try{ApplySpeed();media.Play();}catch{}
  }
 }

 public void Dispose(){
  if(disposed)return;
  disposed=true;
  try{media.Stop();media.Close();media.Source=null;}catch{}
  try{win.Close();}catch{}
  hwnd=IntPtr.Zero;
 }
}
}
