using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MuseWall {
public class Wall {
 public string Title, Source, Kind, Project, Preview, VideoFile;
 public bool HasFill;
 public override string ToString(){return Title;}
}
public class Library {
 public string Player;
 public List<Wall> Items = new List<Wall>();
 public static string FindPlayer(){
  foreach(string proc in new[]{"wallpaper64","wallpaper32"}){
   foreach(var p in Process.GetProcessesByName(proc)){
    try { using(p) { var file=p.MainModule.FileName;
     if(String.Equals(Path.GetFileName(Path.GetDirectoryName(file)),"wallpaper_engine",StringComparison.OrdinalIgnoreCase))return file;
    }}catch{}
   }
  }
  return null;
 }
 static string Field(Dictionary<string,object> dict,string key){
  object value;
  return dict.TryGetValue(key,out value) ? Convert.ToString(value) : "";
 }
 static string SafePreview(string folder,string relative){
  if(String.IsNullOrWhiteSpace(relative)||relative.IndexOf(':')>=0||Path.IsPathRooted(relative))return null;
  var path=Path.GetFullPath(Path.Combine(folder,relative));
  if(!path.StartsWith(Path.GetFullPath(folder)+"\\",StringComparison.OrdinalIgnoreCase))return null;
  if(!new[]{".jpg",".png",".jpeg",".bmp",".gif"}.Contains(Path.GetExtension(path).ToLowerInvariant()))return null;
  if(!File.Exists(path)||new FileInfo(path).Length>32000000)return null;
  return path;
 }
 static string SafeVideo(string folder,string relative){
  if(String.IsNullOrWhiteSpace(relative)||relative.IndexOf(':')>=0||Path.IsPathRooted(relative))return null;
  var path=Path.GetFullPath(Path.Combine(folder,relative));
  if(!path.StartsWith(Path.GetFullPath(folder)+"\\",StringComparison.OrdinalIgnoreCase))return null;
  if(!new[]{".mp4",".m4v",".mov",".wmv",".avi",".mkv",".webm"}.Contains(Path.GetExtension(path).ToLowerInvariant()))return null;
  if(!File.Exists(path))return null;
  return path;
 }
 void Scan(string dir,string source){
  if(!Directory.Exists(dir))return;
  string[] folders;
  try{folders=Directory.GetDirectories(dir);}catch{return;}
  foreach(var folder in folders.OrderByDescending(x=>x)){
   try{
    var file=Path.Combine(folder,"project.json");
    if(!File.Exists(file)||new FileInfo(file).Length>8000000)continue;
    var j=new JavaScriptSerializer{MaxJsonLength=8000000}.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
    string type=Field(j,"type").ToLowerInvariant(),title=Field(j,"title").Trim();
    if(type!="video"&&type!="scene"&&type!="web")continue;
    if(title==""||title.StartsWith("loc_"))title=Path.GetFileName(folder);
    var preview=SafePreview(folder,Field(j,"preview"));
    if(preview==null)foreach(string ext in new[]{"jpg","png","gif"}){
     preview=SafePreview(folder,"preview."+ext);if(preview!=null)break;
    }
    bool hasFill=false;
    try{
     var gen=j["general"] as Dictionary<string,object>;
     var props=gen!=null&&gen.ContainsKey("properties")?gen["properties"] as Dictionary<string,object>:null;
     var fp=props!=null&&props.ContainsKey("fill")?props["fill"] as Dictionary<string,object>:null;
     if(fp!=null&&String.Equals(Field(fp,"type"),"bool",StringComparison.OrdinalIgnoreCase))hasFill=true;
    }catch{}
    var videoFile=type=="video"?SafeVideo(folder,Field(j,"file")):null;
    if(!Items.Any(w=>String.Equals(w.Project,file,StringComparison.OrdinalIgnoreCase)))
      Items.Add(new Wall{Title=title,Kind=type,Project=file,Preview=preview,VideoFile=videoFile,Source=source,HasFill=hasFill});
   }catch(Exception ex){Debug.WriteLine(ex.Message);}
  }
 }
 public void Refresh(){
  Items.Clear();Player=FindPlayer();
  var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  if(Player!=null)roots.Add(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Player),@"..\..\..")));
  var steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
  if(!String.IsNullOrEmpty(steam)){
   steam=Path.GetFullPath(steam); roots.Add(steam);
   var vdf=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
   if(File.Exists(vdf))foreach(var line in File.ReadLines(vdf)){
    var parts=line.Split('"');
    if(parts.Length>3&&parts[1]=="path"&&Path.IsPathRooted(parts[3]))roots.Add(parts[3].Replace(@"\\",@"\")); 
   }
  }
  foreach(var root in roots)Scan(Path.Combine(root,@"steamapps\workshop\content\431960"),"创意工坊");
  foreach(var root in roots){
   var dir=Path.Combine(root,@"steamapps\common\wallpaper_engine\projects");
   Scan(Path.Combine(dir,"myprojects"),"本地制作");Scan(Path.Combine(dir,"defaultprojects"),"内置");
  }
 }
}
}
