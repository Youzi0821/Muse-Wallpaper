using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Diagnostics;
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
 readonly DispatcherTimer timer=new DispatcherTimer();
 readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MuseWallpaper","choice.txt");
 string filter="创意工坊",saved="";
 Wall chosen,playing;
 IntPtr host=IntPtr.Zero, sampled=IntPtr.Zero;
 DateTime discover,absent;
 bool quitting,testing,protect,integrated,checkedResume;
 readonly string resumePath=Path.Combine(DesktopDock.Data,"enabled.txt");
 public void ResumeWhenReady(){
  if(testing||checkedResume||playing!=null||!File.Exists(resumePath))return;
  if(Library.FindPlayer()==null)return;
  checkedResume=true;
  string[] lines=File.ReadAllLines(resumePath);
  if(lines.Length<1)return;
  var last=lib.Items.FirstOrDefault(w=>String.Equals(w.Project,lines[0],StringComparison.OrdinalIgnoreCase));
  if(last==null)return;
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
  }catch(Exception ex){Info(ex.Message);}
 }
 int strength=21;
 public Window Window {get{return window;}}
 T Find<T>(string name) where T:FrameworkElement{return (T)window.FindName(name);}
 static Brush ColorOf(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
 static string Kind(Wall w){return w.Kind=="scene"?"动态场景":w.Kind=="web"?"网页":"视频";}
 void Info(string value){Find<TextBlock>("Info").Text=value;}
 public Panel(bool test,bool embedded=false){
  integrated=embedded;
  testing=test;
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
  Find<Button>("Refresh").Click+=(s,e)=>Reload();
  Find<Button>("Apply").Click+=(s,e)=>Apply();
  Find<Button>("Stop").Click+=(s,e)=>Stop("已恢复 Muse 原始外观。");
  Find<Button>("Exit").Click+=(s,e)=>{quitting=true;window.Close();};
  Find<TextBox>("Search").TextChanged+=(s,e)=>Render();
  Find<ScrollViewer>("Scroll").SizeChanged+=(s,e)=>Resize();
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
   Save();timer.Stop();player.Close();
  };
  window.StateChanged+=(s,e)=>{if(window.WindowState==WindowState.Minimized&&playing!=null)window.Hide();};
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
  if(playing==null&&!integrated)Info(lib.Player==null?"请先运行 Wallpaper Engine，再刷新壁纸库。":"关闭面板后静默运行（不占系统托盘），单击 Q 版人物打开设置，滚轮缩放，右键选择大小。文字保护仅在本机内存中运行，不保存、不上传。");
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
  if(Library.FindPlayer()==null){Info("请先运行 Wallpaper Engine。");return;}
  if(!explicitChoice&&chosen.Kind=="web"&&MessageBox.Show(window,"网页壁纸会由 Wallpaper Engine 运行网页脚本。确认信任这张壁纸吗？","网页壁纸",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  player.Close();sampled=IntPtr.Zero;playing=chosen;saved=playing.Project;Save();host=IntPtr.Zero;
  protect=Find<CheckBox>("Protect").IsChecked==true;player.Protect=protect;
  discover=DateTime.MinValue;absent=DateTime.UtcNow;
  Find<Button>("Stop").IsEnabled=true;
  timer.Start();
  if(Win.Muse()!=IntPtr.Zero)window.Hide();
  Tick();
 }
 void Stop(string message){
  timer.Stop();player.Close();sampled=IntPtr.Zero;playing=null;host=IntPtr.Zero;
  checkedResume=true;Remember();
  Find<TextBlock>("State").Text="未启用";Find<Button>("Stop").IsEnabled=false;
  Find<Button>("Apply").IsEnabled=chosen!=null;Info(message);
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
    if(!player.Pending&&state.Text!="底层 · 文字保护"&&state.Text!="底层 · 标准")Remember();
    state.Text=player.Pending?"正在加载":protect?"底层 · 文字保护":"底层 · 标准";
    Info("当前："+playing.Title+"   ·   关闭面板后静默运行（无托盘图标），点右下角「壁纸」打开设置，点「恢复默认」停止。");
   }
   Find<Button>("Apply").IsEnabled=chosen!=null&&!player.Pending;
   timer.Interval=TimeSpan.FromMilliseconds(player.Pending?25:host==IntPtr.Zero?350:protect?35:55);
  }catch(Exception ex){Stop(ex.Message);}
 }
 public void Release(){
  quitting=true;timer.Stop();player.Close();
 }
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
 }
}
}
