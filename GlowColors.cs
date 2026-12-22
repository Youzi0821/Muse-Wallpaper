using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;

namespace MuseWall {
internal sealed class GlowPalette {
 public static readonly GlowPalette[] All={
  new GlowPalette("dusk","落日霞光","FFF0B1 FFAA5B FF6493 DA91FF 9992F6"),
  new GlowPalette("tide","深海潮汐","D8FFFF 57E8FF 479AFF 6171FF 8159ED"),
  new GlowPalette("jade","薄荷极光","E4FFCB 91FFB4 32E9C2 37D4F3 4087CC"),
  new GlowPalette("iris","星云紫","F8EDFF D9B6FF AD78FF 856AFF 587BEA"),
  new GlowPalette("rose","樱花粉","FFF2F7 FFA9C9 FF709F EB71C0 CA77EE"),
  new GlowPalette("honey","琥珀金","FFFBD2 FFE586 FFB84C FF8A39 E65D3C"),
  new GlowPalette("ice","月光银","FFFFFF E6F4FF BFD6EF A7B8D5 8294B3"),
  new GlowPalette("prism","幻彩霓虹","FEFFC6 67FFCE 50C4FF BB7BFF FF65B5")
 };
 public readonly string Id,Name;
 readonly Color[] colors;
 GlowPalette(string id,string name,string hex){
  Id=id;Name=name;
  colors=Array.ConvertAll(hex.Split(' '),v=>(Color)ColorConverter.ConvertFromString("#"+v));
 }
 public Color Tint(int i,byte a=255){var c=colors[i];c.A=a;return c;}
 public LinearGradientBrush Strip(double angle){
  var brush=new LinearGradientBrush(Tint(1),Tint(4),angle);
  brush.GradientStops.Add(new GradientStop(Tint(2),.4));
  brush.GradientStops.Add(new GradientStop(Tint(3),.75));
  return brush;
 }
 public void Rim(GradientStopCollection stops){
  stops.Clear();
  stops.Add(new GradientStop(Tint(0),0));
  stops.Add(new GradientStop(Tint(1),.11));
  stops.Add(new GradientStop(Tint(2),.34));
  stops.Add(new GradientStop(Tint(3,220),.63));
  stops.Add(new GradientStop(Tint(4,106),1));
 }
 public static GlowPalette Lookup(string id){return Array.Find(All,x=>x.Id==id)??All[0];}
}

partial class Panel {
 readonly string colorsPath=Path.Combine(DesktopDock.Data,"glow-colors.txt");
 public GlowPalette ColorsChoice {get;private set;}
 public event Action ColorsChanged;
 Color ThemeBase;
 // Legacy files store sidebar,input,linked. Keep the sidebar as the unified theme.
 static GlowPalette ParseTheme(string text){return GlowPalette.Lookup(text.Trim().Split(',')[0]);}
 static Color Mix(Color a,Color b,double amount){
  return Color.FromRgb((byte)(a.R+(b.R-a.R)*amount),(byte)(a.G+(b.G-a.G)*amount),(byte)(a.B+(b.B-a.B)*amount));
 }
 void ApplyTheme(){
  var p=ColorsChoice;
  Color hue=p.Id=="dusk"?Mix(p.Tint(1),p.Tint(2),.4):
   p.Id=="prism"?Mix(p.Tint(2),p.Tint(3),.65):p.Tint(2);
  Color accent=Mix(hue,Colors.White,.34);
  Func<int,double,Color> tone=(n,t)=>Mix(Color.FromRgb((byte)n,(byte)n,(byte)(n+4)),hue,t);
  ThemeBase=tone(12,.065);
  var res=window.Resources;
  Action<string,Color> brush=(name,c)=>{
   var b=new SolidColorBrush(c);b.Freeze();res["Theme"+name]=b;
  };
  brush("Base",ThemeBase);
  brush("Footer",tone(17,.085));
  brush("Surface",tone(20,.10));
  brush("Button",tone(30,.12));
  brush("Border",tone(37,.15));
  brush("Track",tone(59,.17));
  brush("Tint",tone(27,.23));
  brush("Accent",accent);
  brush("Strong",p.Tint(3));
  brush("Light",Mix(hue,Colors.White,.62));
  brush("Ink",tone(12,.08));
  brush("Muted",tone(176,.10));
  brush("None",Colors.Transparent);
  res["ThemeHero"]=tone(22,.21);
  res["ThemeFade"]=Mix(tone(20,.11),p.Tint(4),.08);
  res["ThemeDeep"]=tone(16,.085);
  var veil=tone(18,.12);
  veil.A=119;res["ThemeMist"]=veil;
  veil.A=3;res["ThemeClear"]=veil;
  if(new System.Windows.Interop.WindowInteropHelper(window).Handle!=IntPtr.Zero)DarkCaption();
 }
 void SetupColors(){
  ColorsChoice=GlowPalette.All[0];
  if(!testing&&File.Exists(colorsPath)){
   try{ColorsChoice=ParseTheme(File.ReadAllText(colorsPath));}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  var grid=Find<UniformGrid>("ThemeChoices");
  foreach(var p in GlowPalette.All){
   var stack=new StackPanel();
   stack.Children.Add(new Border{Width=118,Height=27,CornerRadius=new CornerRadius(7),Background=p.Strip(0)});
   var label=new DockPanel{Margin=new Thickness(0,12,0,0)};
   var check=new TextBlock{Text="✓",FontFamily=new FontFamily("Segoe UI Symbol"),FontSize=14,Foreground=new SolidColorBrush(p.Tint(1))};
   DockPanel.SetDock(check,Dock.Right);
   label.Children.Add(check);
   label.Children.Add(new TextBlock{Text=p.Name,FontSize=13,FontWeight=FontWeights.SemiBold});
   stack.Children.Add(label);
   var button=new Button{Content=stack,Tag=p,Margin=new Thickness(6),BorderThickness=new Thickness(1),Padding=new Thickness(0,16,0,14)};
   AutomationProperties.SetName(button,p.Name);
   button.Click+=(s,e)=>ChooseTheme(p);
   grid.Children.Add(button);
  }
  Find<Button>("DefaultColors").Click+=(s,e)=>ChooseTheme(GlowPalette.All[0]);
  ApplyTheme();
  RefreshColors();
 }
 void ChooseTheme(GlowPalette p){
  ColorsChoice=p;
  ApplyTheme();
  string status="已保存到本机";
  if(!testing){
   try{Directory.CreateDirectory(DesktopDock.Data);File.WriteAllText(colorsPath,p.Id+","+p.Id+",1");}
   catch(IOException){status="无法写入配置，仅本次生效";}
   catch(UnauthorizedAccessException){status="无法写入配置，仅本次生效";}
  }
  Find<TextBlock>("ColorStatus").Text=status;
  RefreshColors();
  if(ColorsChanged!=null)ColorsChanged();
 }
 void RefreshColors(){
  var p=ColorsChoice;
  foreach(Button b in Find<UniformGrid>("ThemeChoices").Children){
   bool active=b.Tag==p;
   b.SetResourceReference(Control.BorderBrushProperty,active?"ThemeAccent":"ThemeBorder");
   b.SetResourceReference(Control.BackgroundProperty,active?"ThemeTint":"ThemeSurface");
   b.SetResourceReference(Control.ForegroundProperty,active?"ThemeLight":"ThemeMuted");
   var label=(DockPanel)((StackPanel)b.Content).Children[1];
   label.Children[0].Visibility=active?Visibility.Visible:Visibility.Hidden;
   AutomationProperties.SetItemStatus(b,active?"已选择":"");
  }
  SidebarGlow.Paint(Find<Grid>("SampleSide"),new TranslateTransform(),p);
  var host=Find<Grid>("SampleInput");
  host.Children.Clear();
  if(Find<ScrollViewer>("ColorsView").Visibility==Visibility.Visible)
   host.Children.Add(new InputGlow.Rim(9,1,p));
 }
 public void TestColors(){
  if(!testing)throw new InvalidOperationException();
  Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  click(Find<Button>("TabColors"));
  var grid=Find<UniformGrid>("ThemeChoices");
  Action<bool,string> check=(ok,label)=>{
   if(!ok)throw new Exception(label);
   File.AppendAllText("checks.txt","PASS "+label+"\n");
  };
  check(activeTab=="Colors"&&grid.Children.Count==8,"single palette picker");
  check(ParseTheme("jade,rose,0")==GlowPalette.All[2]&&ParseTheme("invalid")==GlowPalette.All[0],"legacy and unknown themes");
  foreach(Button b in grid.Children){
   click(b);
   var p=(GlowPalette)b.Tag;
   check(ColorsChoice==p&&((Grid)window.Content).Background==window.Resources["ThemeBase"]&&Find<Button>("Apply").Background==window.Resources["ThemeAccent"]&&
    Find<Border>("WallFooter").Background==window.Resources["ThemeFooter"]&&
    ((SolidColorBrush)window.Background).Color==ThemeBase&&Find<Grid>("SampleInput").Children.Count==1,"panel and glow theme "+p.Id);
  }
  click(Find<Button>("DefaultColors"));
  check(ColorsChoice==GlowPalette.All[0],"theme reset");
  click((Button)grid.Children[1]);
 }
}
}
