using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Drawing=System.Drawing;
using Imaging=System.Drawing.Imaging;

namespace MuseWall {
internal sealed class GlassOptions {
 public bool Enabled=true;
 public int Blur=7,Bend=10,Shine=65,Tint=18;
 public string Save(){return String.Join(",",Enabled?"1":"0",Blur,Bend,Shine,Tint);}
 public static GlassOptions Parse(string value){
  var a=value.Trim().Split(',');
  int b,d,s,t;
  if(a.Length!=5||!int.TryParse(a[1],out b)||!int.TryParse(a[2],out d)||!int.TryParse(a[3],out s)||!int.TryParse(a[4],out t)||
     b<0||b>20||d<0||d>24||s<0||s>100||t<0||t>100)return new GlassOptions();
  return new GlassOptions{Enabled=a[0]=="1",Blur=b,Bend=d,Shine=s,Tint=t};
 }
}

// Only retain panel geometry. Look for solid margins and symmetric rounded
// ends, using the native image before Muse's global opacity is applied.
internal sealed class GlassMap {
 public readonly List<Win.Rect> Boxes=new List<Win.Rect>();
 public int Width,Height;
 public double Scale;
 public Win.Rect Sheet;
 public GlassMap WithoutCards(bool keepNavigation){
  var result=new GlassMap{Width=Width,Height=Height,Scale=Scale,Sheet=Sheet};
  foreach(var r in Boxes){
   if(r.L>Sheet.L&&r.R<Sheet.R&&r.T>=Sheet.T&&r.B<=Sheet.B&&
      (!keepNavigation||r.R>Sheet.L+224*Scale))continue;
   result.Add(r);
  }
  return result;
 }
 static bool Close(Win.Rect a,Win.Rect b){
  return Math.Abs(a.L-b.L)<=2&&Math.Abs(a.T-b.T)<=2&&Math.Abs(a.R-b.R)<=2&&Math.Abs(a.B-b.B)<=2;
 }
 public GlassMap Confirmed(GlassMap previous,GlassMap applied=null){
  var result=new GlassMap{Width=Width,Height=Height,Scale=Scale,Sheet=Sheet};
  bool compatible=previous!=null&&previous.Width==Width&&previous.Height==Height&&previous.Scale==Scale;
  foreach(var r in Boxes){
   // Replace the sheet and its cards together. Keep two-sample filtering outside.
   bool inside=Sheet.Width>0&&r.L>=Sheet.L&&r.T>=Sheet.T&&r.R<=Sheet.R&&r.B<=Sheet.B;
   if(inside)result.Add(r);
   else if(compatible)foreach(var old in previous.Boxes)if(Close(old,r)){
    var aligned=r;
    if(applied!=null&&applied.Width==Width&&applied.Height==Height&&applied.Scale==Scale)
     foreach(var current in applied.Boxes)if(Close(current,r)){aligned=current;break;}
    result.Add(aligned);break;
   }
  }
  return result;
 }
 public bool Same(GlassMap other){
  if(other==null||Width!=other.Width||Height!=other.Height||Scale!=other.Scale||Boxes.Count!=other.Boxes.Count)return false;
  for(int i=0;i<Boxes.Count;i++)if(!Boxes[i].Equals(other.Boxes[i]))return false;
  return true;
 }
 public void Add(Win.Rect r){
  if(r.Width<1||r.Height<1||Boxes.Count>=32)return;
  foreach(var q in Boxes)if(Math.Abs(q.L-r.L)<8&&Math.Abs(q.T-r.T)<8)return;
  Boxes.Add(r);
 }
 public static GlassMap Detect(Drawing.Bitmap bmp,double scale,Win.Rect visible,Win.Rect input,Win.Rect side,byte[] buffer=null){
  var map=new GlassMap{Width=visible.Width,Height=visible.Height,Scale=scale};
  map.Add(input);map.Add(side);
  var data=bmp.LockBits(new Drawing.Rectangle(0,0,bmp.Width,bmp.Height),Imaging.ImageLockMode.ReadOnly,Imaging.PixelFormat.Format32bppRgb);
  try{
   int size=data.Stride*data.Height;
   var scan=new Reader{w=data.Width,h=data.Height,stride=data.Stride,unit=scale,bytes=buffer!=null&&buffer.Length>=size?buffer:new byte[size]};
   Marshal.Copy(data.Scan0,scan.bytes,0,size);
   scan.Dialog();
   map.Add(scan.sheet);
   if(scan.sheet.Width>0)map.Sheet=new Win.Rect{L=scan.sheet.L-visible.L,T=scan.sheet.T-visible.T,R=scan.sheet.R-visible.L,B=scan.sheet.B-visible.T};
   scan.Find(map,visible);
  }finally{bmp.UnlockBits(data);}
  for(int i=0;i<map.Boxes.Count;i++){
   var r=map.Boxes[i];r.L-=visible.L;r.R-=visible.L;r.T-=visible.T;r.B-=visible.T;map.Boxes[i]=r;
  }
  return map;
 }
 // Probe only the sheet edges when sidebar glow runs without video glass.
 public static Win.Rect SettingsBounds(Imaging.BitmapData data,double scale){
  var scan=new Reader{w=data.Width,h=data.Height,stride=data.Stride,unit=scale,source=data.Scan0};
  scan.Dialog();
  return scan.sheet;
 }
 sealed class Reader {
  public int w,h,stride;
  public double unit;
  public byte[] bytes;
  public IntPtr source;
  int G(int x,int y){
   int offset=y*stride+x*4+1;
   return bytes!=null?bytes[offset]:Marshal.ReadByte(source,offset);
  }
  bool Near(int x,int y,int c){return Math.Abs(G(x,y)-c)<=2;}
  // The settings sheet is additive. Its backdrop still shows the main controls.
  public Win.Rect sheet;
  int Edge(int x,int y,int step){
   int a=G(x,y-step),b=G(x,y),c=G(x,y+step);
   return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));
  }
  public void Dialog(){
   int x=w/2,y=h/2+(int)Math.Round(16*unit),dx=(int)Math.Round(400*unit),dy=(int)Math.Round(300*unit);
   int l=x-dx,t=y-dy,r=x+dx,b=y+dy,d=(int)Math.Round(5*unit);
   if(l<=d||t<=d||r+d>=w||b+d>=h)return;
   // Compare each gutter with its own median. A card may touch the lower edge.
   // Stay between the scrollbar (4-8 DIP) and the card margin (24 DIP).
   int rightX=r-(int)Math.Round(13*unit);
   int left=Edge(l+d,y,dy/3),right=Edge(rightX,y,dy/3),top=Edge(x,t+d,dx/3);
   int corners=0,hits=0,sides=0;
   foreach(int row in new[]{t+2,b-2}){
    if(!Near(l+2,row,left))corners++;
    if(!Near(r-2,row,right))corners++;
   }
   for(int i=-2;i<=2;i++){
    int row=y+i*dy/3,col=x+i*dx/3;
    if(Near(l+d,row,left)&&Math.Abs(G(l-d,row)-left)>=12)sides++;
    if(Near(rightX,row,right)&&Math.Abs(G(r+d,row)-right)>=12)sides++;
    if(Near(col,t+d,top)&&Math.Abs(G(col,t-d)-top)>=8)hits++;
    if(Math.Abs(G(col,b-d)-G(col,b+d))>=8)hits++;
   }
   if(corners<2||sides<7||sides+hits<11)return;
   sheet=new Win.Rect{L=l,T=t,R=r,B=b};
  }
  // Accept only fixed chrome and cards inside the verified settings sheet.
  // Messages can have exactly the same corner radius as the fixed buttons.
  bool FixedControl(Win.Rect a,Win.Rect visible){
   if(sheet.Width>0&&a.L>=sheet.L&&a.R<=sheet.R&&a.T>=sheet.T&&a.B<=sheet.B)return true;
   double left=(a.L-visible.L)/unit,top=(a.T-visible.T)/unit;
   double right=(visible.R-a.R)/unit,height=a.Height/unit,width=a.Width/unit;
   if(height<29||height>41)return false;
   if(left>=85&&left<=100&&width>=95&&width<=315)
    return top>=38&&top<=54 || (sheet.Width>0&&top>=86&&width>=155);
   return top>=38&&top<=54&&right>=0&&right<=140&&width>=52&&width<=120;
  }
  public void Find(GlassMap map,Win.Rect visible){
   int d=Math.Max(2,(int)Math.Round(unit*3)),radius=(int)(18*unit);
   if(w<100||h<100||radius<6)return;
   for(int t=3;t<h-9*d;t++){
    if(t>visible.T+55*unit&&sheet.Width==0)break;
    int x=2;
    while(x<w-10*d){
     int c=G(x,t),l=x;
     x++;
     while(x<w-1&&G(x,t)==c)x++;
     if(x-l<10*d||c<10||c>248||l<d||x>w-d)continue;
     int m=(l+x)/2;
     if(Math.Abs(G(m,t-3)-c)<5||!Near(m,t+d,c)||!Near(l+d,t+d,c)||!Near(x-d,t+d,c))continue;
     int left=l,right=x,y=t+radius;
     if(y>=h||!Near(left,y,c)||!Near(right-1,y,c))continue;
     while(left>1&&Near(left-1,y,c))left--;
     while(right<w-1&&Near(right,y,c))right++;
     if(left<d||right>w-d-1||l-left<d||right-x<d||Math.Abs((l-left)-(right-x))>d*2||l-left>radius*2)continue;
     if(Math.Abs(G(left-d,y)-c)<4||Math.Abs(G(right+d,y)-c)<4)continue;
     int b=y;
     while(b<h-d&&Near(left+d,b,c)&&Near(right-d,b,c))b++;
     if(b-y<d||b>=h-d)continue;
     int limit=Math.Min(h-2,b+radius+2);
     // Recover the full bottom edge from the rounded corners.
     while(b<limit&&Near(m,b,c))b++;
     int maxHeight=sheet.Width>0&&t>sheet.T&&b<=sheet.B?sheet.Height:(int)(unit*440);
     if(b-t<8*d||b-t>maxHeight||b>=limit||!Near(m,b-2,c)||
        !Near(l+d,b-3,c)||!Near(x-d,b-3,c)||Near(left+1,b-2,c)||Near(right-2,b-2,c))continue;
     var candidate=new Win.Rect{L=left,T=t,R=right,B=b};
     if(FixedControl(candidate,visible))map.Add(candidate);
    }
   }
   // Round active navigation buttons have no long straight horizontal edge.
   int r=(int)Math.Round(22*unit),cx=(int)Math.Round(39*unit);
   for(int shift=0;shift<=10*unit&&cx+shift+r+d<w;shift++){
    int center=cx+shift;
    for(int y=r+4;y<h-r-4;y+=2){
     int c=G(center-r+d,y);
     if(Math.Abs(c-G(center-r-2,y))<9||!Near(center+r-d,y,c)||!Near(center,y-r+d,c)||!Near(center,y+r-d,c))continue;
     int pass=0;
     for(int i=0;i<16;i++){
      double a=i*Math.PI/8;
      int dx=(int)Math.Round(Math.Cos(a)*(r-2)),dy=(int)Math.Round(Math.Sin(a)*(r-2));
      if(Near(center+dx,y+dy,c)&&!Near(center+(int)Math.Round(Math.Cos(a)*(r+2)),y+(int)Math.Round(Math.Sin(a)*(r+2)),c))pass++;
     }
     if(pass>=15){map.Add(new Win.Rect{L=center-r,T=y-r,R=center+r,B=y+r});return;}
    }
   }
  }
 }
 static readonly SolidColorBrush[] levels=BuildLevels();
 static SolidColorBrush[] BuildLevels(){
  var brushes=new SolidColorBrush[9];
  for(int i=0;i<9;i++){
   byte v=(byte)(255*(1-Math.Pow(1-i/8.0,2)));
   brushes[i]=new SolidColorBrush(Color.FromRgb(v,v,v));brushes[i].Freeze();
  }
  return brushes;
 }
 public ImageBrush Mask(){
  var dv=new DrawingVisual();
  using(var dc=dv.RenderOpen()){
   foreach(var b in Boxes){
    var rect=new Rect(b.L,b.T,b.Width,b.Height);
    double radius=Math.Min(b.Height*.5,(b.Height<=48*Scale?24:16)*Scale);
    if(b.Height>480*Scale)radius=32*Scale;
    if(b.Height>50*Scale&&b.Height<320*Scale&&b.Width>560*Scale&&b.B>Height-45*Scale)radius=Math.Min(29*Scale,b.Height*.5);
    for(int i=0;i<=8;i++){
     dc.DrawRoundedRectangle(levels[i],null,rect,Math.Max(0,radius-i*Scale),Math.Max(0,radius-i*Scale));
     rect.Inflate(-Scale,-Scale);
     if(rect.IsEmpty)break;
    }
   }
  }
  var bitmap=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);
  bitmap.Render(dv);bitmap.Freeze();
  var brush=new ImageBrush(bitmap){Stretch=Stretch.Fill};brush.Freeze();return brush;
 }
}
}
namespace MuseWall {
internal sealed class GlassEffect : ShaderEffect {
 const string Code=@"
 sampler2D scene : register(s0);
 sampler2D mask : register(s1);
 float2 px : register(c0);
 float2 lens : register(c1);
 float2 power : register(c2);
 float4 tint : register(c3);
 float4 main(float2 uv:TEXCOORD):COLOR {
  float4 src=tex2D(scene,uv);
  float4 m=tex2D(mask,uv);
  float2 dx=float2(px.x*2,0),dy=float2(0,px.y*2);
  float2 n=float2(tex2D(mask,uv+dx).r-tex2D(mask,uv-dx).r,tex2D(mask,uv+dy).r-tex2D(mask,uv-dy).r);
  float2 p=uv+px*n*lens.y;
  float2 a=px*lens.x*.55,b=float2(a.x,-a.y);
  float4 col=tex2D(scene,p)*.2;
  col+=(tex2D(scene,p+a)+tex2D(scene,p-a)+tex2D(scene,p+b)+tex2D(scene,p-b))*.1;
  float2 u=dx*lens.x*.42,v=dy*lens.x*.42;
  col+=(tex2D(scene,p+u)+tex2D(scene,p-u)+tex2D(scene,p+v)+tex2D(scene,p-v))*.1;
  float light=saturate(dot(n,float2(.72,1.12)))+abs(n.x+n.y)*.24;
  col.rgb=lerp(col.rgb,tint.rgb*col.a,power.y*.55);
  col.rgb+=col.a*power.x*(light+.04);
  return lerp(src,col,m.a);
 }";
 static PixelShader shader;
 static bool tried;
 public static bool Available{
  get{
   if(!tried){
    tried=true;
    try{
     var bytes=ColorFilterEffect.CompileBytecode(Code);
     if(bytes!=null){
      var ps=new PixelShader();ps.SetStreamSource(new MemoryStream(bytes,false));ps.Freeze();shader=ps;
     }
    }catch{}
   }
   return shader!=null;
  }
 }
 public static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(GlassEffect),0);
 public static readonly DependencyProperty MaskProperty=RegisterPixelShaderSamplerProperty("Mask",typeof(GlassEffect),1);
 static DependencyProperty Pair(string name,int slot){
  return DependencyProperty.Register(name,typeof(Point),typeof(GlassEffect),new UIPropertyMetadata(new Point(),PixelShaderConstantCallback(slot)));
 }
 public static readonly DependencyProperty StepProperty=Pair("Step",0),LensProperty=Pair("Lens",1),PowerProperty=Pair("Power",2);
 public static readonly DependencyProperty TintProperty=DependencyProperty.Register("Tint",typeof(Color),typeof(GlassEffect),new UIPropertyMetadata(Colors.White,PixelShaderConstantCallback(3)));
 public GlassEffect(){
  PixelShader=shader;
  foreach(var dp in new[]{InputProperty,MaskProperty,StepProperty,LensProperty,PowerProperty,TintProperty})UpdateShaderValue(dp);
 }
 public void Configure(GlassOptions o,Color color){
  SetValue(LensProperty,new Point(o.Blur,o.Bend));
  SetValue(PowerProperty,new Point(o.Shine*.01,o.Tint*.01));
  SetValue(TintProperty,color);
 }
 public void SetMap(GlassMap map){
  SetValue(StepProperty,new Point(map.Scale/map.Width,map.Scale/map.Height));
  SetValue(MaskProperty,map.Mask());
 }
}
internal sealed partial class VideoStage {
 GlassEffect glassFx;
 GlassMap applied;
 public void Glass(GlassMap map,GlassOptions opts,Color color){
  if(disposed)return;
  if(!opts.Enabled||map==null||map.Boxes.Count==0||!GlassEffect.Available){
   glassHost.Effect=null;glassFx=null;applied=null;return;
  }
  if(glassFx==null)glassFx=new GlassEffect();
  if(!map.Same(applied)){glassFx.SetMap(map);applied=map;}
  glassFx.Configure(opts,color);
  glassHost.Effect=glassFx;
 }
}
}
namespace MuseWall {
using System.Windows.Controls;
partial class Panel {
 readonly string glassPath=Path.Combine(DesktopDock.Data,"glass.txt");
 readonly System.Windows.Threading.DispatcherTimer glassSave=new System.Windows.Threading.DispatcherTimer();
 GlassOptions glass=new GlassOptions();
 GlassMap lastGlass,stableGlass,sampleMap;
 GlassEffect sampleEffect;
 bool bindingGlass,glassDirty,glassFailed;
 public bool WantsGlass{get{return glass.Enabled&&player.UsingVideoStage&&GlassEffect.Available&&!glassFailed;}}
 void GlassStatus(){
  var label=Find<TextBlock>("GlassState");
  string text=!glass.Enabled?"已关闭":!GlassEffect.Available||glassFailed?"当前设备无法渲染":!player.UsingVideoStage?"预览 · 需视频壁纸":
   stableGlass==null||stableGlass.Boxes.Count==0?"正在识别面板":"已贴合 "+stableGlass.Boxes.Count+" 处";
  if(label.Text!=text)label.Text=text;
 }
 public void ClearGlass(){
  lastGlass=stableGlass=null;
  player.Glass(null,glass,ColorsChoice.Tint(2));
 }
 public void SuspendCards(bool keepNavigation){
  if(!WantsGlass||stableGlass==null||stableGlass.Sheet.Width==0)return;
  var fixedMap=stableGlass.WithoutCards(keepNavigation);
  if(fixedMap.Same(stableGlass))return;
  stableGlass=fixedMap;
  DrawGlass();
 }
 public void AcceptGlass(GlassMap next){
  if(!WantsGlass)return;
  if(next.Same(stableGlass)){lastGlass=next;return;}
  var stable=next.Confirmed(lastGlass,stableGlass);
  lastGlass=next;
  if(stable.Same(stableGlass))return;
  stableGlass=stable;
  DrawGlass();
 }
 void DrawGlass(){
  try{
   var color=ColorsChoice.Tint(2);
   player.Glass(stableGlass,glass,color);
   var sample=Find<Grid>("GlassSample");
   if(!glass.Enabled||!GlassEffect.Available){sample.Effect=null;return;}
   int w=(int)sample.ActualWidth;
   if(w<110)return;
   if(sampleEffect==null)sampleEffect=new GlassEffect();
   if(sampleMap==null||sampleMap.Width!=w){
    sampleMap=new GlassMap{Width=w,Height=94,Scale=1};
    sampleMap.Add(new Win.Rect{L=36,T=15,R=w-36,B=79});
    sampleEffect.SetMap(sampleMap);
   }
   sampleEffect.Configure(glass,color);sample.Effect=sampleEffect;
  }catch(Exception){glassFailed=true;ClearGlass();}
  finally{GlassStatus();}
 }
 void SaveGlass(){
  glassSave.Stop();
  if(testing||!glassDirty)return;
  try{Directory.CreateDirectory(DesktopDock.Data);File.WriteAllText(glassPath,glass.Save());glassDirty=false;}
  catch(Exception){Info("液态玻璃设置未能保存，请检查配置目录。");}
 }
 void SetGlass(GlassOptions next){
  glass=next;bindingGlass=true;
  Find<CheckBox>("GlassSwitch").IsChecked=glass.Enabled;
  int[] values={glass.Blur,glass.Bend,glass.Shine,glass.Tint};
  for(int i=0;i<4;i++){
   var slider=Find<Slider>("GlassSlider"+i);
   slider.Value=values[i];slider.IsEnabled=glass.Enabled;
   Find<TextBlock>("GlassValue"+i).Text=values[i]+(i<2?" px":" %");
  }
  bindingGlass=false;
  if(!glass.Enabled)ClearGlass();
  DrawGlass();
  if(!testing){glassDirty=true;glassSave.Stop();glassSave.Start();}
 }
 public void TestGlass(){
  if(!testing)throw new InvalidOperationException();
  Action<bool,string> check=(ok,name)=>{
   if(!ok)throw new Exception(name);
   File.AppendAllText("checks.txt","PASS "+name+"\n");
  };
  using(var bmp=new Drawing.Bitmap(1536,912)){
   var visible=new Win.Rect{R=1536,B=912};
   var input=new Win.Rect{L=540,T=838,R=1310,B=896};
   var side=new Win.Rect{L=90,T=92,R=306,B=128};
   var paint=Drawing.Color.FromArgb(68,68,68);
   Action<int,int,int,int,int> rounded=(x,y,w,h,r)=>{
    using(var g=Drawing.Graphics.FromImage(bmp))
    using(var fill=new Drawing.SolidBrush(paint)){
     g.FillRectangle(fill,x+r,y,w-2*r,h);
     g.FillRectangle(fill,x,y+r,w,h-2*r);
     foreach(int l in new[]{x,x+w-2*r})foreach(int t in new[]{y,y+h-2*r})
      g.FillEllipse(fill,l,t,r*2,r*2);
    }
   };
   using(var g=Drawing.Graphics.FromImage(bmp))g.Clear(Drawing.Color.FromArgb(24,24,24));
   rounded(90,44,178,36,18);
   rounded(1360,44,78,36,18);
   rounded(560,120,612,128,18);
   rounded(560,716,612,88,18);
   var chat=GlassMap.Detect(bmp,1,visible,input,side);
   check(chat.Boxes.Count==4&&chat.Boxes.Contains(input)&&chat.Boxes.Contains(side)&&
    !chat.Boxes.Exists(q=>q.T>=118&&q.T<820),"fixed controls only, no message bubbles");
   rounded(368,172,800,600,32);
   using(var g=Drawing.Graphics.FromImage(bmp))g.FillRectangle(Drawing.Brushes.Gray,640,350,460,100);
   var settings=GlassMap.Detect(bmp,1,visible,input,side);
   check(chat.Boxes.TrueForAll(q=>settings.Boxes.Contains(q))&&settings.Boxes.Exists(q=>q.Width==800),"settings retain main glass");
   paint=Drawing.Color.FromArgb(31,31,31);
   rounded(90,92,216,36,12);
   var dimmed=SidebarGlow.Find(bmp,1,new Win.Rect());
   check(dimmed.T==92&&Math.Abs(dimmed.Width-216)<=2,"dimmed selected conversation visible when starting in settings");
   check(SidebarGlow.Find(bmp,1,side).Equals(dimmed),"keep selected conversation across settings open");
   paint=Drawing.Color.FromArgb(68,68,68);
   using(var g=Drawing.Graphics.FromImage(bmp)){
    using(var fill=new Drawing.SolidBrush(paint))g.FillRectangle(fill,630,320,500,145);
    g.FillRectangle(Drawing.Brushes.Gray,616,606,528,166);
   }

   Action<int> card=y=>{
    using(var g=Drawing.Graphics.FromImage(bmp))
    using(var fill=new Drawing.SolidBrush(paint))g.FillRectangle(fill,610,230,538,225);
    paint=Drawing.Color.Gray;
    rounded(616,y,528,66,16);
    paint=Drawing.Color.FromArgb(68,68,68);
   };
   card(258);
   var browser=GlassMap.Detect(bmp,1,visible,input,side);
   check(browser.Sheet.Width==800&&browser.Confirmed(settings).Boxes.Exists(q=>q.T==258),"bottom card does not hide settings");
   card(360);
   var switched=GlassMap.Detect(bmp,1,visible,input,side).Confirmed(browser);
   check(switched.Boxes.Exists(q=>q.T==360)&&!switched.Boxes.Exists(q=>q.T==258),"replace settings cards in one sample");
   check(chat.Confirmed(switched).Same(chat),"close settings without stale cards");
   var scrolling=browser.WithoutCards(true);
   check(scrolling.Boxes.Contains(browser.Sheet)&&scrolling.Boxes.Contains(input)&&
    !scrolling.Boxes.Exists(q=>q.T==258),"scroll retains settings shell and composer only outside moving region");
   var burst=new SettingsBurst();
   burst.Signal(100,false);
   check(burst.Due==118&&burst.Until==780,"click requests early capture");
   int pending=burst.Revision;
   burst.Signal(120,true);burst.Signal(200,true);
   check(burst.Due==350&&burst.Revision!=pending,"wheel invalidates pending capture and waits for last scroll");
   burst.Sample(850,true);
   check(burst.Due==892&&burst.Until==1170,"late layout changes extend burst");
   using(var g=Drawing.Graphics.FromImage(bmp)){
    g.FillRectangle(Drawing.Brushes.DimGray,1148,220,20,500);
    g.FillRectangle(Drawing.Brushes.Black,370,470,8,5);
   }
   check(GlassMap.Detect(bmp,1,visible,input,side).Sheet.Width==800,"different gutter shades and occluded side probe");
   using(var g=Drawing.Graphics.FromImage(bmp))g.FillRectangle(Drawing.Brushes.Silver,1160,226,5,237);
   check(GlassMap.Detect(bmp,1,visible,input,side).Sheet.Width==800,"visible scrollbar does not hide sheet");
   using(var g=Drawing.Graphics.FromImage(bmp))
   using(var fill=new Drawing.SolidBrush(paint))g.FillRectangle(fill,605,220,540,552);
   paint=Drawing.Color.Gray;
   rounded(616,236,528,500,16);
   var tall=GlassMap.Detect(bmp,1,visible,input,side);
   check(tall.Boxes.Exists(q=>q.Height==500),"tall settings card");
   var jitter=new GlassMap{Width=chat.Width,Height=chat.Height,Scale=1};
   var shifted=input;shifted.L+=2;shifted.R+=2;jitter.Add(shifted);
   check(jitter.Confirmed(chat,chat).Boxes.Contains(input),"stable controls ignore two pixel jitter");
  }
  check(GlassEffect.Available,"glass shader compiled");
  var sample=Find<Grid>("GlassSample");
  int width=(int)sample.ActualWidth;
  Func<byte[]> pixels=()=>{
   var target=new RenderTargetBitmap(width,94,96,96,PixelFormats.Pbgra32);
   target.Render(sample);var bytes=new byte[width*94*4];
   target.CopyPixels(bytes,width*4,0);return bytes;
  };
  var before=pixels();
  var toggle=Find<CheckBox>("GlassSwitch");
  toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var off=pixels();
  int inside=0,outside=0;
  for(int i=0;i<before.Length;i++){
   int x=(i/4)%width,y=(i/4)/width;
   if(Math.Abs(before[i]-off[i])<4)continue;
   if(x<32||x>width-32||y<11||y>83)outside++;else inside++;
  }
  check(sample.Effect==null&&inside>500&&outside==0,"glass confined to mask, changed channels "+inside+" outside "+outside);
  toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  foreach(int i in new[]{0,1,2,3}){
   var prev=pixels();Find<Slider>("GlassSlider"+i).Value=0;var next=pixels();
   int delta=0;for(int j=0;j<next.Length;j++)if(Math.Abs(prev[j]-next[j])>1)delta++;
   check(delta>20,"glass control "+i+" changes preview");
  }
  check(GlassOptions.Parse(glass.Save()).Save()=="1,0,0,0,0","glass preferences roundtrip");
  Find<Button>("GlassReset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(glass.Save()==new GlassOptions().Save(),"glass reset");
 }
 void SetupGlass(){
  glassSave.Interval=TimeSpan.FromMilliseconds(350);
  glassSave.Tick+=(s,e)=>SaveGlass();
  if(!testing&&File.Exists(glassPath)){
   try{glass=GlassOptions.Parse(File.ReadAllText(glassPath));}catch{}
  }
  ColorsChanged+=DrawGlass;
  Find<Grid>("GlassSample").SizeChanged+=(s,e)=>DrawGlass();
  Find<Button>("GlassReset").Click+=(s,e)=>{glassFailed=false;SetGlass(new GlassOptions());};
  Find<CheckBox>("GlassSwitch").Click+=(s,e)=>{glassFailed=false;glass.Enabled=Find<CheckBox>("GlassSwitch").IsChecked==true;SetGlass(glass);};
  Action update=()=>{
   if(bindingGlass)return;
   glass.Blur=(int)Find<Slider>("GlassSlider0").Value;
   glass.Bend=(int)Find<Slider>("GlassSlider1").Value;
   glass.Shine=(int)Find<Slider>("GlassSlider2").Value;
   glass.Tint=(int)Find<Slider>("GlassSlider3").Value;
   SetGlass(glass);
  };
  for(int i=0;i<4;i++){
   int index=i;
   Find<Slider>("GlassSlider"+i).ValueChanged+=(s,e)=>update();
   BindDoubleClick("GlassLabel"+i,()=>Find<Slider>("GlassSlider"+index).Value=new[]{7,10,65,18}[index]);
  }
  SetGlass(glass);glassDirty=false;glassSave.Stop();
 }
}
}
