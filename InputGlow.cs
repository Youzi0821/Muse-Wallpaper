using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Drawing=System.Drawing;
using Imaging=System.Drawing.Imaging;

namespace MuseWall {
// Locate the rounded composer by its lower seam, then verify both curved ends.
// Coordinates are physical pixels relative to the untrimmed HWND.
internal static class Composer {
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,int flags);
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
 public static Win.Rect Measure(IntPtr host,Win.Rect bounds,double scale,bool input,bool sidebar,ref Win.Rect selected,GlassMap target=null,byte[] buffer=null){
  var last=selected;selected=new Win.Rect();
  if(IsHungAppWindow(host)||!Win.Visible(host))return new Win.Rect();
  int height=bounds.Height;
  using(var bitmap=new Drawing.Bitmap(bounds.Width,height,Imaging.PixelFormat.Format32bppRgb)){
   using(var g=Drawing.Graphics.FromImage(bitmap)){
    var dc=g.GetHdc();
    try{
     if(!PrintWindow(host,dc,2))return new Win.Rect();
    }finally{g.ReleaseHdc(dc);}
   }
   var row=sidebar||target!=null?SidebarGlow.Find(bitmap,scale,last):new Win.Rect();
   if(sidebar)selected=row;
   var box=input||target!=null?Find(bitmap,scale):new Win.Rect();
   if(target!=null){
    var visible=Win.Bounds(host);
    visible.L-=bounds.L;visible.R-=bounds.L;visible.T-=bounds.T;visible.B-=bounds.T;
    var detected=GlassMap.Detect(bitmap,scale,visible,box,row,buffer);
    target.Sheet=detected.Sheet;
    target.Width=detected.Width;target.Height=detected.Height;target.Scale=scale;
    target.Boxes.AddRange(detected.Boxes);
   }
   return input?box:new Win.Rect();
  }
 }
 public static Win.Rect Find(Drawing.Bitmap bitmap,double scale){
  var data=bitmap.LockBits(new Drawing.Rectangle(0,0,bitmap.Width,bitmap.Height),Imaging.ImageLockMode.ReadOnly,Imaging.PixelFormat.Format32bppRgb);
  try{return new Scan(data).Locate(scale);}
  finally{bitmap.UnlockBits(data);}
 }
 sealed class Scan {
  readonly Imaging.BitmapData pixels;
  public Scan(Imaging.BitmapData data){pixels=data;}
  int At(int x,int y){return Marshal.ReadByte(pixels.Scan0,y*pixels.Stride+x*4+1);}
  bool Match(int x,int y,int fill){return Math.Abs(At(x,y)-fill)<=4;}
  public Win.Rect Locate(double scale){
   int w=pixels.Width,h=pixels.Height,r=(int)Math.Round(29*scale),gap=Math.Max(2,r/9);
   if(w<8*r||h<4*r||r<10)return new Win.Rect();
   for(int b=h-gap-1;b>=h-3*r;b--){
    // The input may be offset to the right by the navigation rail.
    for(int probe=w/2;probe<w-r;probe+=r*2){
     int fill=At(probe,b-2);
     if(Math.Abs(fill-At(probe,b+gap))<9||!Match(probe,b-1,fill)||Match(probe,b,fill))continue;
     int l=probe,right=probe;
     while(l>0&&Match(l-1,b-2,fill)&&Match(l-1,b-1,fill))l--;
     while(right<w&&Match(right,b-2,fill)&&Match(right,b-1,fill))right++;
     probe=right;
     if(right-l<5*r||l<r/2||right>w-r/2)continue;
     int y=b-r;
     if(!Match(l,y,fill)||!Match(right-1,y,fill))continue;
     while(l>0&&Match(l-1,y,fill))l--;
     while(right<w&&Match(right,y,fill))right++;
     if(l<gap||right>=w-gap||right-l<6*r)continue;
     if(Math.Abs(At(l-gap,y)-fill)<8||Math.Abs(At(right+gap,y)-fill)<8)continue;
     int inset=r/5;
     if(Match(l+inset,b-inset,fill)||Match(right-inset,b-inset,fill))continue;
     int top=y;
     while(top>0&&Match(l+r/2,top-1,fill)&&Match(right-r/2,top-1,fill))top--;
     // At half the radius a circular corner is inset by ~0.134r.
     top-=(int)Math.Round(.134*r);
     if(top<gap||b-top<1.75*r)continue;
     int mid=(l+right)/2;
     for(int i=0;i<gap*2&&top>gap&&Match(mid,top-1,fill);i++)top--;
     while(top<y&&!Match(mid,top,fill))top++;
     if(b-top<1.75*r||Math.Abs(At(mid,top-gap)-fill)<8||
        Match(l+inset,top+inset,fill)||Match(right-inset,top+inset,fill)||
        !Match(l+gap,top+r,fill)||!Match(right-gap,top+r,fill))continue;
     return new Win.Rect{L=l,R=right,T=top,B=b};
    }
   }
   return new Win.Rect();
  }
 }
}
}
namespace MuseWall {
internal sealed class SettingsBurst {
 public int Revision;
 public long Due,Until;
 public void Signal(long now,bool wheel){
  Revision++;
  Due=now+(wheel?150:18);
  Until=now+680;
 }
 public void Sample(long now,bool changed){
  if(changed)Until=Math.Max(Until,now+320);
  Due=now+42;
 }
}
internal sealed class InputGlow : IDisposable {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 readonly IntPtr host;
 readonly System.Windows.Threading.Dispatcher ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
 Window surface;
 IntPtr handle;
 Win.Rect previous,frame;
 bool busy,disposed;
 long next;
 byte[] pixels;
 bool settings,foreground;
 bool listening;
 public bool FastSettings{get{return settings&&!listening&&GetForegroundWindow()==host;}}
 readonly SettingsBurst burst=new SettingsBurst();
 readonly System.Windows.Threading.DispatcherTimer pulse=new System.Windows.Threading.DispatcherTimer();
 Panel ownerPanel;
 double dpi;
 GlassMap latest;
 void Listen(bool enable){
  if(enable==listening)return;
  if(enable)listening=Ink.ListenSettings(host,OnSettingsInput);
  else{
   Ink.StopSettings(OnSettingsInput);listening=false;
   pulse.Stop();burst.Due=burst.Until=0;
  }
 }
 void Schedule(){
  pulse.Stop();
  pulse.Interval=TimeSpan.FromMilliseconds(Math.Max(1,burst.Due-time.ElapsedMilliseconds));
  pulse.Start();
 }
 void OnSettingsInput(bool wheel,int x,int y){
  // The shared mouse callback only posts work. Never capture or draw in it.
  ui.BeginInvoke((Action)delegate{
   if(disposed||!listening||latest==null||GetForegroundWindow()!=host||!ownerPanel.WantsGlass)return;
   var bounds=Win.Bounds(host);
   var sheet=latest.Sheet;
   x-=bounds.L;y-=bounds.T;
   bool inside=x>=sheet.L&&x<sheet.R&&y>=sheet.T&&y<sheet.B;
   if(wheel&&!inside)return;
   bool nav=inside&&x<sheet.L+224*dpi;
   burst.Signal(time.ElapsedMilliseconds,wheel);
   next=burst.Due;
   Schedule();
   if(wheel||nav)ownerPanel.SuspendCards(wheel&&!nav);
  },System.Windows.Threading.DispatcherPriority.Input);
 }
 readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();

 readonly bool input,sidebar;
 SidebarGlow rail;
 Win.Rect last;
 GlowPalette colors=GlowPalette.All[0];
 public void Recolor(GlowPalette value){
  colors=value;
  if(rail!=null)rail.Recolor(colors);
  var rim=surface==null?null:surface.Content as Rim;
  if(rim!=null)rim.Recolor(colors);
 }
 public InputGlow(IntPtr owner,bool inputEnabled,bool sidebarEnabled){
  host=owner;input=inputEnabled;sidebar=sidebarEnabled;
  pulse.Tick+=(s,e)=>{
   pulse.Stop();
   if(disposed||!listening||GetForegroundWindow()!=host||!ownerPanel.WantsGlass)return;
   if(time.ElapsedMilliseconds<burst.Due){Schedule();return;}
   if(!busy)Update(dpi,ownerPanel);
  };
 }
 public void Update(double scale,Panel panel){
  ownerPanel=panel;dpi=scale;
  bool active=GetForegroundWindow()==host;
  Listen(active&&settings&&panel!=null&&panel.WantsGlass);
  Win.Rect bounds;
  if(!Win.GetWindowRect(host,out bounds)||bounds.Width<320||bounds.Height<200){HideBoth();return;}
  if(!frame.Equals(bounds)){frame=bounds;HideBoth();next=0;}
  if(active&&!foreground)next=0;
  foreground=active;
  if(busy||time.ElapsedMilliseconds<next)return;
  busy=true;
  int revision=burst.Revision;
  long started=time.ElapsedMilliseconds;
  next=started+(active?160:850);
  var selected=last;
  var map=panel!=null&&panel.WantsGlass?new GlassMap():null;
  if(map==null){settings=false;pixels=null;}
  ThreadPool.QueueUserWorkItem(delegate{
   Win.Rect box=new Win.Rect();
   try{
    if(map!=null){
     int size=checked(bounds.Width*bounds.Height*4);
     if(pixels==null||pixels.Length!=size)pixels=new byte[size];
    }
    box=Composer.Measure(host,bounds,scale,input,sidebar,ref selected,map,pixels);
   }catch{selected=new Win.Rect();}
   finally{if(pixels!=null)Array.Clear(pixels,0,pixels.Length);}
   ui.BeginInvoke((Action)delegate{
    busy=false;
    if(disposed)return;
    if(revision!=burst.Revision&&listening){Schedule();return;}
    Win.Rect now;
    if(!Win.Visible(host)||!Win.GetWindowRect(host,out now)||!now.Equals(bounds)){HideBoth();return;}
    if(map!=null&&map.Width>0){
     settings=map.Sheet.Width>0&&panel.WantsGlass;
     Listen(settings&&GetForegroundWindow()==host);
     if(listening){
      burst.Sample(started,!map.Same(latest));
      if(time.ElapsedMilliseconds<burst.Until){next=burst.Due;Schedule();}
     }
     latest=settings?map:null;
     if(FastSettings)next=started+75;
     panel.AcceptGlass(map);
    }
    if(sidebar){
     try{
      if(selected.Width>0&&rail==null){rail=new SidebarGlow(host);rail.Recolor(colors);}
      if(rail!=null)rail.Show(bounds,selected,scale);
      last=selected;
     }catch{if(rail!=null)rail.Hide();}
    }
    if(box.Width==0){Hide();return;}
    try{
     var rect=new Win.Rect{L=bounds.L+box.L,T=bounds.T+box.T,R=bounds.L+box.R,B=bounds.T+box.B};
     Show(rect,scale);
    }catch(Exception){Hide();}
   });
  });
 }
 void Show(Win.Rect rect,double scale){
  if(surface==null){
   surface=new Window{Title="Muse Wallpaper Input Glow",WindowStyle=WindowStyle.None,
    AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,
    IsHitTestVisible=false,Focusable=false,ResizeMode=ResizeMode.NoResize,Width=1,Height=1};
   handle=new WindowInteropHelper(surface){Owner=host}.EnsureHandle();
   Win.SetWindowLong(handle,-20,Win.GetWindowLong(handle,-20)|Win.Flags);
  }
  if((Win.GetWindowLong(handle,-20)&Win.Flags)!=Win.Flags){Hide();return;}
  if(previous.Equals(rect)&&surface.IsVisible)return;
  int pad=(int)Math.Ceiling(9*scale);
  if(surface.Content==null||rect.Width!=previous.Width||rect.Height!=previous.Height)
   surface.Content=new Rim(pad,scale,colors);
  if(!surface.IsVisible)surface.Show();
  if(!Win.SetWindowPos(handle,IntPtr.Zero,rect.L-pad,rect.T-pad,rect.Width+2*pad,rect.Height+2*pad,0x54)){Hide();return;}
  previous=rect;
 }
 void Hide(){
  if(surface!=null){if(surface.IsVisible)surface.Hide();surface.Content=null;}
 }
 void HideBoth(){Hide();if(rail!=null)rail.Hide();last=new Win.Rect();}
 public void Dispose(){disposed=true;Listen(false);if(rail!=null)rail.Dispose();if(surface!=null)surface.Close();}

 // One luminous focus traces the rounded path. All strokes share the same
 // animated brush, leaving the text, icons and fill completely transparent.
 internal sealed class Rim : FrameworkElement {
  readonly double inset;
  readonly double radius;
  RadialGradientBrush light;
  GlowPalette palette;
  public void Recolor(GlowPalette p){palette=p;if(light!=null)p.Rim(light.GradientStops);}
  public Rim(int pad,double scale,GlowPalette p){palette=p;inset=pad/scale;radius=29;Unloaded+=(s,e)=>Stop();}
  protected override void OnRenderSizeChanged(SizeChangedInfo change){
   base.OnRenderSizeChanged(change);
   Stop();
   double width=ActualWidth-2*inset,height=ActualHeight-2*inset;
   if(width<40||height<10)return;
   var rect=new Rect(inset,inset,width,height);
   var path=new RectangleGeometry(rect,radius,radius).GetFlattenedPathGeometry();
   var p=new Point(inset+width*.16,inset);
   light=new RadialGradientBrush{MappingMode=BrushMappingMode.Absolute,Center=p,GradientOrigin=p,
    RadiusX=width*.42,RadiusY=Math.Max(85,height*1.3)};
   palette.Rim(light.GradientStops);
   if(SystemParameters.ClientAreaAnimation){
    var motion=new PointAnimationUsingPath{PathGeometry=path,Duration=TimeSpan.FromSeconds(6.8),RepeatBehavior=RepeatBehavior.Forever};
    Timeline.SetDesiredFrameRate(motion,40);
    light.BeginAnimation(RadialGradientBrush.CenterProperty,motion);
    light.BeginAnimation(RadialGradientBrush.GradientOriginProperty,motion);
   }
   InvalidateVisual();
  }
  void Stop(){
   if(light==null)return;
   light.BeginAnimation(RadialGradientBrush.CenterProperty,null);
   light.BeginAnimation(RadialGradientBrush.GradientOriginProperty,null);
   light=null;
  }
  protected override void OnRender(DrawingContext dc){
   if(light==null)return;
   var rect=new Rect(inset,inset,ActualWidth-2*inset,ActualHeight-2*inset);
   foreach(double size in new double[]{13,9,6,3.5,1.65}){
    dc.PushOpacity(size>10?.025:size>7?.04:size>5?.07:size>2?.14:1);
    dc.DrawRoundedRectangle(null,new Pen(light,size),rect,radius,radius);
    dc.Pop();
   }
  }
 }
}
}
