using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;

namespace MuseWall {
internal sealed class DesktopDock : IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct Pt { public int X,Y; }
 const double DockDipW=96.0, DockDipH=148.0;
 readonly DispatcherTimer tick=new DispatcherTimer();
 Window dock;
 IntPtr dockHwnd=IntPtr.Zero;
 IntPtr host=IntPtr.Zero;
 Win.Rect lastPos;
 bool hasLastPos;
 bool isDown,dragging;
 Pt dragCursorStart;
 int dragWinStartX,dragWinStartY;
 double offR=14.0,offB=10.0;
 readonly Panel panel;
 readonly string posPath;
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Pt p);
 public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".muse-wallpaper");
 public static void Note(string line){
  try{
   Directory.CreateDirectory(Data);
   File.WriteAllText(Path.Combine(Data,"status.txt"),DateTime.Now.ToString("s")+" "+line);
  }catch{}
 }
 public DesktopDock(Panel p){
  panel=p;
  posPath=Path.Combine(Data,"dock_pos.txt");
  LoadPos();
  tick.Interval=TimeSpan.FromMilliseconds(180);
  tick.Tick+=(s,e)=>Update();
  tick.Start();
 }
 void LoadPos(){
  try{
   if(!File.Exists(posPath))return;
   var parts=File.ReadAllText(posPath).Trim().Split(',');
   if(parts.Length!=2)return;
   double r,b;
   if(double.TryParse(parts[0],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out r)&&
      double.TryParse(parts[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out b)){
    offR=Math.Max(0,r);offB=Math.Max(0,b);
   }
  }catch{}
 }
 void SavePos(){
  try{
   Directory.CreateDirectory(Data);
   File.WriteAllText(posPath,
    offR.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+","+
    offB.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture));
  }catch{}
 }
 static BitmapImage LoadChibi(){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("chibi.png")){
   if(stream==null)return null;
   var bmp=new BitmapImage();
   bmp.BeginInit();
   bmp.CacheOption=BitmapCacheOption.OnLoad;
   bmp.StreamSource=stream;
   bmp.EndInit();
   bmp.Freeze();
   return bmp;
  }
 }
 double ScaleOf(IntPtr h){
  try{uint dpi=GetDpiForWindow(h);if(dpi>0)return dpi/96.0;}catch{}
  return 1.0;
 }
 void Drop(){
  isDown=false;dragging=false;
  if(dock!=null){
   try{dock.Close();}catch{}
   dock=null;dockHwnd=IntPtr.Zero;
  }
  host=IntPtr.Zero;hasLastPos=false;
 }
 Window BuildDock(IntPtr owner){
  var win=new Window{
   Title="Muse Wallpaper Mascot",
   WindowStyle=WindowStyle.None,
   AllowsTransparency=true,
   Background=Brushes.Transparent,
   ResizeMode=ResizeMode.NoResize,
   ShowInTaskbar=false,
   ShowActivated=false,
   Topmost=false,
   Width=DockDipW,Height=DockDipH,
   UseLayoutRounding=true
  };
  var scaleTx=new ScaleTransform(1.0,1.0);
  var img=new Image{
   Source=LoadChibi(),
   Stretch=Stretch.Uniform,
   Cursor=Cursors.Hand,
   ToolTip="点击打开壁纸设置 · 按住可拖动位置",
   RenderTransformOrigin=new Point(0.5,0.5),
   RenderTransform=scaleTx,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=8,ShadowDepth=2,Opacity=0.34}
  };
  RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
  img.MouseEnter+=(s,e)=>{if(!dragging){scaleTx.ScaleX=1.04;scaleTx.ScaleY=1.04;}};
  img.MouseLeave+=(s,e)=>{if(!dragging){scaleTx.ScaleX=1.0;scaleTx.ScaleY=1.0;}};
  img.PreviewMouseLeftButtonDown+=(s,e)=>{
   Pt cur;
   if(!GetCursorPos(out cur))return;
   dragCursorStart=cur;
   dragWinStartX=hasLastPos?lastPos.L:0;
   dragWinStartY=hasLastPos?lastPos.T:0;
   isDown=true;dragging=false;
   img.CaptureMouse();
   e.Handled=true;
  };
  img.PreviewMouseMove+=(s,e)=>{
   if(!isDown||host==IntPtr.Zero||dockHwnd==IntPtr.Zero)return;
   Pt cur;
   if(!GetCursorPos(out cur))return;
   int dx=cur.X-dragCursorStart.X;
   int dy=cur.Y-dragCursorStart.Y;
   if(!dragging&&(dx*dx+dy*dy>=25)){
    dragging=true;
    img.Cursor=Cursors.SizeAll;
    scaleTx.ScaleX=1.05;scaleTx.ScaleY=1.05;
   }
   if(!dragging)return;
   Win.Rect b=Win.Bounds(host);
   double scale=ScaleOf(host);
   int width=(int)Math.Round(DockDipW*scale);
   int height=(int)Math.Round(DockDipH*scale);
   int x=Math.Max(b.L,Math.Min(b.R-width,dragWinStartX+dx));
   int y=Math.Max(b.T,Math.Min(b.B-height,dragWinStartY+dy));
   lastPos=new Win.Rect{L=x,T=y,R=x+width,B=y+height};
   hasLastPos=true;
   offR=Math.Max(0,(b.R-(x+width))/scale);
   offB=Math.Max(0,(b.B-(y+height))/scale);
   Win.SetWindowPos(dockHwnd,IntPtr.Zero,x,y,width,height,0x14|0x40);
   e.Handled=true;
  };
  img.PreviewMouseLeftButtonUp+=(s,e)=>{
   if(!isDown)return;
   bool wasDrag=dragging;
   isDown=false;dragging=false;
   img.ReleaseMouseCapture();
   img.Cursor=Cursors.Hand;
   scaleTx.ScaleX=img.IsMouseOver?1.04:1.0;
   scaleTx.ScaleY=img.IsMouseOver?1.04:1.0;
   e.Handled=true;
   if(wasDrag)SavePos();
   else Open();
  };
  img.LostMouseCapture+=(s,e)=>{
   if(!isDown&&!dragging)return;
   bool wasDrag=dragging;
   isDown=false;dragging=false;
   img.Cursor=Cursors.Hand;
   scaleTx.ScaleX=1.0;scaleTx.ScaleY=1.0;
   if(wasDrag)SavePos();
  };
  var container=new Border{Padding=new Thickness(8),Background=Brushes.Transparent,Child=img};
  win.Content=container;
  var helper=new WindowInteropHelper(win);
  helper.Owner=owner;
  win.SourceInitialized+=(s,e)=>{
   var h=helper.Handle;
   int ex=Win.GetWindowLong(h,-20);
   Win.SetWindowLong(h,-20,ex|0x08000080); // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
  };
  win.Show();
  dockHwnd=helper.Handle;
  return win;
 }
 void Update(){
  try{
   var h=Win.Muse();
   if(h==IntPtr.Zero){
    if(host!=IntPtr.Zero){
     if(!IsWindow(host))Drop();
     else if(dock!=null&&dock.IsVisible)dock.Hide();
    }
    return;
   }
   if(host!=h||dock==null||dockHwnd==IntPtr.Zero||!IsWindow(dockHwnd)){
    Drop();
    host=h;
    dock=BuildDock(h);
    Note("attached "+host+" "+dockHwnd);
   }
   if(dragging)return;
   if(!dock.IsVisible)dock.Show();
   Win.Rect b=Win.Bounds(h);
   double scale=ScaleOf(h);
   int width=(int)Math.Round(DockDipW*scale);
   int height=(int)Math.Round(DockDipH*scale);
   int x=Math.Max(b.L,Math.Min(b.R-width,b.R-(int)Math.Round(offR*scale)-width));
   int y=Math.Max(b.T,Math.Min(b.B-height,b.B-(int)Math.Round(offB*scale)-height));
   var next=new Win.Rect{L=x,T=y,R=x+width,B=y+height};
   if(!hasLastPos||!lastPos.Equals(next)){
    lastPos=next;hasLastPos=true;
    Win.SetWindowPos(dockHwnd,IntPtr.Zero,x,y,width,height,0x14|0x40); // SWP_NOACTIVATE | SWP_NOZORDER | SWP_SHOWWINDOW
   }
   panel.ResumeWhenReady();
  }catch(Exception e){Note("attach: "+e.GetType().Name+" "+e.Message);Drop();}
 }
 public void Open(){
  if(host!=IntPtr.Zero&&Win.Visible(host)){
   var handle=new WindowInteropHelper(panel.Window);
   handle.Owner=host;
   panel.Window.WindowStartupLocation=WindowStartupLocation.CenterOwner;
  }
  panel.Show();
 }
 public void Dispose(){tick.Stop();Drop();}
}
}
