using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
[assembly: System.Reflection.AssemblyVersion("1.4.1.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.4.1")]
namespace MuseWall {
class MainClass {
 static void Assert(bool pass,string name){
  if(!pass)throw new Exception(name);
  File.AppendAllText("checks.txt","PASS "+name+"\n");
 }
 static void FlushTest(){
  for(int i=0;i<7;i++){Forms.Application.DoEvents();Thread.Sleep(20);}
 }
 static System.Drawing.Color[] Pixels(IntPtr h){
  var b=Win.Bounds(h);
  using(var bmp=new System.Drawing.Bitmap(180,90)){
   using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(b.L,b.T,0,0,bmp.Size);
   var points=new System.Drawing.Color[180*90];
   for(int y=0;y<90;y++)for(int x=0;x<180;x++)points[180*y+x]=bmp.GetPixel(x,y);
   return points;
  }
 }
 static void PixelTest(){
  var layer=new Underlay{Protect=true};
  using(var a=new Forms.Form())using(var b=new Forms.Form()){
   try{
    var area=Forms.Screen.PrimaryScreen.WorkingArea;
    foreach(var form in new[]{a,b}){
     form.FormBorderStyle=Forms.FormBorderStyle.None;form.StartPosition=Forms.FormStartPosition.Manual;
     form.ShowInTaskbar=false;form.SetBounds(area.Left+area.Width/2,area.Top+area.Height/2,200,110);
    }
    a.BackColor=System.Drawing.Color.FromArgb(248,247,244);b.BackColor=System.Drawing.Color.FromArgb(60,108,170);
    a.Paint+=(s,e)=>{using(var font=new System.Drawing.Font("Arial",22,System.Drawing.FontStyle.Bold))e.Graphics.DrawString("Muse",font,System.Drawing.Brushes.Black,8,10);};
    var h=a.Handle;var w=b.Handle;
    Win.ShowWindow(h,4);Win.SetWindowPos(h,(IntPtr)(-1),0,0,0,0,0x13);
    a.Update();FlushTest();
    int color=Underlay.Detect(h);
    Assert(color==System.Drawing.ColorTranslator.ToWin32(a.BackColor),"detected fixture background "+color.ToString("X"));
    var before=Pixels(h);
    Assert(Win.Prepare(w,100),"test backing surface");
    layer.Sync(h,w,color,32);b.Update();a.Update();FlushTest();
    var after=Pixels(h);
    int textCount=0,unchanged=0,changed=0;
    for(int i=0;i<before.Length;i++){
     if(before[i].R<110){textCount++;if(before[i]==after[i])unchanged++;}
     if(before[i].R==248&&after[i].R<220&&after[i].B>after[i].R)changed++;
    }
    Assert(textCount>100&&textCount==unchanged,"foreground glyph pixels unchanged: "+unchanged+" / "+textCount);
    Assert(changed>9000,"background pixels blended: "+changed);
    layer.Restore();Win.ShowWindow(w,0);FlushTest();
    var restored=Pixels(h);
    Assert(System.Linq.Enumerable.SequenceEqual(before,restored),"pixel-perfect fixture restoration");
   }finally{layer.Restore();}
  }
 }
 static void ComposerTest(){
  foreach(double scale in new[]{1.0,1.25,1.5}){
   int r=(int)Math.Round(29*scale);
   foreach(int height in new[]{2*r,4*r}){
    using(var bitmap=new System.Drawing.Bitmap(36*r,9*r)){
     int l=6*r,b=8*r,t=b-height;
     using(var g=System.Drawing.Graphics.FromImage(bitmap)){
      bool dark=height==2*r;
      g.Clear(dark?System.Drawing.Color.FromArgb(24,24,24):System.Drawing.Color.White);
      var fill=dark?System.Drawing.Brushes.DarkSlateGray:System.Drawing.Brushes.WhiteSmoke;
      g.FillRectangle(fill,l,t,28*r,height);
      Assert(Composer.Find(bitmap,scale).Width==0,"ignore square panel "+r+" "+height);
      g.Clear(dark?System.Drawing.Color.FromArgb(24,24,24):System.Drawing.Color.White);
      g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      g.FillRectangle(fill,l+r,t,26*r,height);
      if(height>2*r)g.FillRectangle(fill,l,t+r,28*r,height-2*r);
      foreach(int x in new[]{l,l+26*r})foreach(int y in new[]{t,b-2*r})g.FillEllipse(fill,x,y,2*r,2*r);
      g.FillRectangle(System.Drawing.Brushes.Black,l+3*r,t+r,12*r,5);
     }
     var box=Composer.Find(bitmap,scale);
     Assert(Math.Abs(box.L-l)<=2&&Math.Abs(box.T-t)<=2&&Math.Abs(box.B-b)<=2&&Math.Abs(box.R-l-28*r)<=2,"composer bounds "+r+" "+height);
    }
   }
  }
 }
 static void QuoteTest(){
  var q=new Quotes();
  var clock=new QuoteClock();
  Assert(q.Enabled&&q.Seconds==300&&!clock.Tick(0,q,true,false)&&clock.Tick(5,q,true,false),"quote greeting after five idle seconds");
  Assert(!clock.Tick(10,q,true,false)&&!clock.Showing,"quote expires after five seconds");
  q.Seconds=10;
  clock.Pause();
  Assert(!clock.Tick(20,q,true,false)&&!clock.Tick(25,q,true,false)&&clock.Tick(30,q,true,false),"automatic quote interval");
  Assert(!clock.Tick(35,q,false,false)&&!clock.Tick(40,q,true,false)&&!clock.Tick(80,q,true,false)&&!clock.Showing,"no catch-up after interaction or sleep");
  q.Enabled=false;
  Assert(!clock.Tick(85,q,true,false)&&!clock.Tick(90,q,true,false)&&clock.Tick(90,q,false,true),"manual quote when disabled");
  var round=new System.Collections.Generic.HashSet<string>();
  string last=null;
  for(int i=0;i<q.Lines.Length;i++){last=q.Next();round.Add(last);}
  Assert(round.Count==q.Lines.Length&&last!=q.Next(),"quote shuffle and round boundary");
  Assert(Quotes.Interval("1.5",1)==90&&Quotes.Interval("24",2)==86400,"custom quote units");
  int rejected=0;
  foreach(string value in new[]{"9","86401","NaN",""}){
   try{Quotes.Interval(value,0);}catch(FormatException){rejected++;}
  }
  Assert(rejected==4,"invalid quote intervals rejected");
  var path=Path.Combine(Path.GetTempPath(),"MuseQuotes-"+Guid.NewGuid().ToString("N"));
  try{
   q.Save(path);
   q.Lines=Quotes.Parse("  你好！\r\n\n你好！\n明天见。");
   q.Save(path);
   var saved=Quotes.Load(path);
   Assert(!saved.Enabled&&saved.Seconds==10&&saved.Lines.Length==2&&saved.Lines[1]=="明天见。","quote preferences and custom lines roundtrip");
   var editor=saved.Editor(path);
   Assert(editor.FindName("Save")!=null,"quote editor resource");
   editor.Close();
  }finally{File.Delete(path);}
 }
 static void Exercise(Panel panel){
  File.WriteAllText("checks.txt","");
  foreach(double dpi in new[]{1.0,1.25,1.5}){
   using(var bmp=new System.Drawing.Bitmap(720,540)){
    int x=(int)(98*dpi),y=(int)(100*dpi),width=(int)(215*dpi),height=(int)Math.Round(36*dpi);
    using(var g=System.Drawing.Graphics.FromImage(bmp)){
     g.Clear(System.Drawing.Color.FromArgb(24,24,24));
     foreach(int level in new[]{31,38}){
      using(var fill=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(level,level,level))){
       int r=(int)(12*dpi);
       g.FillRectangle(fill,x+r,y,width-2*r,height);
       g.FillRectangle(fill,x,y+r,width,height-2*r);
       foreach(int left in new[]{x,x+width-2*r})foreach(int top in new[]{y,y+height-2*r})
        g.FillEllipse(fill,left,top,r*2,r*2);
      }
      var row=SidebarGlow.Find(bmp,dpi,new Win.Rect());
      Assert(level==31?row.Width==0:Math.Abs(row.L-x)<2&&row.T==y&&Math.Abs(row.Width-width)<3,"sidebar contrast "+level+" scale "+dpi);
     }
    }
   }
  }
  ComposerTest();
  QuoteTest();
  var page=(System.Windows.Controls.Grid)panel.Window.Content;panel.Window.Content=null;page.Resources=panel.Window.Resources;page.Measure(new Size(910,710));page.Arrange(new Rect(0,0,910,710));page.UpdateLayout();
  var image=new RenderTargetBitmap(910,710,96,96,PixelFormats.Pbgra32);
  image.Render(page);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
  using(var file=File.Create("panel-test.png"))encoder.Save(file);
  panel.Window.Content=page;
  panel.ShowTuneForTest();
  page=(System.Windows.Controls.Grid)panel.Window.Content;panel.Window.Content=null;page.Measure(new Size(910,710));page.Arrange(new Rect(0,0,910,710));page.UpdateLayout();
  var tuneImg=new RenderTargetBitmap(910,710,96,96,PixelFormats.Pbgra32);
  tuneImg.Render(page);panel.Window.Content=page;
  var tuneEnc=new PngBitmapEncoder();tuneEnc.Frames.Add(BitmapFrame.Create(tuneImg));
  using(var file=File.Create("panel-tune-test.png"))tuneEnc.Save(file);
  panel.TestGlass();
  panel.TestColors();
  page=(System.Windows.Controls.Grid)panel.Window.Content;
  panel.Window.Content=null;
  foreach(int width in new[]{910,724}){
   page.Measure(new Size(width,710));page.Arrange(new Rect(0,0,width,710));page.UpdateLayout();
   var sample=new RenderTargetBitmap(width,710,96,96,PixelFormats.Pbgra32);
   sample.Render(page);
   var colorEnc=new PngBitmapEncoder();colorEnc.Frames.Add(BitmapFrame.Create(sample));
   using(var file=File.Create("panel-colors-"+width+".png"))colorEnc.Save(file);
  }
  panel.Window.Content=page;
  panel.ShowTuneForTest();
  panel.Test();
  var wo=new WallOptions{Blur=12,Brightness=130,Contrast=160,Saturation=150,Fit="contain",FlipX=true,PosX=25,PosY=75,Zoom=140,Transparency=20,Darken=35,Speed=1.5};
  var parsed=WallOptions.Parse(wo.Serialize());
  Assert(parsed.Blur==12&&parsed.Brightness==130&&parsed.Contrast==160&&parsed.Saturation==150&&parsed.Fit=="contain"&&parsed.FlipX&&parsed.PosX==25&&parsed.PosY==75&&parsed.Zoom==140&&parsed.Transparency==20&&parsed.Darken==35&&Math.Abs(parsed.Speed-1.5)<0.001,"options serialize roundtrip");
  Assert(ColorFilterEffect.Available,"hlsl color shader compiled");
  double bw,bh,sx,sy,tx,ty;
  VideoStage.ComputeLayout(1000,500,1920,1080,1.0,new WallOptions{Fit="cover",FlipX=true,Zoom=150,PosX=0,PosY=100},out bw,out bh,out sx,out sy,out tx,out ty);
  Assert(bw>=999&&bh>500&&sx<-1.49&&sy>1.49&&tx>0&&ty<0,"video framing cover flip zoom position");
  var command=Player.Arguments(@"D:\Steam library\431960\abcd\project.json","MuseWall-test",800,600);
  Assert(command.Contains("-playInWindow \"MuseWall-test\"")&&command.Contains(" -borderless")&&!command.Contains("-monitor"),"separate player");
  var fillCmd=Player.FillArguments("MuseWall-test");
  Assert(fillCmd.Contains("-control applyProperties")&&fillCmd.Contains("-location \"MuseWall-test\"")&&fillCmd.Contains("RAW~({\"fill\":true})~END"),"fill cover property command");
  var controller=new Player();
  string exe=Process.GetCurrentProcess().MainModule.FileName;
  var name="MuseWall-Check-"+Guid.NewGuid().ToString("N");
  controller.Track(name,exe);
  controller.Close();
  using(var late=new Forms.Form()){
   late.Text=name; var hLate=late.Handle;
   for(int i=0;i<25&&!late.IsDisposed;i++){Thread.Sleep(30);Forms.Application.DoEvents();}
   Assert(late.IsDisposed,"cancel before player becomes ready");
  }
  using(var host=new Forms.Form())
  using(var wall=new Forms.Form()){
   host.ShowInTaskbar=false;host.FormBorderStyle=Forms.FormBorderStyle.None;
   host.StartPosition=Forms.FormStartPosition.Manual;host.SetBounds(-12000,-12000,820,540);
   wall.ShowInTaskbar=false;wall.StartPosition=Forms.FormStartPosition.Manual;
   wall.SetBounds(-12000,-12000,640,400);
   var h=host.Handle;var w=wall.Handle;
   Win.ShowWindow(h,4);
   Assert(Win.Prepare(w,21),"prepare window");
   Assert((Win.GetWindowLong(w,-20)&Win.Flags)==Win.Flags,"input pass through and no activate");
   Assert(Win.Align(h,w)&&Win.IsWindowVisible(w),"follow");
   Assert(Win.GetWindow(h,2)==w,"wallpaper below the host, not over its text");
   Win.Rect bounds;Win.GetWindowRect(w,out bounds);
   Assert(bounds.Equals(Win.Bounds(h)),"geometry");
   Win.SetWindowPos(h,IntPtr.Zero,-13000,-12000,580,410,0x14);
   Assert(Win.Align(h,w)&&Win.GetWindowRect(w,out bounds)&&bounds.Equals(Win.Bounds(h)),"resize");
   int key,mode;byte alpha;
   Assert(Win.Opacity(w,30)&&Win.GetLayeredWindowAttributes(w,out key,out alpha,out mode)&&Math.Abs(alpha-76)<2,"opacity");
   Assert(Underlay.Dominant(new int[20])==0&&Underlay.Dominant(new[]{1,2,3})==-1,"solid color detection");
   Assert(Underlay.Dominant(System.Linq.Enumerable.Repeat(0x0000ff,20))==-1,"reject saturated color");
   int original=Win.GetWindowLong(h,-20);
   var testLayer=new Underlay();
   testLayer.Sync(h,w,0xedeff1);
   Assert(Win.GetLayeredWindowAttributes(h,out key,out alpha,out mode)&&mode==2&&alpha==201,"21 percent wallpaper");
   testLayer.Strength(30);
   Assert(Win.GetLayeredWindowAttributes(h,out key,out alpha,out mode)&&alpha==178,"adjust strength while active");
   Assert(Win.GetWindow(h,2)==w&&Win.IsWindowVisible(Win.GetWindow(w,2)),"wallpaper and backing below host");
   testLayer.Restore();
   Assert(Win.GetWindowLong(h,-20)==original,"original host style restored");
   Win.SetWindowLong(h,-20,original|0x80000);
   Win.SetLayeredWindowAttributes(h,0,255,2);
   testLayer.Sync(h,w,0xedeff1);
   Assert(Win.GetLayeredWindowAttributes(h,out key,out alpha,out mode)&&alpha==201,"existing host layered style supported");
   testLayer.Restore();
   Assert(Win.GetLayeredWindowAttributes(h,out key,out alpha,out mode)&&alpha==255&&mode==2,"preserved original host alpha");
   Win.SetWindowLong(h,-20,original);
   Win.ShowWindow(h,0);
   Assert(Win.Align(h,w)&&!Win.IsWindowVisible(w),"hide");
   wall.Text=name+"-second";controller.Track(wall.Text,exe);
   controller.Tick(h,20);Assert(!controller.Pending,"attach only selected player");
   controller.Close();Forms.Application.DoEvents();
   Assert(wall.IsDisposed&&!host.IsDisposed,"restore without closing host");
  }
 }
 [STAThread] static int Main(string[] args){
  bool test=Array.IndexOf(args,"--test")>=0;
  bool silent=Array.IndexOf(args,"--silent")>=0||Array.IndexOf(args,"--tray")>=0;
  if(test)Environment.CurrentDirectory=AppDomain.CurrentDomain.BaseDirectory;
  try{
   try{Win.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}
   bool first;
   using(var lockApp=new Mutex(true,@"Local\MuseWallPanelV1"+(test?"-test":""),out first))
   using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\MuseWallShowV1"+(test?"-test":""))){
    if(!first){show.Set();return 0;}
    var app=new Application();
    var panel=new Panel(test);
    if(test){Exercise(panel);if(Array.IndexOf(args,"--pixels")>=0)PixelTest();return 0;}
    app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
    var dock=new DesktopDock(panel);
    var callback=ThreadPool.RegisterWaitForSingleObject(show,(s,t)=>app.Dispatcher.BeginInvoke((Action)dock.Open),null,-1,false);
    panel.Window.Closed+=(s,e)=>app.Shutdown();
    if(!silent){dock.Open();}
    try{return app.Run();}finally{callback.Unregister(null);dock.Dispose();panel.Release();}
   }
  }catch(Exception e){
   if(test)File.AppendAllText("checks.txt",e.ToString());
   else MessageBox.Show(e.Message,"Muse 壁纸伴侣");
   return 1;
  }
 }
}
}
