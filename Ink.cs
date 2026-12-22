using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MuseWall {
 // Local in-memory per-pixel foreground compensation layer below the host window.
 // Automatically hides during scrolling/rapid changes to eliminate text ghosting,
 // then snaps back to crisp foreground text once the page settles.
 // No clipboard, file output, networking, or OCR.
 sealed class Ink : Form {
  [StructLayout(LayoutKind.Sequential)] struct Pt { public int x,y; }
  [StructLayout(LayoutKind.Sequential)] struct Sz { public int cx,cy; }
  [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend { public byte Op,Flags,Alpha,Format; }
  delegate IntPtr HookProc(int code,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
  [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
  [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr hdcDst,ref Pt pptDst,ref Sz psize,IntPtr hdcSrc,ref Pt pptSrc,int crKey,ref Blend pblend,int dwFlags);
  [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id,HookProc proc,IntPtr mod,uint tid);
  [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
  [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
  [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
  [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
  [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc,IntPtr hobj);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hobj);

  const int WH_MOUSE_LL=14,WM_MOUSEWHEEL=0x020A,WM_MOUSEHWHEEL=0x020E;
  const int SampleCols=16,SampleRows=12,SampleCount=SampleCols*SampleRows;
  static long lastWheelTicks;
  static IntPtr watchedHost;
  static HookProc wheelProc;
  static IntPtr wheelHook;
  static int hookUsers;
  static event Action<bool,int,int> settingsInput;
  internal static bool ListenSettings(IntPtr host,Action<bool,int,int> listener){
   AcquireWheelHook(host);
   if(wheelHook==IntPtr.Zero){ReleaseWheelHook();return false;}
   settingsInput+=listener;
   return true;
  }
  internal static void StopSettings(Action<bool,int,int> listener){
   settingsInput-=listener;
   ReleaseWheelHook();
  }

  static IntPtr OnMouseHook(int code,IntPtr wParam,IntPtr lParam){
   if(code>=0){
    int msg=wParam.ToInt32();
    bool wheel=msg==WM_MOUSEWHEEL||msg==WM_MOUSEHWHEEL;
    if((wheel||msg==0x0202 /* WM_LBUTTONUP */)&&GetForegroundWindow()==watchedHost){
     if(wheel)System.Threading.Interlocked.Exchange(ref lastWheelTicks,DateTime.UtcNow.Ticks);
     var notify=settingsInput;
     if(notify!=null){
      try{notify(wheel,Marshal.ReadInt32(lParam),Marshal.ReadInt32(lParam,4));}catch{}
     }
    }
   }
   return CallNextHookEx(wheelHook,code,wParam,lParam);
  }
  static void AcquireWheelHook(IntPtr host){
   watchedHost=host;
   hookUsers++;
   if(wheelHook==IntPtr.Zero){
    wheelProc=OnMouseHook;
    wheelHook=SetWindowsHookEx(WH_MOUSE_LL,wheelProc,GetModuleHandle(null),0);
   }
  }
  static void ReleaseWheelHook(){
   if(hookUsers>0)hookUsers--;
   if(hookUsers==0&&wheelHook!=IntPtr.Zero){
    try{UnhookWindowsHookEx(wheelHook);}catch{}
    wheelHook=IntPtr.Zero;wheelProc=null;watchedHost=IntPtr.Zero;
   }
  }

  readonly int br,bg,bb;
  readonly int[] prevSample=new int[SampleCount];
  readonly int[] curSample=new int[SampleCount];
  bool hasSample,hooked,suspended,lastBoundsOk;
  Win.Rect lastBounds;
  Bitmap capture,outBmp;
  byte[] srcBuf,dstBuf;
  DateTime next,settleUntil,lastUpload;
  public bool Suspended {get{return suspended;}}

  public Ink(int color){
   br=color&255;bg=(color>>8)&255;bb=(color>>16)&255;
   ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
   StartPosition=FormStartPosition.Manual;
  }
  protected override bool ShowWithoutActivation {get{return true;}}
  protected override CreateParams CreateParams{
   get{var cp=base.CreateParams;cp.ExStyle|=Win.Flags;return cp;}
  }
  protected override void OnPaintBackground(PaintEventArgs e){}
  protected override void OnPaint(PaintEventArgs e){}
  void HideLayer(){
   suspended=true;
   if(Visible)Win.ShowWindow(Handle,0);
  }
  int SampleDiff(int ox,int oy,int cw,int ch,int ow,int oh){
   int stride=cw*4,idx=0,changed=0;
   for(int ry=0;ry<SampleRows;ry++){
    int sy=oy+oh*(12+ry*76/(SampleRows-1))/100;
    for(int rx=0;rx<SampleCols;rx++){
     int sx=ox+ow*(22+rx*73/(SampleCols-1))/100;
     int val=0;
     if(sx>=0&&sy>=0&&sx<cw&&sy<ch){
      int si=sy*stride+sx*4;
      val=srcBuf[si]|(srcBuf[si+1]<<8)|(srcBuf[si+2]<<16);
     }
     curSample[idx]=val;
     if(hasSample){
      int prev=prevSample[idx];
      int d0=(val&255)-(prev&255);if(d0<0)d0=-d0;
      int d1=((val>>8)&255)-((prev>>8)&255);if(d1<0)d1=-d1;
      int d2=((val>>16)&255)-((prev>>16)&255);if(d2<0)d2=-d2;
      if(d0>12||d1>12||d2>12)changed++;
     }
     idx++;
    }
   }
   return changed;
  }
  void CommitSample(){
   Array.Copy(curSample,prevSample,SampleCount);
   hasSample=true;
  }
  public void Render(IntPtr target,Win.Rect bounds){
   if(!hooked){AcquireWheelHook(target);hooked=true;}
   else watchedHost=target;

   var now=DateTime.UtcNow;
   long wheelTicks=System.Threading.Interlocked.Read(ref lastWheelTicks);
   if(wheelTicks>0&&(now.Ticks-wheelTicks)<TimeSpan.TicksPerMillisecond*140){
    settleUntil=now.AddMilliseconds(130);
    HideLayer();
    return;
   }
   if(now<settleUntil){
    HideLayer();
    return;
   }

   Win.Rect r;
   if(!Win.GetWindowRect(target,out r)||r.Width<=0||r.Height<=0||r.Width>8192||r.Height>8192||IsHungAppWindow(target))
    throw new Exception("主窗口暂时无法绘制，请重新应用。");
   if(bounds.Width<=0||bounds.Height<=0)return;

   bool resized=false;
   if(capture==null||capture.Width!=r.Width||capture.Height!=r.Height){
    if(capture!=null)capture.Dispose();
    capture=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb);
    srcBuf=new byte[r.Width*r.Height*4];
    hasSample=false;resized=true;
   }
   if(outBmp==null||outBmp.Width!=bounds.Width||outBmp.Height!=bounds.Height){
    if(outBmp!=null)outBmp.Dispose();
    outBmp=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
    dstBuf=new byte[bounds.Width*bounds.Height*4];
    hasSample=false;resized=true;
   }
   bool moved=!lastBoundsOk||!lastBounds.Equals(bounds);
   if(!resized&&!moved&&!suspended&&now<next)return;

   using(var g=Graphics.FromImage(capture)){
    var dc=g.GetHdc();
    try{if(!PrintWindow(target,dc,2))throw new Exception("无法创建文字保护层。");}
    finally{g.ReleaseHdc(dc);}
   }

   int ox=bounds.L-r.L,oy=bounds.T-r.T;
   int cw=capture.Width,ch=capture.Height,ow=outBmp.Width,oh=outBmp.Height;
   var sData=capture.LockBits(new Rectangle(0,0,cw,ch),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
   try{Marshal.Copy(sData.Scan0,srcBuf,0,srcBuf.Length);}finally{capture.UnlockBits(sData);}

   int changed=SampleDiff(ox,oy,cw,ch,ow,oh);
   bool wasSuspended=suspended;
   bool wasSampled=hasSample;
   CommitSample();

   // If a big chunk of the chat area changed at once (scrollbar drag, PageDown, switch chat),
   // hide the compensation layer until the page settles so text never double-renders.
   if(wasSampled&&!resized&&changed>=14){
    settleUntil=now.AddMilliseconds(130);
    HideLayer();
    next=now.AddMilliseconds(35);
    return;
   }
   // Nothing changed in coarse grid: skip alpha pass briefly, refreshing at least every 250ms
   // so small edits (single character, cursor, hover) still stay crisp.
   if(wasSampled&&!resized&&!moved&&!wasSuspended&&changed==0&&(now-lastUpload).TotalMilliseconds<250){
    next=now.AddMilliseconds(60);
    return;
   }

   // Smooth per-pixel foreground alpha:
   // - Background & subtle sidebar tint (channel distance <= 10) -> alpha 0 (wallpaper shines through).
   // - Text, icons & accents (channel distance >= 36) -> alpha 255 (100% original crispness).
   const int lo=10,hi=36,span=hi-lo;
   int srcStride=cw*4,dstStride=ow*4;
   for(int y=0;y<oh;y++){
    int sy=y+oy;
    int dRow=y*dstStride;
    if(sy<0||sy>=ch){
     Array.Clear(dstBuf,dRow,dstStride);
     continue;
    }
    int sRow=sy*srcStride;
    for(int x=0;x<ow;x++){
     int sx=x+ox;
     int di=dRow+x*4;
     if(sx<0||sx>=cw){
      dstBuf[di]=0;dstBuf[di+1]=0;dstBuf[di+2]=0;dstBuf[di+3]=0;
      continue;
     }
     int si=sRow+sx*4;
     int b=srcBuf[si],g0=srcBuf[si+1],r0=srcBuf[si+2];
     int dr=r0-br;if(dr<0)dr=-dr;
     int dg=g0-bg;if(dg<0)dg=-dg;
     int db=b-bb;if(db<0)db=-db;
     int d=dr>dg?dr:dg;if(db>d)d=db;
     if(d<=lo){
      dstBuf[di]=0;dstBuf[di+1]=0;dstBuf[di+2]=0;dstBuf[di+3]=0;
     }else if(d>=hi){
      dstBuf[di]=(byte)b;dstBuf[di+1]=(byte)g0;dstBuf[di+2]=(byte)r0;dstBuf[di+3]=255;
     }else{
      int a=(d-lo)*255/span;
      dstBuf[di]=(byte)(b*a/255);
      dstBuf[di+1]=(byte)(g0*a/255);
      dstBuf[di+2]=(byte)(r0*a/255);
      dstBuf[di+3]=(byte)a;
     }
    }
   }

   var dData=outBmp.LockBits(new Rectangle(0,0,ow,oh),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
   try{Marshal.Copy(dstBuf,0,dData.Scan0,dstBuf.Length);}finally{outBmp.UnlockBits(dData);}

   IntPtr screenDc=GetDC(IntPtr.Zero);
   IntPtr memDc=CreateCompatibleDC(screenDc);
   IntPtr hBmp=IntPtr.Zero,oldBmp=IntPtr.Zero;
   try{
    hBmp=outBmp.GetHbitmap(Color.FromArgb(0));
    oldBmp=SelectObject(memDc,hBmp);
    var dst=new Pt{x=bounds.L,y=bounds.T};
    var size=new Sz{cx=ow,cy=oh};
    var src=new Pt{x=0,y=0};
    var blend=new Blend{Op=0,Flags=0,Alpha=255,Format=1};
    UpdateLayeredWindow(Handle,screenDc,ref dst,ref size,memDc,ref src,0,ref blend,2);
   }finally{
    if(oldBmp!=IntPtr.Zero)SelectObject(memDc,oldBmp);
    if(hBmp!=IntPtr.Zero)DeleteObject(hBmp);
    DeleteDC(memDc);
    ReleaseDC(IntPtr.Zero,screenDc);
   }
   suspended=false;
   lastBounds=bounds;lastBoundsOk=true;lastUpload=now;
   if(!Visible)Win.ShowWindow(Handle,8);
   next=now.AddMilliseconds(50);
  }
  protected override void Dispose(bool disposing){
   if(hooked){ReleaseWheelHook();hooked=false;}
   if(disposing){
    if(capture!=null){capture.Dispose();capture=null;}
    if(outBmp!=null){outBmp.Dispose();outBmp=null;}
   }
   base.Dispose(disposing);
  }
 }
}
