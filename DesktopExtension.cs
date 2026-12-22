using System;
using System.IO;
using System.Globalization;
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
 // The original 96 x 148 dock fits a 192 x 320 image inside 8 DIP of padding.
 const int MinHeight=48, DefaultHeight=132, MaxHeight=192, Padding=8;
 int avatarHeight=DefaultHeight;
 bool animate=true;
 double DockDipW {get{return Math.Ceiling(avatarHeight*0.6)+2*Padding;}}
 double DockDipH {get{return avatarHeight+2*Padding;}}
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
 readonly string quotePath=Path.Combine(Data,"quotes.txt");
 readonly Quotes quotes;
 readonly QuoteClock clock=new QuoteClock();
 readonly System.Diagnostics.Stopwatch elapsed=System.Diagnostics.Stopwatch.StartNew();
 QuoteBubble bubble;
 InputGlow glow;
 readonly string glowPath=Path.Combine(Data,"input-glow.off");
 readonly string sidePath=Path.Combine(Data,"sidebar-glow.off");
 bool glowEnabled,sideEnabled;
 void Recolor(){if(glow!=null&&panel!=null)glow.Recolor(panel.ColorsChoice);}
 void StopGlow(){if(glow!=null){glow.Dispose();glow=null;}}
 bool editing,sayNow;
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
  if(panel!=null)panel.ColorsChanged+=Recolor;
  glowEnabled=!File.Exists(glowPath);
  sideEnabled=!File.Exists(sidePath);
  quotes=Quotes.Load(quotePath);
  posPath=Path.Combine(Data,"dock_pos.txt");
  LoadPos();
  tick.Interval=TimeSpan.FromMilliseconds(180);
  tick.Tick+=(s,e)=>{
   Update();
   int interval=glow!=null&&glow.FastSettings&&panel!=null&&panel.WantsGlass?85:180;
   if(tick.Interval.TotalMilliseconds!=interval)tick.Interval=TimeSpan.FromMilliseconds(interval);
  };
  tick.Start();
 }
 void LoadPos(){
  try{
   if(!File.Exists(posPath))return;
   var parts=File.ReadAllText(posPath).Trim().Split(',');
   if(parts.Length<2)return;
   animate=parts.Length<4||parts[3]!="0";
   int size;
   if(parts.Length>=3&&int.TryParse(parts[2],out size)&&size>=MinHeight&&size<=MaxHeight)avatarHeight=size;
   double r,b;
   if(double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out r)&&
      double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out b)&&
      r>=0&&b>=0&&!double.IsInfinity(r)&&!double.IsInfinity(b)){
    offR=Math.Max(0,r);offB=Math.Max(0,b);
   }
  }catch{}
 }
 void SavePos(){
  try{
   Directory.CreateDirectory(Data);
   File.WriteAllText(posPath,string.Format(CultureInfo.InvariantCulture,"{0:0.###},{1:0.###},{2},{3}",offR,offB,avatarHeight,animate?1:0));
  }catch(Exception e){Note("save dock: "+e.Message);}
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
 void ResizeAvatar(int value,Point? pointer){
  int next=Math.Max(MinHeight,Math.Min(MaxHeight,value));
  if(isDown||next==avatarHeight||host==IntPtr.Zero)return;
  // Keep the same part of the drawing under the pointer during repeated wheel steps.
  if(pointer.HasValue){
   double ratio=(double)next/avatarHeight-1;
   offR=Math.Max(0,offR-(DockDipW-Padding-pointer.Value.X)*ratio);
   offB=Math.Max(0,offB-(DockDipH-Padding-pointer.Value.Y)*ratio);
  }
  avatarHeight=next;
  Place(false,0,0);
  SavePos();
 }
 void PauseQuotes(){
  clock.Pause();
  sayNow=false;
  if(bubble!=null)bubble.Hide();
 }
 void UpdateQuotes(){
  var container=(Border)dock.Content;
  if(!hasLastPos||editing||isDown){
   PauseQuotes();return;
  }
  if(container.ContextMenu.IsOpen)return;
  bool idle=!container.IsMouseOver&&(panel==null||!panel.Window.IsVisible);
  bool speak=clock.Tick(elapsed.Elapsed.TotalSeconds,quotes,idle,sayNow);
  sayNow=false;
  try{
   if(speak){
    if(bubble==null)bubble=new QuoteBubble(dockHwnd);
    bubble.Show(quotes.Next());
   }
   if(bubble==null)return;
   if(clock.Showing)bubble.Place(Win.Bounds(host),lastPos,ScaleOf(host));
   else bubble.Hide();
  }catch(Exception ex){Note("quote: "+ex.Message);PauseQuotes();}
 }
 void QuoteMenu(ContextMenu menu){
  var next=new MenuItem{Header="换一句语录"};
  var auto=new MenuItem{Header="自动语录",IsCheckable=true,IsChecked=quotes.Enabled};
  var settings=new MenuItem{Header="语录设置…"};
  next.Click+=(s,e)=>{sayNow=true;};
  auto.Click+=(s,e)=>{
   quotes.Enabled=auto.IsChecked;
   try{quotes.Save(quotePath);}
   catch(Exception){
    quotes.Enabled=!auto.IsChecked;
    auto.IsChecked=quotes.Enabled;
    MessageBox.Show("无法保存语录开关，请检查配置目录的写入权限。","Muse 壁纸伴侣");
    return;
   }
   if(quotes.Enabled)sayNow=true;
   else PauseQuotes();
  };
  settings.Click+=(s,e)=>{
   editing=true;
   try{
    var dialog=quotes.Editor(quotePath);
    new WindowInteropHelper(dialog){Owner=host};
    if(dialog.ShowDialog()==true){
     auto.IsChecked=quotes.Enabled;
     sayNow=quotes.Enabled;
    }
   }finally{editing=false;}
  };
  menu.Items.Add(next);menu.Items.Add(auto);menu.Items.Add(settings);
 }
 void EnableControls(Border container,Mascot img){
  int remainder=0;
  container.PreviewMouseWheel+=(s,e)=>{
   e.Handled=true;
   if(isDown)return;
   PauseQuotes();
   remainder+=e.Delta;
   int steps=remainder/120;
   remainder%=120;
   if(steps!=0)ResizeAvatar(avatarHeight+steps*8,e.GetPosition(container));
  };
  var menu=new ContextMenu();
  foreach(int preset in new[]{MinHeight,64,80,104,128,DefaultHeight,160,MaxHeight}){
   int size=preset;
   var item=new MenuItem{Header=size+" px"+(size==DefaultHeight?"（默认）":""),Tag=size};
   item.Click+=(s,e)=>{remainder=0;ResizeAvatar(size,null);};
   menu.Items.Add(item);
  }
  var idle=new MenuItem{Header="待机动画",IsCheckable=true,IsChecked=animate};
  menu.Items.Add(new Separator());
  QuoteMenu(menu);
  menu.Items.Add(idle);
  var rim=new MenuItem{Header="输入框流光",IsCheckable=true,IsChecked=glowEnabled};
  rim.Click+=(s,e)=>{
   try{
    Directory.CreateDirectory(Data);
    if(rim.IsChecked)File.Delete(glowPath);else File.WriteAllText(glowPath,"off");
    glowEnabled=rim.IsChecked;
    StopGlow();
   }catch{rim.IsChecked=glowEnabled;MessageBox.Show("无法保存输入框流光设置。","Muse 壁纸伴侣");}
  };
  menu.Items.Add(rim);
  var side=new MenuItem{Header="对话选中动效",IsCheckable=true,IsChecked=sideEnabled};
  side.Click+=(s,e)=>{
   try{
    Directory.CreateDirectory(Data);
    if(side.IsChecked)File.Delete(sidePath);else File.WriteAllText(sidePath,"off");
    sideEnabled=side.IsChecked;
    StopGlow();
   }catch{side.IsChecked=sideEnabled;MessageBox.Show("无法保存对话动效设置。","Muse 壁纸伴侣");}
  };
  menu.Items.Add(side);
  container.ContextMenu=menu;
  Action update=()=>img.Run(animate&&container.IsLoaded&&container.IsVisible&&
   !container.IsMouseOver&&!container.IsMouseCaptureWithin&&!menu.IsOpen);
  idle.Click+=(s,e)=>{animate=idle.IsChecked;update();SavePos();};
  container.Loaded+=(s,e)=>update();
  container.Unloaded+=(s,e)=>img.Run(false);
  container.IsVisibleChanged+=(s,e)=>update();
  container.MouseEnter+=(s,e)=>update();
  container.MouseLeave+=(s,e)=>update();
  container.IsMouseCaptureWithinChanged+=(s,e)=>update();
  menu.Opened+=(s,e)=>{
   PauseQuotes();
   img.Run(false);
   foreach(var entry in menu.Items){
    var item=entry as MenuItem;
    if(item!=null&&item.Tag is int)item.IsChecked=(int)item.Tag==avatarHeight;
   }
  };
  menu.Closed+=(s,e)=>update();
 }
 void Place(bool moving,int left,int top){
  var b=Win.Bounds(host);
  double scale=ScaleOf(host);
  int width=Math.Min(b.Width,(int)Math.Round(DockDipW*scale));
  int height=Math.Min(b.Height,(int)Math.Round(DockDipH*scale));
  if(width<=0||height<=0)return;
  int x=Math.Max(b.L,Math.Min(b.R-width,moving?left:b.R-width-(int)Math.Round(offR*scale)));
  int y=Math.Max(b.T,Math.Min(b.B-height,moving?top:b.B-height-(int)Math.Round(offB*scale)));
  if(moving){
   offR=(b.R-x-width)/scale;
   offB=(b.B-y-height)/scale;
  }
  var next=new Win.Rect{L=x,T=y,R=x+width,B=y+height};
  if((!hasLastPos||!lastPos.Equals(next))&&Win.SetWindowPos(dockHwnd,IntPtr.Zero,x,y,width,height,0x54)){
   lastPos=next;hasLastPos=true;
  }
 }
 void Drop(){
  StopGlow();
  PauseQuotes();
  if(bubble!=null){bubble.Dispose();bubble=null;}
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
  var img=new Mascot(LoadChibi()){
   Cursor=Cursors.Hand,
   ToolTip="移到头顶摸摸头 · 单击壁纸设置 · 拖动移动 · 滚轮缩放 · 右键更多",
   RenderTransformOrigin=new Point(0.5,0.5),
   RenderTransform=scaleTx,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=8,ShadowDepth=2,Opacity=0.34}
  };
  RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
  img.MouseEnter+=(s,e)=>{if(!dragging){scaleTx.ScaleX=1.04;scaleTx.ScaleY=1.04;}};
  img.MouseLeave+=(s,e)=>{if(!dragging){scaleTx.ScaleX=1.0;scaleTx.ScaleY=1.0;}};
  img.PreviewMouseLeftButtonDown+=(s,e)=>{
   PauseQuotes();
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
   Place(true,dragWinStartX+dx,dragWinStartY+dy);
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
  var container=new Border{Padding=new Thickness(Padding),Background=Brushes.Transparent,Child=img};
  EnableControls(container,img);
  img.EnableHeadPat(container);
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
    StopGlow();
    if(panel!=null)panel.ClearGlass();
    PauseQuotes();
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
   if(glowEnabled||sideEnabled||(panel!=null&&panel.WantsGlass)){
    if(glow==null){glow=new InputGlow(host,glowEnabled,sideEnabled);Recolor();}
    glow.Update(ScaleOf(host),panel);
   }else StopGlow();
   if(dragging)return;
   if(!dock.IsVisible)dock.Show();
   Place(false,0,0);
   UpdateQuotes();
   panel.ResumeWhenReady();
  }catch(Exception e){Note("attach: "+e.GetType().Name+" "+e.Message);Drop();}
 }
 public void Open(){
  PauseQuotes();
  if(host!=IntPtr.Zero&&Win.Visible(host)){
   var handle=new WindowInteropHelper(panel.Window);
   handle.Owner=host;
   panel.Window.WindowStartupLocation=WindowStartupLocation.CenterOwner;
  }
  panel.Show();
 }
 public void Dispose(){if(panel!=null)panel.ColorsChanged-=Recolor;tick.Stop();Drop();}
}
}
