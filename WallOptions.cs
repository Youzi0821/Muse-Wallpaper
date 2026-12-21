using System;
using System.IO;
using System.Globalization;

namespace MuseWall {
public sealed class WallOptions {
 public int Blur=0;          // 0..30 px
 public int Brightness=100;  // 30..200 %
 public int Contrast=100;    // 30..200 %
 public int Saturation=100;  // 0..200 %
 public string Fit="cover";  // cover | contain | center | stretch
 public bool FlipX=false;
 public int PosX=50;         // 0..100 %
 public int PosY=50;         // 0..100 %
 public int Zoom=100;        // 50..200 %
 public int Transparency=0;  // 0..100 % (0 = fully opaque)
 public int Darken=0;        // 0..100 %
 public double Speed=1.0;    // 0.25..2.00 x

 public void ResetFilters(){
  Blur=0; Brightness=100; Contrast=100; Saturation=100;
 }
 public void ResetFraming(){
  Fit="cover"; FlipX=false; PosX=50; PosY=50; Zoom=100;
 }
 public void ResetOverlayAndSpeed(){
  Transparency=0; Darken=0; Speed=1.0;
 }
 public void ResetAll(){
  ResetFilters(); ResetFraming(); ResetOverlayAndSpeed();
 }
 public void Clamp(){
  Blur=ClampInt(Blur,0,30);
  Brightness=ClampInt(Brightness,30,200);
  Contrast=ClampInt(Contrast,30,200);
  Saturation=ClampInt(Saturation,0,200);
  if(Fit!="cover"&&Fit!="contain"&&Fit!="center"&&Fit!="stretch")Fit="cover";
  PosX=ClampInt(PosX,0,100);
  PosY=ClampInt(PosY,0,100);
  Zoom=ClampInt(Zoom,50,200);
  Transparency=ClampInt(Transparency,0,100);
  Darken=ClampInt(Darken,0,100);
  if(Double.IsNaN(Speed)||Double.IsInfinity(Speed))Speed=1.0;
  Speed=Math.Round(Math.Max(0.25,Math.Min(2.0,Speed)),2);
 }
 public WallOptions Clone(){
  return (WallOptions)MemberwiseClone();
 }
 public bool NeedsColorShader {
  get { return Brightness!=100||Contrast!=100||Saturation!=100; }
 }
 static int ClampInt(int v,int lo,int hi){return v<lo?lo:v>hi?hi:v;}

 public string Serialize(){
  Clamp();
  var inv=CultureInfo.InvariantCulture;
  return String.Join("\n",new[]{
   "blur="+Blur.ToString(inv),
   "brightness="+Brightness.ToString(inv),
   "contrast="+Contrast.ToString(inv),
   "saturation="+Saturation.ToString(inv),
   "fit="+Fit,
   "flipx="+(FlipX?"1":"0"),
   "posx="+PosX.ToString(inv),
   "posy="+PosY.ToString(inv),
   "zoom="+Zoom.ToString(inv),
   "transparency="+Transparency.ToString(inv),
   "darken="+Darken.ToString(inv),
   "speed="+Speed.ToString("0.00",inv)
  });
 }
 public static WallOptions Parse(string text){
  var o=new WallOptions();
  if(String.IsNullOrEmpty(text))return o;
  var inv=CultureInfo.InvariantCulture;
  foreach(var raw in text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   int eq=raw.IndexOf('=');
   if(eq<=0)continue;
   string k=raw.Substring(0,eq).Trim().ToLowerInvariant();
   string v=raw.Substring(eq+1).Trim();
   int iv; double dv;
   switch(k){
    case "blur": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Blur=iv; break;
    case "brightness": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Brightness=iv; break;
    case "contrast": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Contrast=iv; break;
    case "saturation": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Saturation=iv; break;
    case "fit": o.Fit=v.ToLowerInvariant(); break;
    case "flipx": o.FlipX=(v=="1"||String.Equals(v,"true",StringComparison.OrdinalIgnoreCase)); break;
    case "posx": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.PosX=iv; break;
    case "posy": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.PosY=iv; break;
    case "zoom": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Zoom=iv; break;
    case "transparency": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Transparency=iv; break;
    case "darken": if(Int32.TryParse(v,NumberStyles.Integer,inv,out iv))o.Darken=iv; break;
    case "speed": if(Double.TryParse(v,NumberStyles.Float,inv,out dv))o.Speed=dv; break;
   }
  }
  o.Clamp();
  return o;
 }
 public static WallOptions LoadFile(string path){
  try{
   if(File.Exists(path))return Parse(File.ReadAllText(path));
  }catch{}
  return new WallOptions();
 }
 public void SaveFile(string path){
  try{
   var dir=Path.GetDirectoryName(path);
   if(!String.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
   File.WriteAllText(path,Serialize());
  }catch{}
 }
}
}
