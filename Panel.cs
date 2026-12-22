using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
using System.Collections.Generic;

namespace MuseWall {
partial class Panel {
 readonly Library lib=new Library();
 readonly Player player=new Player();
 readonly Window window;
 readonly GalleryMotion motion;
 readonly WrapPanel gallery;
 readonly List<Button> filters=new List<Button>();
 readonly List<Button> fitButtons=new List<Button>();
 readonly List<Button> speedButtons=new List<Button>();
 readonly DispatcherTimer timer=new DispatcherTimer();
 readonly DispatcherTimer saveTimer=new DispatcherTimer();
 readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MuseWallpaper","choice.txt");
 readonly string optionsPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MuseWallpaper","options.ini");
 readonly string resumePath=Path.Combine(DesktopDock.Data,"enabled.txt");
 readonly string resumeOptionsPath=Path.Combine(DesktopDock.Data,"options.ini");
 readonly WallOptions opts;
 string filter="全部",saved="";
 readonly Dictionary<Wall,Button> tiles=new Dictionary<Wall,Button>();
 Wall chosen,playing;
 IntPtr host=IntPtr.Zero, sampled=IntPtr.Zero;
 DateTime discover,absent;
 bool quitting,testing,protect,integrated,checkedResume,syncingUi;
 string activeTab="Gallery";
 int strength=21;

 internal static bool CanPlayDirect(Wall w){
  return w!=null&&w.Kind=="video"&&!String.IsNullOrEmpty(w.VideoFile)&&File.Exists(w.VideoFile);
 }
 public void ResumeWhenReady(){
  if(testing||checkedResume||playing!=null||!File.Exists(resumePath))return;
  string[] lines=File.ReadAllLines(resumePath);
  if(lines.Length<1)return;
  var last=lib.Items.FirstOrDefault(w=>String.Equals(w.Project,lines[0],StringComparison.OrdinalIgnoreCase));
  if(last==null)return;
  if(!CanPlayDirect(last)&&Library.FindPlayer()==null)return;
  checkedResume=true;
  Select(last);
  if(lines.Length>1){int n;if(Int32.TryParse(lines[1],out n))Find<Slider>("Strength").Value=n;}
  if(lines.Length>2)Find<CheckBox>("Protect").IsChecked=lines[2].Trim()=="1";
  Apply(true);
 }
 void Remember(){
  if(testing)return;
  try{
   Directory.CreateDirectory(DesktopDock.Data);
   if(playing==null)File.Delete(resumePath);
   else File.WriteAllLines(resumePath,new[]{playing.Project,strength.ToString(),protect?"1":"0"});
   opts.SaveFile(resumeOptionsPath);
  }catch(Exception ex){Info(ex.Message);}
 }
 public Window Window {get{return window;}}
 T Find<T>(string name) where T:FrameworkElement{return (T)window.FindName(name);}
 static Brush ColorOf(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
 static string Kind(Wall w){return w.Kind=="scene"?"动态场景":w.Kind=="web"?"网页":"视频";}
 void Info(string value){
  var message=Find<TextBlock>("Info");
  if(message.Text==value)return;
  message.Text=value;
  message.Visibility=String.IsNullOrEmpty(value)?Visibility.Collapsed:Visibility.Visible;
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
 void DarkCaption(){
  var h=new WindowInteropHelper(window).Handle;
  int dark=1;
  if(DwmSetWindowAttribute(h,20,ref dark,4)!=0)DwmSetWindowAttribute(h,19,ref dark,4);
  var bg=ThemeBase;
  int surface=bg.R|(bg.G<<8)|(bg.B<<16);
  DwmSetWindowAttribute(h,35,ref surface,4);
 }

 public Panel(bool test,bool embedded=false){
  integrated=embedded;
  testing=test;
  opts=testing?new WallOptions():(File.Exists(resumeOptionsPath)?WallOptions.LoadFile(resumeOptionsPath):WallOptions.LoadFile(optionsPath));
  player.ApplyOptions(opts);
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))window=(Window)XamlReader.Load(s);
  motion=new GalleryMotion(window);
  window.IsVisibleChanged+=(s,e)=>{
   if(window.IsVisible)GalleryMotion.Enter(Find<Grid>("Workspace"),7);
   if(activeTab=="Colors"){
    if(window.IsVisible)RefreshColors();
    else Find<Grid>("SampleInput").Children.Clear();
   }
  };
  if(integrated)window.Title="Muse · 壁纸设置";
  window.SourceInitialized+=(s,e)=>DarkCaption();
  if(!testing)window.Height=Math.Min(window.Height,SystemParameters.WorkArea.Height-12);
  window.PreviewKeyDown+=(s,e)=>{
   if(Find<Grid>("Lightbox").IsVisible){
    if(e.Key==Key.Escape){Preview(false);e.Handled=true;}
    return;
   }
   if(activeTab=="Gallery"&&e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){
    var search=Find<TextBox>("Search");search.Focus();search.SelectAll();e.Handled=true;
   }
  };
  Find<Button>("Next").Click+=(s,e)=>Step(1);
  Find<Button>("Previous").Click+=(s,e)=>Step(-1);
  Find<Button>("Expand").Click+=(s,e)=>Preview(true);
  Find<Button>("CollapsePreview").Click+=(s,e)=>Preview(false);
  Find<Button>("ClearSearch").Click+=(s,e)=>{var search=Find<TextBox>("Search");search.Clear();search.Focus();};
  Find<Grid>("Workspace").SizeChanged+=(s,e)=>{
   Find<TextBlock>("ActiveName").MaxWidth=Math.Min(164,Math.Max(0,e.NewSize.Width-725));
  };
  Find<Grid>("GalleryView").SizeChanged+=(s,e)=>{
   Find<Grid>("Banner").Height=Math.Max(112,Math.Min(245,Math.Round(e.NewSize.Height*.29)));
  };
  Find<CheckBox>("Protect").Click+=(s,e)=>{
   Info(playing!=null&&protect!=(Find<CheckBox>("Protect").IsChecked==true)?"文字保护已更改，点击「应用到 Muse」生效。":"");
  };
  gallery=Find<WrapPanel>("Gallery");
  var slider=Find<Slider>("Strength");
  if(!testing&&File.Exists(settings)){
   try{
    var lines=File.ReadAllLines(settings);
    saved=lines[0];
    slider.Value=Int32.Parse(lines[1]);
    if(lines.Length>2){protect=lines[2].Trim()=="1";Find<CheckBox>("Protect").IsChecked=protect;}
   }catch{}
  }
  strength=(int)slider.Value;Find<TextBlock>("Value").Text=strength+"%";
  slider.ValueChanged+=(s,e)=>{strength=(int)e.NewValue;Find<TextBlock>("Value").Text=strength+"%";try{player.Strength(strength);if(playing!=null)Remember();}catch(Exception ex){Stop(ex.Message);}};
  foreach(var label in new[]{"全部","创意工坊","本地制作","内置"}){
   var btn=new Button{Tag=label,Padding=new Thickness(11,7,11,7),Margin=new Thickness(0,0,5,0)};
   btn.Click+=(s,e)=>{filter=(string)btn.Tag;Render();};
   filters.Add(btn);Find<StackPanel>("Filters").Children.Add(btn);
  }
  SetupColors();
  SetupGlass();
  Find<Button>("TabColors").Click+=(s,e)=>SwitchTab("Colors");
  Find<Button>("TabGallery").Click+=(s,e)=>SwitchTab("Gallery");
  Find<Button>("TabTune").Click+=(s,e)=>SwitchTab("Tune");
  Find<Button>("Refresh").Click+=(s,e)=>Reload();
  Find<Button>("Apply").Click+=(s,e)=>Apply();
  Find<Button>("Stop").Click+=(s,e)=>Stop("已恢复 Muse 原始外观。");
  Find<Button>("Exit").Click+=(s,e)=>{quitting=true;window.Close();};
  Find<TextBox>("Search").TextChanged+=(s,e)=>Render();
  Find<ScrollViewer>("Scroll").ScrollChanged+=(s,e)=>{if(e.ViewportWidthChange!=0||e.ViewportHeightChange!=0)Resize();};
  saveTimer.Interval=TimeSpan.FromMilliseconds(200);
  saveTimer.Tick+=(s,e)=>{saveTimer.Stop();SaveOptions();};
  WireOptions();
  SyncOptionsToUi();
  SwitchTab("Gallery");
  Reload();
  if(test)return;
  timer.Tick+=(s,e)=>Tick();
  timer.Interval=TimeSpan.FromMilliseconds(65);
  if(integrated){
   window.ShowInTaskbar=false;
   window.Closing+=(s,e)=>{if(!quitting){e.Cancel=true;window.Hide();}};
   return;
  }
  window.ShowInTaskbar=false;
  window.Closing+=(s,e)=>{
   if(!quitting){e.Cancel=true;window.Hide();return;}
   Save();SaveOptions();timer.Stop();player.Close();
  };
  window.StateChanged+=(s,e)=>{if(window.WindowState==WindowState.Minimized&&playing!=null)window.Hide();};
 }

 void SwitchTab(string tab){
  motion.Stop();
  activeTab=tab;
  foreach(var key in new[]{"Gallery","Tune","Colors"}){
   bool show=key==tab;
   Find<FrameworkElement>(key+"View").Visibility=show?Visibility.Visible:Visibility.Collapsed;
   Find<Button>("Tab"+key).SetResourceReference(Control.ForegroundProperty,show?"ThemeLight":"ThemeMuted");
   Find<Border>(key+"Line").Visibility=show?Visibility.Visible:Visibility.Hidden;
  }
  Find<Border>("WallFooter").Visibility=tab=="Colors"?Visibility.Collapsed:Visibility.Visible;
  if(tab=="Colors")RefreshColors();else Find<Grid>("SampleInput").Children.Clear();
  if(window.IsVisible)GalleryMotion.Enter(Find<FrameworkElement>(tab+"View"));
  UpdateTuneHint();
 }

 void UpdateTuneHint(){
  var target=playing??chosen;
  var hint=Find<TextBlock>("TuneHint");
  if(target!=null&&!CanPlayDirect(target)){
   hint.Text="当前壁纸为「"+Kind(target)+"」模式（由 Wallpaper Engine 渲染）：壁纸强度、壁纸透明度与暗化实时生效；滤镜、构图与播放速度对视频壁纸实时生效。";
  }else{
   hint.Text="视频壁纸支持实时调节，双击参数名称可单独复位。";
  }
 }

 void BindDoubleClick(string labelName,Action resetAction){
  var lbl=Find<TextBlock>(labelName);
  lbl.MouseLeftButtonDown+=(s,e)=>{
   if(e.ClickCount==2){resetAction();SyncOptionsToUi();OnOptionChanged();}
  };
 }

 void WireOptions(){
  Find<Slider>("OptBlur").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Blur=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptBright").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Brightness=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptContrast").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Contrast=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptSat").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Saturation=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptPosX").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.PosX=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptPosY").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.PosY=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptZoom").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Zoom=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptTrans").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Transparency=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptDarken").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Darken=(int)Math.Round(e.NewValue);OnOptionChanged();};
  Find<Slider>("OptSpeed").ValueChanged+=(s,e)=>{if(syncingUi)return;opts.Speed=Math.Round(e.NewValue/100.0,2);OnOptionChanged();};

  var flip=Find<CheckBox>("OptFlipX");
  flip.Checked+=(s,e)=>{if(syncingUi)return;opts.FlipX=true;OnOptionChanged();};
  flip.Unchecked+=(s,e)=>{if(syncingUi)return;opts.FlipX=false;OnOptionChanged();};

  foreach(var name in new[]{"FitCover","FitContain","FitCenter","FitStretch"}){
   var b=Find<Button>(name);
   fitButtons.Add(b);
   b.Click+=(s,e)=>{opts.Fit=(string)b.Tag;SyncOptionsToUi();OnOptionChanged();};
  }
  foreach(var name in new[]{"Spd05","Spd075","Spd10","Spd125","Spd15","Spd20"}){
   var b=Find<Button>(name);
   speedButtons.Add(b);
   b.Click+=(s,e)=>{
    int pct;
    if(Int32.TryParse(Convert.ToString(b.Tag),out pct)){
     opts.Speed=Math.Round(pct/100.0,2);
     SyncOptionsToUi();OnOptionChanged();
    }
   };
  }

  Find<Button>("ResetFilter").Click+=(s,e)=>{opts.ResetFilters();SyncOptionsToUi();OnOptionChanged();};
  Find<Button>("ResetFrame").Click+=(s,e)=>{opts.ResetFraming();SyncOptionsToUi();OnOptionChanged();};
  Find<Button>("ResetOverlay").Click+=(s,e)=>{opts.ResetOverlayAndSpeed();SyncOptionsToUi();OnOptionChanged();};
  Find<Button>("ResetAll").Click+=(s,e)=>{opts.ResetAll();SetGlass(new GlassOptions());SyncOptionsToUi();OnOptionChanged();};

  BindDoubleClick("LblBlur",()=>opts.Blur=0);
  BindDoubleClick("LblBright",()=>opts.Brightness=100);
  BindDoubleClick("LblContrast",()=>opts.Contrast=100);
  BindDoubleClick("LblSat",()=>opts.Saturation=100);
  BindDoubleClick("LblFit",()=>opts.Fit="cover");
  BindDoubleClick("LblFlipX",()=>opts.FlipX=false);
  BindDoubleClick("LblPosX",()=>opts.PosX=50);
  BindDoubleClick("LblPosY",()=>opts.PosY=50);
  BindDoubleClick("LblZoom",()=>opts.Zoom=100);
  BindDoubleClick("LblTrans",()=>opts.Transparency=0);
  BindDoubleClick("LblDarken",()=>opts.Darken=0);
  BindDoubleClick("LblSpeed",()=>opts.Speed=1.0);
 }

 void SyncOptionsToUi(){
  syncingUi=true;
  try{
   opts.Clamp();
   Find<Slider>("OptBlur").Value=opts.Blur;
   Find<Slider>("OptBright").Value=opts.Brightness;
   Find<Slider>("OptContrast").Value=opts.Contrast;
   Find<Slider>("OptSat").Value=opts.Saturation;
   Find<CheckBox>("OptFlipX").IsChecked=opts.FlipX;
   Find<Slider>("OptPosX").Value=opts.PosX;
   Find<Slider>("OptPosY").Value=opts.PosY;
   Find<Slider>("OptZoom").Value=opts.Zoom;
   Find<Slider>("OptTrans").Value=opts.Transparency;
   Find<Slider>("OptDarken").Value=opts.Darken;
   Find<Slider>("OptSpeed").Value=Math.Round(opts.Speed*100.0);
   UpdateValueLabels();
  }finally{syncingUi=false;}
 }

 void UpdateValueLabels(){
  Find<TextBlock>("ValBlur").Text=opts.Blur+" px";
  Find<TextBlock>("ValBright").Text=opts.Brightness+" %";
  Find<TextBlock>("ValContrast").Text=opts.Contrast+" %";
  Find<TextBlock>("ValSat").Text=opts.Saturation+" %";
  Find<TextBlock>("ValPosX").Text=opts.PosX+" %";
  Find<TextBlock>("ValPosY").Text=opts.PosY+" %";
  Find<TextBlock>("ValZoom").Text=opts.Zoom+" %";
  Find<TextBlock>("ValTrans").Text=opts.Transparency+" %";
  Find<TextBlock>("ValDarken").Text=opts.Darken+" %";
  Find<TextBlock>("ValSpeed").Text=opts.Speed.ToString("0.00",CultureInfo.InvariantCulture)+" x";

  foreach(var b in fitButtons){
   bool on=String.Equals((string)b.Tag,opts.Fit,StringComparison.OrdinalIgnoreCase);
   b.SetResourceReference(Control.BackgroundProperty,on?"ThemeTint":"ThemeButton");
   b.SetResourceReference(Control.BorderBrushProperty,on?"ThemeAccent":"ThemeBorder");
   b.SetResourceReference(Control.ForegroundProperty,on?"ThemeLight":"ThemeMuted");
   b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
  }
  int spPct=(int)Math.Round(opts.Speed*100.0);
  foreach(var b in speedButtons){
   int tagPct;
   bool on=Int32.TryParse(Convert.ToString(b.Tag),out tagPct)&&tagPct==spPct;
   b.SetResourceReference(Control.BackgroundProperty,on?"ThemeAccent":"ThemeButton");
   b.SetResourceReference(Control.ForegroundProperty,on?"ThemeInk":"ThemeMuted");
  }
 }

 void OnOptionChanged(){
  opts.Clamp();
  UpdateValueLabels();
  try{player.ApplyOptions(opts);}catch{}
  if(!testing){saveTimer.Stop();saveTimer.Start();}
 }

 void SaveOptions(){
  if(testing)return;
  opts.SaveFile(optionsPath);
  opts.SaveFile(resumeOptionsPath);
 }

 public void Show(){window.Show();window.WindowState=WindowState.Normal;window.Activate();}
 void Save(){
  if(testing)return;
  try{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllLines(settings,new[]{chosen!=null?chosen.Project:saved,strength.ToString(),(Find<CheckBox>("Protect").IsChecked==true)?"1":"0"});}catch{}
 }
 void Reload(){
  var selection=chosen!=null?chosen.Project:saved;
  tiles.Clear();
  lib.Refresh();
  chosen=lib.Items.FirstOrDefault(w=>w.Project==selection);
  if(!lib.Items.Any(w=>w.Source==filter))filter="全部";
  if(playing==null)Info("");
  Render();
 }
 void Resize(){
  var scroll=Find<ScrollViewer>("Scroll");
  var available=Math.Max(1,scroll.ViewportWidth-1);
  int cols=Math.Max(2,(int)(available/240));
  gallery.ItemWidth=Math.Max(180,Math.Floor(available/cols));
  double normal=Math.Round((gallery.ItemWidth-12)*.54)+12;
  double half=Math.Floor((scroll.ViewportHeight-7)/2);
  gallery.ItemHeight=half>=normal*.82&&half<=normal*1.18?half:normal;
 }
 static BitmapImage Picture(Wall wall,int width){
  if(wall==null||wall.Preview==null)return null;
  try{
   var pic=new BitmapImage();
   pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;
   pic.DecodePixelWidth=width;pic.UriSource=new Uri(wall.Preview);
   pic.EndInit();pic.Freeze();return pic;
  }catch{return null;}
 }
 // Leave more of the upper portion in view when fitting square artwork to wide slots.
 static ImageBrush Cover(BitmapImage picture,bool wide){
  double top=wide?(picture.PixelHeight>=picture.PixelWidth ? .17 : .075):.085;
  return new ImageBrush(picture){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top,
   ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,Viewbox=new Rect(0,top,1,1-top)};
 }
 static string Id(Wall w){return Path.GetFileName(Path.GetDirectoryName(w.Project));}
 bool Current(Wall w){return w!=null&&playing!=null&&w.Project==playing.Project;}
 void UpdateSelection(){
  bool current=Current(chosen);
  var activeName=Find<TextBlock>("ActiveName");
  activeName.Visibility=playing!=null&&!current?Visibility.Visible:Visibility.Collapsed;
  activeName.ToolTip=activeName.Text=playing==null?"":playing.Title;
  var status=Find<TextBlock>("SelectionState");
  status.Text=current?"正在使用":chosen==null?"壁纸预览":"已选中 · 尚未应用";
  status.SetResourceReference(TextBlock.ForegroundProperty,current?"ThemeAccent":"ThemeLight");
  var mark=Find<System.Windows.Shapes.Path>("Mark");
  mark.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,current?"ThemeAccent":"ThemeLight");
  mark.Data=Geometry.Parse(current?"M0 5H2V13H0Z M4 0H6V13H4Z M8 3H10V13H8Z M12 7H14V13H12Z":"M7 0 Q8 6 14 7 Q8 8 7 14 Q6 8 0 7 Q6 6 7 0Z");
  Find<Button>("Apply").IsEnabled=chosen!=null&&!player.Pending;
  int count=gallery.Children.Count;
  Find<Button>("Previous").IsEnabled=Find<Button>("Next").IsEnabled=count>1||(count==1&&((Button)gallery.Children[0]).Tag!=chosen);
  foreach(Button card in gallery.Children){
   var frame=(Border)card.Content;
   bool selected=card.Tag==chosen;
   frame.SetResourceReference(Border.BorderBrushProperty,selected?"ThemeAccent":"ThemeNone");
   var badge=(Border)frame.Tag;
   bool active=Current((Wall)card.Tag);
   badge.Visibility=active||selected?Visibility.Visible:Visibility.Collapsed;
   badge.SetResourceReference(Border.BackgroundProperty,active?"ThemeLight":"ThemeAccent");
   ((TextBlock)badge.Child).Text=active?"使用中":"已选中";
  }
  UpdateTuneHint();
 }
 void Select(Wall w){
  chosen=w;
  var title=Find<TextBlock>("Selected");
  title.ToolTip=title.Text=w==null?"选择一张壁纸":w.Title;
  Find<TextBlock>("Detail").Text=w==null?"从下方图库中挑选":Kind(w)+"   /   "+w.Source+(w.Source=="创意工坊"?"   ·   "+Id(w):"");
  var hero=Find<Border>("Hero");
  if(hero.Tag!=w){
   hero.Tag=w;
   var photo=Picture(w,1080);
   hero.Background=photo==null?null:Cover(photo,true);
   if(window.IsVisible&&photo!=null){
    GalleryMotion.Enter(hero,0);
    GalleryMotion.Enter((StackPanel)title.Parent,7);
   }
  }
  Find<Button>("Expand").IsEnabled=hero.Background!=null||CanPlayDirect(w);
  UpdateSelection();
 }
 void Step(int direction){
  int n=gallery.Children.Count;
  if(n==0)return;
  int at=-1;
  for(int i=0;i<n;i++)if(((Button)gallery.Children[i]).Tag==chosen){at=i;break;}
  int next=at<0?(direction>0?0:n-1):(at+direction+n)%n;
  var target=(Button)gallery.Children[next];
  Select((Wall)target.Tag);
  target.BringIntoView();
 }
 void Preview(bool show){
  motion.Stop();
  var image=Find<Image>("FullImage");
  image.Source=show?Picture(chosen,1920):null;
  var overlay=Find<Grid>("Lightbox");
  overlay.Visibility=show?Visibility.Visible:Visibility.Collapsed;
  Find<Grid>("Workspace").IsEnabled=!show;
  if(show){
   GalleryMotion.Enter(overlay,0);
   motion.Expand(chosen);
   Find<Button>("CollapsePreview").Focus();
  }
  else Find<Button>("Expand").Focus();
 }
 Button Tile(Wall w){
  var picture=Picture(w,480);
  var tile=new Grid();
  var photo=new Border{CornerRadius=new CornerRadius(11),Background=ColorOf("#303047")};
  if(picture!=null)photo.Background=Cover(picture,false);
  else photo.Child=new TextBlock{Text="暂无预览",Foreground=ColorOf("#B6B9D3"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  RenderOptions.SetBitmapScalingMode(photo,BitmapScalingMode.HighQuality);
  tile.Children.Add(photo);
  var shade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(0,10,9,22),.38));
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(135,10,9,22),.72));
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(243,10,9,22),1));
  tile.Children.Add(new Border{CornerRadius=new CornerRadius(11),Background=shade,BorderThickness=new Thickness(1),BorderBrush=ColorOf("#22FFFFFF")});
  var text=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(14,0,14,11)};
  text.Children.Add(new TextBlock{Text=w.Title,FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis});
  text.Children.Add(new TextBlock{Text=Kind(w)+"  ·  "+(w.Source=="创意工坊"?Id(w):w.Source),FontSize=11.5,Foreground=ColorOf("#D7D8E7"),Margin=new Thickness(0,3,0,0)});
  tile.Children.Add(text);
  var badge=new Border{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(10),Padding=new Thickness(8,3,8,3),CornerRadius=new CornerRadius(6),
   Child=new TextBlock{FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=ColorOf("#201F32")}};
  tile.Children.Add(badge);
  var frame=new Border{Child=tile,Tag=badge,CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(2)};
  var card=new Button{Tag=w,Content=frame,ToolTip=w.Title,Style=(Style)window.Resources["Tile"]};
  System.Windows.Automation.AutomationProperties.SetName(card,w.Title);
  card.Click+=(s,e)=>Select(w);
  motion.Attach(card,tile,w);
  return card;
 }
 void Render(){
  motion.Stop();
  var q=Find<TextBox>("Search").Text.Trim();
  Find<TextBlock>("Hint").Visibility=q==""?Visibility.Visible:Visibility.Collapsed;
  Find<Button>("ClearSearch").Visibility=q==""?Visibility.Collapsed:Visibility.Visible;
  foreach(var b in filters){
   var label=(string)b.Tag;
   b.Content=label+"  "+lib.Items.Count(w=>label=="全部"||w.Source==label);
   b.SetResourceReference(Control.ForegroundProperty,filter==label?"ThemeLight":"ThemeMuted");
   b.SetResourceReference(Control.BackgroundProperty,filter==label?"ThemeTint":"ThemeNone");
   b.FontWeight=filter==label?FontWeights.SemiBold:FontWeights.Normal;
  }
  gallery.Children.Clear();
  foreach(Wall w in lib.Items){
   if(filter!="全部"&&w.Source!=filter)continue;
   if((w.Title+" "+Id(w)).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
   Button card;
   if(!tiles.TryGetValue(w,out card))tiles[w]=card=Tile(w);
   gallery.Children.Add(card);
   if(window.IsVisible&&gallery.Children.Count<=9)
    GalleryMotion.Enter(card,12,(gallery.Children.Count-1)*22);
  }
  var empty=Find<TextBlock>("Empty");
  empty.Visibility=gallery.Children.Count==0?Visibility.Visible:Visibility.Collapsed;
  empty.Text=lib.Items.Count==0?"未找到壁纸，请检查 Steam 库后刷新。":"没有匹配的壁纸，试试其他分类或关键词";
  Select(chosen??(gallery.Children.Count==0?null:(Wall)((Button)gallery.Children[0]).Tag));
  Resize();Find<ScrollViewer>("Scroll").ScrollToTop();
 }
 // Command-line launch is limited to the previously selected Steam project.
 public void ApplySaved(string workshopId){
  if(chosen==null||chosen.Project!=saved||chosen.Source!="创意工坊"||!workshopId.All(Char.IsDigit)||
     Path.GetFileName(Path.GetDirectoryName(chosen.Project))!=workshopId){
   Info("工坊 ID 与上次选择不匹配，请手动选择。");return;
  }
  Apply(true);
 }
 void Apply(bool explicitChoice=false){
  if(testing||chosen==null||player.Pending)return;
  if(!CanPlayDirect(chosen)&&Library.FindPlayer()==null){Info("请先运行 Wallpaper Engine（动态场景/网页壁纸需要它）。");return;}
  if(!explicitChoice&&chosen.Kind=="web"&&MessageBox.Show(window,"网页壁纸会由 Wallpaper Engine 运行网页脚本。确认信任这张壁纸吗？","网页壁纸",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  ClearGlass();player.Close();sampled=IntPtr.Zero;playing=chosen;saved=playing.Project;Save();SaveOptions();host=IntPtr.Zero;
  protect=Find<CheckBox>("Protect").IsChecked==true;player.Protect=protect;
  player.ApplyOptions(opts);
  discover=DateTime.MinValue;absent=DateTime.UtcNow;
  Find<Button>("Stop").IsEnabled=true;
  Find<TextBlock>("State").Text="正在加载";
  Info("");UpdateSelection();
  timer.Start();
  if(activeTab=="Gallery"&&Win.Muse()!=IntPtr.Zero)window.Hide();
  Tick();
 }
 void Stop(string message){
  timer.Stop();ClearGlass();player.Close();sampled=IntPtr.Zero;playing=null;host=IntPtr.Zero;
  checkedResume=true;Remember();
  Find<TextBlock>("State").Text="未启用";Find<Button>("Stop").IsEnabled=false;
  Find<Button>("Apply").IsEnabled=chosen!=null;Info(message);
  Find<System.Windows.Shapes.Ellipse>("Signal").Fill=ColorOf("#9396AF");
  UpdateSelection();
  if(!window.IsVisible||window.WindowState==WindowState.Minimized)Show();
 }
 void Tick(){
  if(playing==null)return;
  try{
   var now=DateTime.UtcNow;
   if(now>=discover){
    host=Win.Muse();discover=now.AddMilliseconds(600);
   }
   if(host!=IntPtr.Zero&&!Win.Visible(host))host=IntPtr.Zero;
   var state=Find<TextBlock>("State");
   if(host!=sampled){
    player.Suspend();sampled=IntPtr.Zero;
    if(host!=IntPtr.Zero){
     player.Color=protect?Underlay.Detect(host):0;
     if(player.Color<0){
      state.Text="识别底色";Info("请切回 Muse 并露出聊天背景，识别完成后自动应用。");
      timer.Interval=TimeSpan.FromMilliseconds(500);return;
     }
     sampled=host;
    }
   }
   if(host==IntPtr.Zero){
    if(player.Active)player.Tick(IntPtr.Zero,strength);
    if((now-absent).TotalSeconds>5&&player.Active&&!player.Pending)player.Close();
    state.Text="等待 Muse";
   }else{
    absent=now;
    if(!player.Active)player.Launch(playing,host);
    player.Tick(host,strength);
    if(!player.Pending&&(state.Text=="等待 Muse"||state.Text=="未启用"||state.Text=="正在加载"||state.Text=="识别底色")){Remember();if(state.Text=="识别底色")Info("");}
    state.Text=player.Pending?"正在加载":(protect?"文字保护":(player.UsingVideoStage?"GPU 视频":"标准模式"));
   }
   GlassStatus();
   var indicator=Find<System.Windows.Shapes.Ellipse>("Signal");
   indicator.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,host!=IntPtr.Zero&&!player.Pending?"ThemeAccent":"ThemeMuted");
   Find<Button>("Apply").IsEnabled=chosen!=null&&!player.Pending;
   timer.Interval=TimeSpan.FromMilliseconds(player.Pending?25:host==IntPtr.Zero?350:protect?35:55);
  }catch(Exception ex){Stop(ex.Message);}
 }
 public void Release(){
  motion.Stop();
  SaveGlass();quitting=true;saveTimer.Stop();SaveOptions();timer.Stop();player.Close();
 }
 public void ShowTuneForTest(){SwitchTab("Tune");}
 public void Test(){
  if(lib.Items.Count==0||gallery.Children.Count==0)throw new Exception("No items");
  var one=(Button)gallery.Children[0];one.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(chosen==null||player.Active||playing!=null)throw new Exception("Selection");
  File.AppendAllText("checks.txt",String.Format("Library {0}, workshop {1}, thumbnails {2}\n",lib.Items.Count,lib.Items.Count(w=>w.Source=="创意工坊"),lib.Items.Count(w=>w.Preview!=null)));
  if(gallery.Children.Count>1){
   Step(-1);
   if(chosen!=((Button)gallery.Children[gallery.Children.Count-1]).Tag)throw new Exception("Previous preview");
   Step(1);
   if(chosen!=one.Tag||playing!=null||player.Active)throw new Exception("Next preview");
  }
  if(Find<Button>("Expand").IsEnabled){
   Preview(true);
   if(Find<Image>("FullImage").Source==null||Find<Grid>("Workspace").IsEnabled)throw new Exception("Large preview");
   Preview(false);
  }
  Find<TextBox>("Search").Text=Guid.NewGuid().ToString();
  if(gallery.Children.Count!=0||Find<Button>("Next").IsEnabled)throw new Exception("Empty gallery");
  Find<Button>("ClearSearch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(gallery.Children.Count!=lib.Items.Count||chosen!=one.Tag)throw new Exception("Clear search");
  File.AppendAllText("checks.txt","PASS preview navigation, selection, empty results and clear search\n");
  var firstWs=lib.Items.FirstOrDefault(w=>w.Source=="创意工坊");
  if(firstWs!=null){
   var wsId=Path.GetFileName(Path.GetDirectoryName(firstWs.Project));
   Find<TextBox>("Search").Text=wsId;
   if(gallery.Children.Count<1)throw new Exception("Search failed");
  }
  Find<Slider>("Strength").Value=30;
  if(strength!=30||player.Active)throw new Exception("Unexpected activation");
  Find<Slider>("OptBlur").Value=8;
  Find<Slider>("OptBright").Value=130;
  Find<Slider>("OptContrast").Value=160;
  Find<Slider>("OptSat").Value=150;
  Find<Slider>("OptSpeed").Value=150;
  Find<Button>("FitContain").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Find<CheckBox>("OptFlipX").IsChecked=true;
  if(opts.Blur!=8||opts.Brightness!=130||opts.Contrast!=160||opts.Saturation!=150||Math.Abs(opts.Speed-1.5)>0.001||opts.Fit!="contain"||!opts.FlipX)
   throw new Exception("Option sliders failed");
  Find<Button>("ResetAll").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(opts.Blur!=0||opts.Brightness!=100||opts.Fit!="cover"||opts.FlipX||Math.Abs(opts.Speed-1.0)>0.001)
   throw new Exception("Option reset failed");
 }
}
}
