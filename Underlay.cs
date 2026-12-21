using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MuseWall {
internal sealed class Backing : Form {
 readonly IntPtr target;
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 public Backing(IntPtr h,int color){
  target=h;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;BackColor=ColorTranslator.FromWin32(color);
  AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams {
  get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){SetForegroundWindow(target);m.Result=(IntPtr)3;return;}
  if(m.Msg==0x20A||m.Msg==0x20E){Win.PostMessage(target,m.Msg,m.WParam,m.LParam);return;}
  base.WndProc(ref m);
 }
}
internal sealed class Scrim : Form {
 public Scrim(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;BackColor=Color.Black;
  AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams {
  get{var cp=base.CreateParams;cp.ExStyle|=Win.Flags;return cp;}
 }
}
internal sealed class Underlay {
 const int Layered=0x80000,ColorKey=1;
 IntPtr target;
 int pid,key,darken;
 bool changed,wasLayered;
 int oldKey,oldMode;
 byte oldAlpha;
 Backing backing;
 Scrim scrim;
 Ink ink;
 public bool Protect;
 public void SetDarken(int value){
  darken=Math.Max(0,Math.Min(100,value));
  if(scrim!=null){
   if(darken<=0){if(Win.IsWindowVisible(scrim.Handle))Win.ShowWindow(scrim.Handle,0);}
   else Win.Opacity(scrim.Handle,darken);
  }
 }
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flag);
 [DllImport("gdi32.dll")] static extern int GetPixel(IntPtr dc,int x,int y);
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
 [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h,IntPtr rect,IntPtr region,int flags);
 internal static int Dominant(IEnumerable<int> samples){
  var colors=samples.Where(c=>c>=0).ToArray();
  var main=colors.GroupBy(x=>x).OrderByDescending(group=>group.Count()).FirstOrDefault();
  if(main==null||main.Count()<12||main.Count()*3<colors.Length)return -1;
  int k=main.Key,r=k&255,g=k>>8&255,b=k>>16&255;
  // Avoid treating illustrations, videos or solid accent blocks as a theme.
  if(Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))>36)return -1;
  return k;
 }
 public static int Detect(IntPtr h){
  var b=Win.Bounds(h);
  if(b.Width>0&&b.Height>0&&b.Width<=8192&&b.Height<=8192){
   try{
    Win.Rect wr;
    if(Win.GetWindowRect(h,out wr)&&wr.Width>0&&wr.Height>0){
     using(var bmp=new Bitmap(wr.Width,wr.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
      bool ok;
      using(var g=Graphics.FromImage(bmp)){
       var mdc=g.GetHdc();
       try{ok=PrintWindow(h,mdc,2);}finally{g.ReleaseHdc(mdc);}
      }
      if(ok){
       int ox=b.L-wr.L,oy=b.T-wr.T;
       var pts=new List<int>();
       for(int i=0;i<9;i++)for(int j=0;j<7;j++){
        int px=ox+b.Width*(32+i*8)/100,py=oy+b.Height*(14+j*10)/100;
        if(px<0||py<0||px>=bmp.Width||py>=bmp.Height)continue;
        pts.Add(ColorTranslator.ToWin32(bmp.GetPixel(px,py)));
       }
       int res=Dominant(pts);
       if(res>=0)return res;
      }
     }
    }
   }catch{}
  }
  var dc=GetDC(IntPtr.Zero);
  if(dc==IntPtr.Zero)return -1;
  var colors=new List<int>();
  try{
   for(int i=0;i<9;i++)for(int j=0;j<7;j++){
    var p=new Point(b.L+b.Width*(32+i*8)/100,b.T+b.Height*(14+j*10)/100);
    if(GetAncestor(WindowFromPoint(p),2)!=h)continue;
    colors.Add(GetPixel(dc,p.X,p.Y));
   }
  }finally{ReleaseDC(IntPtr.Zero,dc);}
  return Dominant(colors);
 }
 public bool Attached(IntPtr h){return target!=IntPtr.Zero&&target==h&&Win.Owner(h)==pid&&changed;}
 public void Strength(int strength){
  if(!Attached(target))return;
  var alpha=(byte)Math.Round(255*(100-Math.Min(50,Math.Max(5,strength)))/100.0);
  if(!Win.SetLayeredWindowAttributes(target,0,alpha,2))throw new Exception("无法调整 Muse 壁纸强度。");
 }
 public void Sync(IntPtr h,IntPtr wall,int color,int strength=21){
  if(!Attached(h)){
   Restore();
   if(color<0)throw new InvalidOperationException("请先将 Muse 切到前台以识别主背景色。");
   wasLayered=(Win.GetWindowLong(h,-20)&Layered)!=0;
   if(wasLayered&&(!Win.GetLayeredWindowAttributes(h,out oldKey,out oldAlpha,out oldMode)||oldMode!=2||oldAlpha!=255))
    throw new InvalidOperationException("当前窗口已有非默认透明设置，未覆盖。");
   target=h;pid=Win.Owner(h);key=color;
   backing=new Backing(h,key);
   if(Protect)ink=new Ink(key);
  }
  try{
   var bounds=Win.Bounds(h);
   if(ink!=null){
    ink.Render(h,bounds);
    if(!ink.Suspended&&!Win.Below(h,ink.Handle,bounds))throw new Exception("无法定位文字保护层。");
   }
   IntPtr aboveWall=ink==null||ink.Suspended?h:ink.Handle;
   if(darken>0){
    if(scrim==null){scrim=new Scrim();var _=scrim.Handle;Win.Opacity(scrim.Handle,darken);}
    if(!Win.Below(aboveWall,scrim.Handle,bounds))throw new Exception("无法排列暗化遮罩层。");
    aboveWall=scrim.Handle;
   }else if(scrim!=null&&Win.IsWindowVisible(scrim.Handle)){
    Win.ShowWindow(scrim.Handle,0);
   }
   if(!Win.Below(aboveWall,wall,bounds)||!Win.Below(wall,backing.Handle,bounds))
    throw new Exception("无法排列壁纸底层。");
   if(!changed){
    backing.Update();
    int style=Win.GetWindowLong(h,-20);
    if(!wasLayered)Win.SetWindowLong(h,-20,style|Layered);
    changed=(Win.GetWindowLong(h,-20)&Layered)!=0;
    if(!changed)
     throw new Exception("Muse 窗口不支持系统底色透明。");
    Strength(strength);
    RedrawWindow(h,IntPtr.Zero,IntPtr.Zero,0x85);
   }
  }catch{Restore();throw;}
 }
 public void Restore(){
  if(changed&&Win.Owner(target)==pid){
   int style=Win.GetWindowLong(target,-20);
   if((style&Layered)!=0){
    if(wasLayered)Win.SetLayeredWindowAttributes(target,oldKey,oldAlpha,oldMode);
    else{
     Win.SetLayeredWindowAttributes(target,0,255,2);
     Win.SetWindowLong(target,-20,style&~Layered);
    }
    RedrawWindow(target,IntPtr.Zero,IntPtr.Zero,0x85);
   }
  }
  changed=false;target=IntPtr.Zero;
  if(ink!=null){ink.Dispose();ink=null;}
  if(scrim!=null){scrim.Dispose();scrim=null;}
  if(backing!=null){backing.Dispose();backing=null;}
 }
}
}

