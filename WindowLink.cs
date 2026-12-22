using System;
using System.Text;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace MuseWall {
internal static class Win {
 [StructLayout(LayoutKind.Sequential)] public struct Rect {
  public int L,T,R,B;
  public int Width {get{return R-L;}}
  public int Height {get{return B-T;}}
 }
 public delegate bool Visit(IntPtr h, IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit call,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int n);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int key,out Rect bounds,int size);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int key,out int value,int size);
 [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,int rel);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll",SetLastError=true)] internal static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h,int key,byte alpha,int mode);
 [DllImport("user32.dll")] public static extern bool GetLayeredWindowAttributes(IntPtr h,out int key,out byte alpha,out int mode);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
 public static int Owner(IntPtr h){int pid; GetWindowThreadProcessId(h,out pid);return pid;}
 public static Rect Bounds(IntPtr h){
  Rect b;
  if(DwmGetWindowAttribute(h,9,out b,16)!=0||b.Width<1)GetWindowRect(h,out b);
  return b;
 }
 public static bool Visible(IntPtr h){
  int cloak;
  return IsWindowVisible(h)&&!IsIconic(h)&&(DwmGetWindowAttribute(h,14,out cloak,4)!=0||cloak==0);
 }
 public static IntPtr Muse(){
  IntPtr best=IntPtr.Zero;
  var ids=new HashSet<int>();
  foreach(var proc in Process.GetProcessesByName("Muse.Root")){
   using(proc)ids.Add(proc.Id);
  }
  if(ids.Count==0)return best;
  EnumWindows(delegate(IntPtr h,IntPtr data){
   if(!ids.Contains(Owner(h))||!Visible(h)||GetWindow(h,4)!=IntPtr.Zero)return true;
   var cls=new StringBuilder(96);GetClassName(h,cls,96);
   if(!cls.ToString().Equals("WinUIDesktopWin32WindowClass",StringComparison.Ordinal))return true;
   Rect b=Bounds(h);
   if(b.Width<440||b.Height<310||(GetWindowLong(h,-20)&128)!=0)return true;
   best=h;return false;
  },IntPtr.Zero);
  return best;
 }
 public const int Flags=0x80000|0x20|0x80|0x8000000; // layered, click-through, tool, no activation
 public static bool Prepare(IntPtr h,int strength){
  ShowWindow(h,0);
  int bits=(GetWindowLong(h,-20)&~(0x40000|8))|Flags;
  SetWindowLong(h,-20,bits);
  if((GetWindowLong(h,-20)&Flags)!=Flags)return false;
  SetWindowLong(h,-16,GetWindowLong(h,-16)&~0x00cf0000);
  return Opacity(h,strength);
 }
 public static bool Opacity(IntPtr h,int value){
  return SetLayeredWindowAttributes(h,0,(byte)Math.Round(Math.Min(100,Math.Max(1,value))*2.55),2);
 }
 public static bool Align(IntPtr host,IntPtr wall){
  if(!Visible(host)){if(IsWindowVisible(wall))ShowWindow(wall,0);return true;}
  return Below(host,wall,Bounds(host));
 }
 public static bool Below(IntPtr above,IntPtr layer,Rect b){
  if(b.Width<1||b.Height<1)return false;
  Rect r;GetWindowRect(layer,out r);
  if(GetWindow(above,2)==layer&&IsWindowVisible(layer)&&b.Equals(r))return true;
  return SetWindowPos(layer,above,b.L,b.T,b.Width,b.Height,0x10|0x40|0x200);
 }
}
internal class Player {
 string title,exe;
 readonly Underlay under=new Underlay();
 VideoStage video;
 Wall currentWall;
 WallOptions options=new WallOptions();
 bool fallbackToExternal;
 bool hasFill;
 int fillTries;
 DateTime fillAt;
 public int Color=-1;
 public bool Protect {set{under.Protect=value;}}
 public void Glass(GlassMap map,GlassOptions opts,System.Windows.Media.Color tint){
  if(video!=null)video.Glass(map,opts,tint);
 }
 public bool UsingVideoStage {get{return video!=null;}}
 public void ApplyOptions(WallOptions next){
  options=(next??new WallOptions()).Clone();
  options.Clamp();
  if(video!=null){
   video.ApplyOptions(options);
   under.SetDarken(0);
  }else if(Owned(handle)){
   Win.Opacity(handle,Math.Max(1,100-options.Transparency));
   under.SetDarken(options.Darken);
  }
 }
 public void Suspend(){
  under.Restore();
  if(video!=null){video.Pause();return;}
  if(handle!=IntPtr.Zero&&Win.IsWindowVisible(handle)&&Owned(handle))Win.ShowWindow(handle,0);
 }
 IntPtr handle;
 public bool Pending {get{return video==null&&title!=null&&handle==IntPtr.Zero;}}
 public bool Active {get{return video!=null||title!=null;}}
 DateTime start;
 public static string Arguments(string file,string name,int width,int height){
  if(file.Contains("\"")||name.Contains("\""))throw new ArgumentException();
  return "-control openWallpaper -file \""+file+"\" -playInWindow \""+name+"\" -width "+width+" -height "+height+" -borderless";
 }
 public static string FillArguments(string name){
  if(name.Contains("\""))throw new ArgumentException();
  return "-control applyProperties -location \""+name+"\" -properties RAW~({\"fill\":true})~END";
 }
 static void ApplyFill(string playerExe,string name){
  if(String.IsNullOrEmpty(playerExe)||String.IsNullOrEmpty(name))return;
  try{
   using(Process.Start(new ProcessStartInfo(playerExe,FillArguments(name)){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(playerExe)
   })){}
  }catch{}
 }
 void LaunchExternal(Wall wall,IntPtr host){
  exe=Library.FindPlayer();
  if(exe==null)throw new Exception("请先运行 Wallpaper Engine。");
  if(!File.Exists(wall.Project))throw new Exception("找不到项目，请刷新壁纸库。");
  string id="MuseWall-"+Guid.NewGuid().ToString("N");
  hasFill=wall.HasFill;fillTries=0;fillAt=DateTime.MaxValue;
  var b=Win.Bounds(host);
  using(Process.Start(new ProcessStartInfo(exe,Arguments(wall.Project,id,b.Width,b.Height)){
   UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)
  })){}
  Track(id,exe);
 }
 public void Launch(Wall wall,IntPtr host){
  if(Active)throw new InvalidOperationException("请等待播放器关闭。");
  currentWall=wall;
  if(wall.Kind=="video"&&!String.IsNullOrEmpty(wall.VideoFile)&&File.Exists(wall.VideoFile)&&!fallbackToExternal){
   try{
    video=new VideoStage(wall.VideoFile,options,Color>=0?Color:0);
    under.SetDarken(0);
    return;
   }catch{
    if(video!=null){video.Dispose();video=null;}
    fallbackToExternal=true;
   }
  }
  LaunchExternal(wall,host);
 }
 internal void Track(string id,string path){
  start=DateTime.UtcNow;title=id;exe=path;
 }
 bool Owned(IntPtr h){return Matches(h,title,exe);}
 static bool Matches(IntPtr h,string title,string exe){
  if(h==IntPtr.Zero||title==null||Win.FindWindow(null,title)!=h)return false;
  try{using(var p=Process.GetProcessById(Win.Owner(h)))return String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase);}
  catch{return false;}
 }
 public void Tick(IntPtr host,int strength){
  if(!Active)return;
  if(video!=null){
   if(video.IsFailed){
    under.Restore();
    video.Dispose();video=null;
    fallbackToExternal=true;
    if(currentWall!=null&&host!=IntPtr.Zero&&Library.FindPlayer()!=null){
     LaunchExternal(currentWall,host);
     return;
    }
    throw new Exception("内置视频解码失败，请运行 Wallpaper Engine 作为后备。");
   }
   if(host==IntPtr.Zero||!Win.Visible(host)){Suspend();return;}
   video.Resume();
   video.SetBackColor(Color>=0?Color:0);
   under.SetDarken(0);
   under.Sync(host,video.Handle,Color,strength);
   return;
  }
  if(Pending){
   var h=Win.FindWindow(null,title);
   if(!Owned(h)){
    if((DateTime.UtcNow-start).TotalSeconds>18)throw new Exception("壁纸窗口未就绪，请检查 Wallpaper Engine。");
    return;
   }
   handle=h;
   if(!Win.Prepare(h,Math.Max(1,100-options.Transparency)))throw new Exception("不能启用鼠标穿透，已停止。");
   if(hasFill){fillTries=0;fillAt=DateTime.UtcNow.AddMilliseconds(300);}
  }
  if(hasFill&&fillTries<2&&DateTime.UtcNow>=fillAt){
   fillTries++;
   ApplyFill(exe,title);
   fillAt=DateTime.UtcNow.AddMilliseconds(1500);
  }
  if(Win.FindWindow(null,title)!=handle)throw new Exception("壁纸窗口已关闭。");
  if(host==IntPtr.Zero||!Win.Visible(host)){Suspend();return;}
  under.SetDarken(options.Darken);
  under.Sync(host,handle,Color,strength);
 }
 public void Strength(int n){if(video!=null||Owned(handle))under.Strength(n);}
 public void Close(){
  under.Restore();
  if(video!=null){video.Dispose();video=null;}
  currentWall=null;fallbackToExternal=false;
  if(title==null)return;
  var h=Win.FindWindow(null,title);
  if(Owned(h)){Win.ShowWindow(h,0);Win.PostMessage(h,16,IntPtr.Zero,IntPtr.Zero);}
  else if(Pending){
   // A cancelled launch may finish after the user has already pressed Stop.
   string oldTitle=title,oldPlayer=exe;
   var deadline=start.AddSeconds(22);
   var cleanup=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{
    while(DateTime.UtcNow<deadline){
     var late=Win.FindWindow(null,oldTitle);
     if(Matches(late,oldTitle,oldPlayer)){
      Win.PostMessage(late,16,IntPtr.Zero,IntPtr.Zero);break;
     }
     System.Threading.Thread.Sleep(100);
    }
   }));
   cleanup.Start();
  }
  handle=IntPtr.Zero;title=null;hasFill=false;fillTries=0;fillAt=DateTime.MaxValue;
 }
}
}
