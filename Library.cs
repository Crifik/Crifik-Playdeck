using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CrifikPlaydeck {
public class Entry {
 public string Id,Title,Folder,Exe,Store,Art,Hero,Link;
 public long Played;
 public bool Matches(string path){
  if(Store=="Local")return string.Equals(path,Exe,StringComparison.OrdinalIgnoreCase);
  return path.StartsWith(Folder+@"\",StringComparison.OrdinalIgnoreCase)
    && !Regex.IsMatch(Path.GetFileName(path),@"(?i)^(unins|uninstall|crash|UnityCrash|EpicWebHelper|easyanticheat|redist|vc_redist|setup|DXSETUP|steamwebhelper|CEFSharp|EOSOverlay|BattlEye|UE4Prereq)");
 }
 public void Launch(){
  if(Store=="Local"&&!File.Exists(Exe))throw new FileNotFoundException(Exe);
  Process.Start(new ProcessStartInfo(Link??Exe){WorkingDirectory=Folder,UseShellExecute=true});
 }
 public static Entry Manual(string file){
  return new Entry{Id="local:"+file.ToLowerInvariant(),Title=Path.GetFileNameWithoutExtension(file),Store="Local",Folder=Path.GetDirectoryName(file),Exe=file};
 }
}
public class Record {
 public long Seconds,Last;
 public int Profile;
 public bool Star,Hidden;
 public string Custom;
 public Dictionary<string,long> Days=new Dictionary<string,long>();
}
public class Config {
 public List<string> Added=new List<string>();
 public Dictionary<string,Record> Games=new Dictionary<string,Record>();
 public int Theme,Position,RGB;
 public bool English,Motion=true,AutoHide=true,Update,Remember,AutoHud,Enabled=true;
 public string Selected;
 public Record Of(string id){Record r;if(!Games.TryGetValue(id,out r))Games[id]=r=new Record();return r;}
 public void AddTime(string id,DateTime end,int seconds){
  var r=Of(id);r.Seconds+=seconds;r.Last=end.ToUniversalTime().Ticks;
  while(seconds>0){
   var d=end.AddSeconds(-seconds);var day=d.ToString("yyyy-MM-dd");
   int n=Math.Min(seconds,Math.Max(1,(int)Math.Ceiling((d.Date.AddDays(1)-d).TotalSeconds)));
   long old;r.Days.TryGetValue(day,out old);r.Days[day]=old+n;seconds-=n;
  }
 }
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CrifikPlaydeck");
 static string SavePath{get{return Path.Combine(Home,"library.json");}}
 public static Config Read(){
  foreach(var path in new[]{SavePath,SavePath+".bak"})try{
    var c=new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(path));
    if(c!=null&&c.Games!=null&&c.Added!=null){c.Theme=Math.Max(0,Math.Min(3,c.Theme));return c;}
  }catch{}
  return new Config();
 }
 public static bool Forget(){
  try{
   foreach(var f in new[]{SavePath+".bak",SavePath+".tmp",SavePath})if(File.Exists(f))File.Delete(f);
   return true;
  }catch{return false;}
 }
 public bool Save(){
  if(!Remember)return true;
  try{
   Directory.CreateDirectory(Home);
   File.WriteAllText(SavePath+".tmp",new JavaScriptSerializer().Serialize(this));
   if(File.Exists(SavePath))File.Replace(SavePath+".tmp",SavePath,SavePath+".bak");else File.Move(SavePath+".tmp",SavePath);
   return true;
  }catch{return false;}
 }
}
static class Catalog {
 static string Value(string s,string k){return Regex.Match(s,"\""+k+"\"\\s*\"([^\"]*)\"",RegexOptions.IgnoreCase).Groups[1].Value.Replace(@"\\",@"\");}
 static string[] Files(string d,string glob){try{return Directory.GetFiles(d,glob);}catch{return new string[0];}}
 static string[] Art(string cache,string id){
  string d=Path.Combine(cache,id);
  try{
   if(Directory.Exists(d))return Directory.GetFiles(d,"*.jpg",SearchOption.AllDirectories);
  }catch{}
  return Files(cache,id+"_*.jpg");
 }
 static string Find(string[] paths,params string[] types){
  foreach(string type in types){
   string p=paths.FirstOrDefault(x=>x.EndsWith(type+".jpg",StringComparison.OrdinalIgnoreCase));
   if(p!=null)return p;
  }
  return null;
 }
 static string Key(string p,string k){try{return Registry.GetValue(p,k,null) as string;}catch{return null;}}
 public static List<Entry> Scan(string[] additions){
  var all=new List<Entry>();
  var defaults=new[]{Key(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath"),Key(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")};
  var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var caches=new List<string>();
  foreach(string d in defaults.Where(x=>!string.IsNullOrEmpty(x)&&Directory.Exists(x))){
   string home=Path.GetFullPath(d);if(!roots.Add(home))continue;
   caches.Add(Path.Combine(home,@"appcache\librarycache"));
   try{
    string raw=File.ReadAllText(Path.Combine(home,@"steamapps\libraryfolders.vdf"));
    foreach(Match m in Regex.Matches(raw,"\"path\"\\s*\"([^\"]+)\""))roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
   }catch{}
  }
  foreach(string root in roots)foreach(var file in Files(Path.Combine(root,"steamapps"),"appmanifest_*.acf"))try{
   string s=File.ReadAllText(file),id=Value(s,"appid"),title=Value(s,"name");
   if(!Regex.IsMatch(id,@"^\d+$")||string.IsNullOrWhiteSpace(title)||Regex.IsMatch(title,@"(?i)^(Steamworks Common|SteamVR|Steam Linux|Proton |OBS Studio$|Blender$|Soundpad$|Wallpaper (Engine|Alive)|Noise-o-matic|Porthole -)"))continue;
   string sub=Value(s,"installdir");if(string.IsNullOrWhiteSpace(sub))continue;
   string folder=Path.Combine(root,@"steamapps\common",sub);
   if(!Directory.Exists(folder))continue;
   var art=caches.SelectMany(x=>Art(x,id)).ToArray();
   long last;long.TryParse(Value(s,"LastPlayed"),out last);
   all.Add(new Entry{Id="steam:"+id,Store="Steam",Title=title,Folder=folder,Link="steam://rungameid/"+id,Played=last,
    Art=Find(art,"library_header","header","library_hero","library_capsule","library_600x900"),Hero=Find(art,"library_hero","library_header","header")});
  }catch{}
  var epic=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
  foreach(string file in Files(epic,"*.item"))try{
   var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
   var name=(string)d["DisplayName"];var dir=(string)d["InstallLocation"];var app=(string)d["AppName"];
   if(string.IsNullOrEmpty(app)||!Directory.Exists(dir)||string.IsNullOrEmpty((string)d["LaunchExecutable"])||(d.ContainsKey("bIsIncompleteInstall")&&(bool)d["bIsIncompleteInstall"]))continue;
   all.Add(new Entry{Id="epic:"+app,Store="Epic",Title=name,Folder=dir.TrimEnd('\\'),Exe=Path.Combine(dir,(string)d["LaunchExecutable"]),Link="com.epicgames.launcher://apps/"+Uri.EscapeDataString(app)+"?action=launch&silent=true"});
  }catch{}
  foreach(string path in additions)if(File.Exists(path))all.Add(Entry.Manual(path));
  return all.GroupBy(x=>x.Id).Select(x=>x.First()).ToList();
 }
}
}
