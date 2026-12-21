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
class Panel {
 readonly Library lib=new Library();
 readonly Player player=new Player();
 readonly Window window;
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
 string filter="创意工坊",saved="";
 Wall chosen,playing;
 IntPtr host=IntPtr.Zero, sampled=IntPtr.Zero;
 DateTime discover,absent;
 bool quitting,testing,protect,integrated,checkedResume,syncingUi,onTuneTab;
 int strength=21;

 static bool CanPlayDirect(Wall w){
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
 void Info(string value){Find<TextBlock>("Info").Text=value;}

 public Panel(bool test,bool embedded=false){
  integrated=embedded;
  testing=test;
  opts=testing?new WallOptions():(File.Exists(resumeOptionsPath)?WallOptions.LoadFile(resumeOptionsPath):WallOptions.LoadFile(optionsPath));
  player.ApplyOptions(opts);
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))window=(Window)XamlReader.Load(s);
  if(integrated){
   window.Title="Muse · 壁纸设置";
   Find<TextBlock>("Info").Text="关闭面板后静默运行（不占系统托盘），单击 Q 版人物打开设置，滚轮缩放，右键选择大小。文字保护仅在本机内存中运行，不保存、不上传。";
  }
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
  foreach(var label in new[]{"创意工坊","本地制作","内置","全部"}){
   var btn=new Button{Tag=label,Padding=new Thickness(11,7,11,7),Margin=new Thickness(0,0,5,0)};
   btn.Click+=(s,e)=>{filter=(string)btn.Tag;Render();};
   filters.Add(btn);Find<StackPanel>("Filters").Children.Add(btn);
  }
  Find<Button>("TabGallery").Click+=(s,e)=>SwitchTab(false);
  Find<Button>("TabTune").Click+=(s,e)=>SwitchTab(true);
  Find<Button>("Refresh").Click+=(s,e)=>Reload();
  Find<Button>("Apply").Click+=(s,e)=>Apply();
  Find<Button>("Stop").Click+=(s,e)=>Stop("已恢复 Muse 原始外观。");
  Find<Button>("Exit").Click+=(s,e)=>{quitting=true;window.Close();};
  Find<TextBox>("Search").TextChanged+=(s,e)=>Render();
  Find<ScrollViewer>("Scroll").SizeChanged+=(s,e)=>Resize();
  saveTimer.Interval=TimeSpan.FromMilliseconds(200);
  saveTimer.Tick+=(s,e)=>{saveTimer.Stop();SaveOptions();};
  WireOptions();
  SyncOptionsToUi();
  SwitchTab(false);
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

 void SwitchTab(bool tune){
  onTuneTab=tune;
  Find<Grid>("GalleryView").Visibility=tune?Visibility.Collapsed:Visibility.Visible;
  Find<ScrollViewer>("TuneView").Visibility=tune?Visibility.Visible:Visibility.Collapsed;
  var bg=Find<Button>("TabGallery");
  var bt=Find<Button>("TabTune");
  bg.Background=tune?Brushes.Transparent:ColorOf("#5A5FE0");
  bg.Foreground=ColorOf(tune?"#4B4D61":"#FFFFFF");
  bt.Background=tune?ColorOf("#5A5FE0"):Brushes.Transparent;
  bt.Foreground=ColorOf(tune?"#FFFFFF":"#4B4D61");
  UpdateTuneHint();
 }

 void UpdateTuneHint(){
  var target=playing??chosen;
  var hint=Find<TextBlock>("TuneHint");
  if(target!=null&&!CanPlayDirect(target)){
   hint.Text="当前壁纸为「"+Kind(target)+"」模式（由 Wallpaper Engine 渲染）：壁纸强度、壁纸透明度与暗化实时生效；滤镜、构图与播放速度对视频壁纸实时生效。";
  }else{
   hint.Text="所有参数实时生效；视频壁纸通过 GPU 着色器支持全部滤镜、构图与播放速度调节，双击任意参数名称可单独复位。";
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
  Find<Button>("ResetAll").Click+=(s,e)=>{opts.ResetAll();SyncOptionsToUi();OnOptionChanged();};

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
   b.Background=ColorOf(on?"#EEF0FF":"#F4F5FA");
   b.BorderBrush=ColorOf(on?"#5A5FE0":"#DFE1EE");
   b.Foreground=ColorOf(on?"#4449C7":"#4B4D61");
   b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
  }
  int spPct=(int)Math.Round(opts.Speed*100.0);
  foreach(var b in speedButtons){
   int tagPct;
   bool on=Int32.TryParse(Convert.ToString(b.Tag),out tagPct)&&tagPct==spPct;
   b.Background=ColorOf(on?"#5A5FE0":"#F1F2F9");
   b.Foreground=ColorOf(on?"#FFFFFF":"#52556B");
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
  lib.Refresh();chosen=lib.Items.FirstOrDefault(w=>w.Project==selection);
  if(!lib.Items.Any(w=>w.Source==filter))filter="全部";
  if(playing==null&&!integrated)Info(lib.Player==null?"提示：视频壁纸支持内置 GPU 直接播放；动态场景/网页壁纸需运行 Wallpaper Engine。":"关闭面板后静默运行（不占系统托盘），单击 Q 版人物打开设置，滚轮缩放，右键选择大小。文字保护仅在本机内存中运行，不保存、不上传。");
  Render();
 }
 void Resize(){
  var available=Find<ScrollViewer>("Scroll").ActualWidth-22;
  int cols=Math.Max(2,(int)(available/245));
  gallery.ItemWidth=Math.Max(200,Math.Floor(available/cols));
  gallery.ItemHeight=Math.Round((gallery.ItemWidth-18)*0.52)+78;
 }
 void Select(Wall w){
  chosen=w;
  Find<TextBlock>("Selected").Text=w==null?"选择一张壁纸":w.Title;
  Find<Button>("Apply").IsEnabled=w!=null&&!player.Pending;
  foreach(Button card in gallery.Children){
   var bd=(Border)card.Content;
   bd.BorderBrush=ColorOf(card.Tag==chosen?"#5A5FE0":"#E1E2EC");
   bd.Background=ColorOf(card.Tag==chosen?"#EEF0FF":"#FFFFFF");
  }
  UpdateTuneHint();
 }
 void Render(){
  var q=Find<TextBox>("Search").Text.Trim();
  Find<TextBlock>("Hint").Visibility=q==""?Visibility.Visible:Visibility.Collapsed;
  foreach(var b in filters){
   var label=(string)b.Tag;
   b.Content=label+"  "+lib.Items.Count(w=>label=="全部"||w.Source==label);
   b.Foreground=ColorOf(filter==label?"#FFFFFF":"#605C56");
   b.Background=ColorOf(filter==label?"#36342F":"#F7F6F2");
  }
  gallery.Children.Clear();
  foreach(Wall w in lib.Items){
   if(filter!="全部"&&w.Source!=filter)continue;
   var id=Path.GetFileName(Path.GetDirectoryName(w.Project));
   if((w.Title+" "+id).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
   var grid=new Grid();
   grid.RowDefinitions.Add(new RowDefinition());
   grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(59)});
   var photo=new Border{Background=ColorOf("#DDD7CC"),CornerRadius=new CornerRadius(8,8,0,0)};
   if(w.Preview!=null)try{
    var pic=new BitmapImage();pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;
    pic.DecodePixelWidth=430;pic.UriSource=new Uri(w.Preview);pic.EndInit();pic.Freeze();
    photo.Background=new ImageBrush(pic){Stretch=Stretch.UniformToFill};
   }catch{}
   grid.Children.Add(photo);
   var text=new StackPanel{Margin=new Thickness(12,7,12,5)};
   Grid.SetRow(text,1);grid.Children.Add(text);
   text.Children.Add(new TextBlock{Text=w.Title,FontSize=13,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
   text.Children.Add(new TextBlock{Text=Kind(w)+"   ·   "+(w.Source=="创意工坊"?id:w.Source),FontSize=11,Foreground=ColorOf("#82776C"),Margin=new Thickness(0,4,0,0)});
   var border=new Border{Child=grid,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(2)};
   var card=new Button{Tag=w,Content=border,ToolTip=w.Title,Padding=new Thickness(0),Margin=new Thickness(6),Background=Brushes.Transparent};
   card.SizeChanged+=(s,e)=>{border.Width=Math.Max(1,e.NewSize.Width);border.Height=Math.Max(1,e.NewSize.Height);};
   card.Click+=(s,e)=>Select(w);
   gallery.Children.Add(card);
  }
  var empty=Find<TextBlock>("Empty");
  empty.Visibility=gallery.Children.Count==0?Visibility.Visible:Visibility.Collapsed;
  empty.Text=lib.Items.Count==0?"没有找到壁纸，请检查 Steam 库后刷新。":"没有匹配的壁纸";
  Select(chosen);Resize();Find<ScrollViewer>("Scroll").ScrollToTop();
 }
 // Command-line launch is limited to the previously selected Steam project.
 public void ApplySaved(string workshopId){
  if(chosen==null||chosen.Source!="创意工坊"||!workshopId.All(Char.IsDigit)||
     Path.GetFileName(Path.GetDirectoryName(chosen.Project))!=workshopId){
   Info("工坊 ID 与上次选择不匹配，请手动选择。");return;
  }
  Apply(true);
 }
 void Apply(bool explicitChoice=false){
  if(testing||chosen==null||player.Pending)return;
  if(!CanPlayDirect(chosen)&&Library.FindPlayer()==null){Info("请先运行 Wallpaper Engine（动态场景/网页壁纸需要它）。");return;}
  if(!explicitChoice&&chosen.Kind=="web"&&MessageBox.Show(window,"网页壁纸会由 Wallpaper Engine 运行网页脚本。确认信任这张壁纸吗？","网页壁纸",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  player.Close();sampled=IntPtr.Zero;playing=chosen;saved=playing.Project;Save();SaveOptions();host=IntPtr.Zero;
  protect=Find<CheckBox>("Protect").IsChecked==true;player.Protect=protect;
  player.ApplyOptions(opts);
  discover=DateTime.MinValue;absent=DateTime.UtcNow;
  Find<Button>("Stop").IsEnabled=true;
  UpdateTuneHint();
  timer.Start();
  if(!onTuneTab&&Win.Muse()!=IntPtr.Zero)window.Hide();
  Tick();
 }
 void Stop(string message){
  timer.Stop();player.Close();sampled=IntPtr.Zero;playing=null;host=IntPtr.Zero;
  checkedResume=true;Remember();
  Find<TextBlock>("State").Text="未启用";Find<Button>("Stop").IsEnabled=false;
  Find<Button>("Apply").IsEnabled=chosen!=null;Info(message);
  UpdateTuneHint();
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
    state.Text="等待 Muse";Info("请打开或还原 Muse 主窗口，壁纸会自动跟随。");
   }else{
    absent=now;
    if(!player.Active)player.Launch(playing,host);
    player.Tick(host,strength);
    if(!player.Pending&&!state.Text.StartsWith("底层"))Remember();
    state.Text=player.Pending?"正在加载":(protect?"底层 · 文字保护":(player.UsingVideoStage?"底层 · GPU视频":"底层 · 标准"));
    Info("当前："+playing.Title+"   ·   切到「画面调节」可实时调节滤镜、构图、暗化与播放速度。");
   }
   Find<Button>("Apply").IsEnabled=chosen!=null&&!player.Pending;
   timer.Interval=TimeSpan.FromMilliseconds(player.Pending?25:host==IntPtr.Zero?350:protect?35:55);
  }catch(Exception ex){Stop(ex.Message);}
 }
 public void Release(){
  quitting=true;saveTimer.Stop();SaveOptions();timer.Stop();player.Close();
 }
 public void ShowTuneForTest(){SwitchTab(true);}
 public void Test(){
  if(lib.Items.Count==0||gallery.Children.Count==0)throw new Exception("No items");
  var one=(Button)gallery.Children[0];one.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(chosen==null||player.Active||playing!=null)throw new Exception("Selection");
  File.AppendAllText("checks.txt",String.Format("Library {0}, workshop {1}, thumbnails {2}\n",lib.Items.Count,gallery.Children.Count,lib.Items.Count(w=>w.Preview!=null)));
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
