using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;

namespace MuseWall {
internal sealed class Quotes {
 internal static readonly string[] Builtin={
  "今天的灵感，先从一句话开始吧。",
  "耳朵竖好啦，你说，我听着呢。",
  "刚刚那颗星星，好像是冲你眨的眼。",
  "要不要伸个懒腰？我陪你一起。",
  "我在这里，替你守着这点小小的灵感。",
  "猜猜看，我把一颗糖藏在哪只袖子里了？",
  "桌角这块位置，晒得到想象中的太阳。",
  "给你留了个靠窗的座位，风刚刚好。",
  "写到一半的句子，也可以先去喝口水呀。",
  "悄悄把今天的好运塞进你口袋里啦。",
  "我的尾巴刚才偷偷画了一个问号。",
  "眨眨眼，看看窗外最远的那朵云吧。",
  "想不出开头的话，我们从中间讲起？",
  "我可以帮你保管一个还没想好的故事。",
  "嘘，灵感好像在敲门。",
  "摸摸头的话，我会忍不住摇尾巴的。",
  "路过你的小角落，顺手留一朵花。",
  "如果今天有配乐，你会选哪首歌？",
  "我练了一下挥手，刚刚有看到吗？",
  "有点累就歇一会儿，我帮你看着这里。",
  "慢慢来，我的小短腿正好跟得上。",
  "给今天取个名字吧，会叫什么呢？",
  "把肩膀放松一点点，好啦，就这样。",
  "你忙你的，我在旁边数星星。"
 };
 internal bool Enabled=true;
 internal double Seconds=300;
 internal string[] Lines=Builtin;
 readonly Random random=new Random();
 string last;
 int[] order=new int[0];
 int remaining;
 internal string Next(){
  if(remaining==0){
   order=Enumerable.Range(0,Lines.Length).ToArray();
   remaining=order.Length;
   for(int i=remaining-1;i>0;i--){
    int j=random.Next(i+1),tmp=order[i];order[i]=order[j];order[j]=tmp;
   }
   if(remaining>1&&Lines[order[remaining-1]]==last){
    int tmp=order[0];order[0]=order[remaining-1];order[remaining-1]=tmp;
   }
  }
  return last=Lines[order[--remaining]];
 }
 internal static double Interval(string text,int unit){
  double n;
  if(!double.TryParse(text.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n))
   throw new FormatException("请输入数字，例如 1.5 分钟。");
  double seconds=Math.Round(n*(unit==2?3600:unit==1?60:1),3);
  if(!(seconds>=10&&seconds<=86400))throw new FormatException("间隔应在 10 秒至 24 小时之间。");
  return seconds;
 }
 internal static string[] Parse(string text){
  var lines=text.Split('\r','\n').Select(s=>s.Trim()).Where(s=>s.Length>0).Distinct().ToArray();
  if(lines.Length==0)throw new FormatException("请至少保留一句语录。");
  if(lines.Length>1000)throw new FormatException("最多可保存 1000 句语录。");
  for(int i=0;i<lines.Length;i++)
   if(lines[i].Length>48)throw new FormatException("第 "+(i+1)+" 句太长了，请缩短到 48 字以内。");
  return lines;
 }
 internal static Quotes Load(string path){
  try{
   if(!File.Exists(path)||new FileInfo(path).Length>256*1024)return new Quotes();
   var rows=File.ReadAllLines(path);
   var q=new Quotes{Enabled=rows[0]!="0",Seconds=Interval(rows[1],0)};
   if(rows.Length>2)q.Lines=Parse(string.Join("\n",rows.Skip(2)));
   return q;
  }catch(Exception){return new Quotes();}
 }
 internal void Save(string path){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var rows=new[]{Enabled?"1":"0",Seconds.ToString(CultureInfo.InvariantCulture)};
  var tmp=path+".tmp";
  File.WriteAllLines(tmp,Lines.SequenceEqual(Builtin)?rows:rows.Concat(Lines));
  if(File.Exists(path))File.Replace(tmp,path,null);
  else File.Move(tmp,path);
 }
 internal Window Editor(string path){
  Window w;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Quotes.xaml"))
   w=(Window)XamlReader.Load(stream);
  var enable=(CheckBox)w.FindName("Auto");
  var number=(TextBox)w.FindName("Interval");
  var unit=(ComboBox)w.FindName("Unit");
  var lines=(TextBox)w.FindName("Lines");
  var error=(TextBlock)w.FindName("Error");
  enable.IsChecked=Enabled;
  int factor=Seconds%3600==0?3600:Seconds%60==0?60:1;
  unit.SelectedIndex=factor==3600?2:factor==60?1:0;
  number.Text=(Seconds/factor).ToString(CultureInfo.InvariantCulture);
  lines.Text=string.Join(Environment.NewLine,Lines);
  foreach(Button b in ((StackPanel)w.FindName("Presets")).Children)
   b.Click+=(s,e)=>{number.Text=(string)b.Tag;unit.SelectedIndex=1;};
  ((Button)w.FindName("Restore")).Click+=(s,e)=>{
   lines.Text=string.Join(Environment.NewLine,Builtin);
   error.Text="";
  };
  ((Button)w.FindName("Save")).Click+=(s,e)=>{
   try{
    var next=new Quotes{Enabled=enable.IsChecked==true,Seconds=Interval(number.Text,unit.SelectedIndex),Lines=Parse(lines.Text)};
    next.Save(path);
    Enabled=next.Enabled;Seconds=next.Seconds;Lines=next.Lines;remaining=0;
    w.DialogResult=true;
   }catch(FormatException ex){error.Text=ex.Message;}
    catch(Exception){error.Text="无法保存，请检查配置目录的写入权限。";}
  };
  return w;
 }
}

// Time is monotonic. Never replay missed quotes after sleep, hiding or dragging.
internal sealed class QuoteClock {
 double due,last,until;
 bool first=true;
 public void Pause(){due=until=0;}
 public bool Showing {get{return until>0;}}
 public bool Tick(double now,Quotes q,bool idle,bool manual){
  if(now-last>5)Pause();
  last=now;
  if(now>=until)until=0;
  if(!idle)due=0;
  else if(due==0)due=now+(first?5:q.Seconds);
  if(!manual&&(!q.Enabled||!idle||now<due))return false;
  first=false;
  due=now+q.Seconds;
  until=now+5;
  return true;
 }
}
}
