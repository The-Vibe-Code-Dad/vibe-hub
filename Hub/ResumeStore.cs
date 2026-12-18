using System.Text.RegularExpressions;
using System.IO.Compression;

record ResumeSave(string file,string picture,string mode,long written);
sealed class ResumeStore {
 readonly string root;
 readonly Dictionary<string,string> linked;
 public ResumeStore(string data){
  root=Directory.CreateDirectory(Path.Combine(data,"Resume")).FullName;
  try{linked=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(root,"links.json")))??new();}catch{linked=new();}
 }
 static string Key(string owner,string id)=>Library.Id(owner)+"-"+Library.Id(id);
 string StateDir(string owner,Title game)=>Path.Combine(root,"States",Key(owner,game.id));
 public string Preview(string owner,string id)=>Path.Combine(root,Key(owner,id)+".jpg");
 static void ReplaceFile(string path,byte[] data){
  var temp=path+".tmp";
  try{
   File.WriteAllBytes(temp,data);
   if(File.Exists(path))File.Replace(temp,path,null);
   else File.Move(temp,path);
  }
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public void ReplacePreview(string owner,string id,byte[] jpeg){
  var target=Preview(owner,id);
  ReplaceFile(target,jpeg);
  // Never prune the game's save folder, imported art, or another player's files.
  var prefix=Library.Id(owner)+"-";
  var candidates=new DirectoryInfo(root).EnumerateFiles(prefix+"*.jpg")
   .Where(x=>Regex.IsMatch(x.Name,@"^[0-9A-F]{20}-[0-9A-F]{20}\.jpg$")&&x.FullName!=target)
   .OrderByDescending(x=>x.LastWriteTimeUtc).Skip(3).ToArray();
  foreach(var old in candidates)old.Delete();
 }
 // Read bounded, recognizable save thumbnails only. Never extract archives to disk.
 public static (byte[] image,string ext)? Embedded(string path){
  const int max=4*1024*1024;
  try{
   using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   if(stream.Length<64)return null;
   byte[] head=new byte[4];stream.ReadExactly(head);stream.Position=0;
   byte[] bytes;
   if(head[0]==80&&head[1]==75&&head[2]==3&&head[3]==4){
    if(stream.Length>64*1024*1024)return null;
    using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
    var entry=zip.Entries.Take(160).FirstOrDefault(e=>e.Length>64&&e.Length<=max&&Regex.IsMatch(e.Name,@"^(?:screenshot|thumbnail|preview|screen|thumb)\.(?:png|jpe?g)$",RegexOptions.IgnoreCase));
    if(entry==null)return null;
    using var source=entry.Open();bytes=new byte[(int)entry.Length];source.ReadExactly(bytes);
   }else{
    bytes=new byte[(int)Math.Min(stream.Length,max)];stream.ReadExactly(bytes);
   }
   ReadOnlySpan<byte> span=bytes;
   int start=span.IndexOf(new byte[]{137,80,78,71,13,10,26,10});
   if(start>=0){
    int end=span[start..].IndexOf(new byte[]{73,69,78,68,174,66,96,130});
    if(end>48)return (span.Slice(start,end+8).ToArray(),".png");
   }
   start=span.IndexOf(new byte[]{255,216,255});
   if(start>=0){
    int end=span[start..].IndexOf(new byte[]{255,217});
    if(end>128)return (span.Slice(start,end+2).ToArray(),".jpg");
   }
  }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException){}
  return null;
 }
 public void Link(string owner,string id,string path){
  var key=Key(owner,id);
  if(path=="")linked.Remove(key);else linked[key]=path;
  ReplaceFile(Path.Combine(root,"links.json"),JsonSerializer.SerializeToUtf8Bytes(linked));
 }
 public bool HasLink(string owner,string id)=>linked.ContainsKey(Key(owner,id));
 static string Emulator(Title game,Setup cfg)=>game.kind=="rom"?cfg.players.GetValueOrDefault(game.platform)?.exe??"":"";
 static string App(string path)=>Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
 static string? DiscId(Title g){
  if(Path.GetExtension(g.path).ToLowerInvariant() is ".iso" or ".gcm")try{
   using var stream=File.OpenRead(g.path);byte[] b=new byte[6];stream.ReadExactly(b);
   var id=Encoding.ASCII.GetString(b);if(Regex.IsMatch(id,"^[A-Z0-9]{6}$"))return id;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  var match=Regex.Match(Path.GetFileNameWithoutExtension(g.path),@"\[([A-Z0-9]{6})\]");
  return match.Success?match.Groups[1].Value:null;
 }
 static IEnumerable<string> Matching(string dir,string stem,bool sub=false){
  try{
   if(!Directory.Exists(dir)||stem.Length==0)return [];
   var opts=new EnumerationOptions{RecurseSubdirectories=sub,MaxRecursionDepth=2,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System};
   return Directory.EnumerateFiles(dir,stem+".*",opts).Where(x=>Path.GetFileName(x).StartsWith(stem+".",StringComparison.OrdinalIgnoreCase)).Take(96).ToArray();
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return [];}
 }
 static string RetroRoot(string folder,string entry,string fallback){
  try{
   var cfg=Path.Combine(folder,"retroarch.cfg");
   string? p=File.ReadLines(cfg).FirstOrDefault(l=>l.StartsWith(entry+" ",StringComparison.Ordinal))?.Split('=',2).Last().Trim().Trim('"');
   if(!string.IsNullOrEmpty(p)&&p!="default"){
    if(p.StartsWith(@":\")||p.StartsWith(":/"))return Path.Combine(folder,p[2..]);
    if(Path.IsPathFullyQualified(p)&&!p.StartsWith(@"\\"))return p;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return Path.Combine(folder,fallback);
 }
 static bool RetroState(string file)=>Regex.IsMatch(file,@"\.state(?:\d+|\.auto)?$",RegexOptions.IgnoreCase);
 static bool DolphinState(string file)=>Regex.IsMatch(file,@"\.s\d{2}$",RegexOptions.IgnoreCase);
 static bool SaveFile(string file)=>Regex.IsMatch(file,@"\.(?:sav|srm|save|dsv|sav[0-9]|mem|mcr|gci|rtc|SaveGame)$",RegexOptions.IgnoreCase);
 public ResumeSave? Find(string owner,Title g,Setup cfg){
  string exe=Emulator(g,cfg),app=App(exe),stem=Path.GetFileNameWithoutExtension(g.path);
  string folder=Path.GetDirectoryName(exe)??"";
  string? chosen=linked.GetValueOrDefault(Key(owner,g.id));
  IEnumerable<string> files=[];
  if(chosen!=null)files=[chosen];
  else{
   if(g.kind=="rom"&&app=="retroarch"){
    var states=RetroRoot(folder,"savestate_directory","states");
    files=Matching(StateDir(owner,g),stem).Concat(Matching(states,stem,true)).Where(RetroState)
     .Concat(Matching(RetroRoot(folder,"savefile_directory","saves"),stem,true).Where(SaveFile));
   }
   if(app=="dolphin"&&DiscId(g) is string disc){
    var dir=File.Exists(Path.Combine(folder,"portable.txt"))?Path.Combine(folder,"User"):
     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Dolphin Emulator");
    files=Matching(Path.Combine(dir,"StateSaves"),disc).Where(DolphinState);
   }
   if(g.kind=="rom"||g.kind=="pc"){
    var adjacent=Matching(Path.GetDirectoryName(g.path)??"",stem);
    files=files.Concat(adjacent.Where(x=>SaveFile(x)||(app=="retroarch"&&RetroState(x))));
   }
  }
  ResumeSave? best=null;
  foreach(string f in files)try{
   var fi=new FileInfo(f);
   if(!fi.Exists||fi.Length==0||(fi.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)continue;
   string mode=app=="retroarch"&&RetroState(f)?"retro":app=="dolphin"&&DolphinState(f)?"dolphin":"game";
   long modified=new DateTimeOffset(fi.LastWriteTimeUtc).ToUnixTimeMilliseconds();
   if(best!=null){
    bool near=Math.Abs(modified-best.written)<5000;
    if(near&&best.mode!="game"&&mode=="game")continue;
    if(modified<=best.written&&!(near&&best.mode=="game"&&mode!="game"))continue;
   }
   var picture=new[]{f+".png",f+".jpg",f+".jpeg",f+".webp",Path.ChangeExtension(f,".png"),Path.ChangeExtension(f,".jpg")}
    .FirstOrDefault(x=>File.Exists(x)&&new FileInfo(x).Length is >0 and <25000000)??"";
   best=new(f,picture,mode,modified);
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return best;
 }
 public string Arguments(string owner,Title g,Setup cfg,bool resume,bool autoState,bool capture=true){
  var app=App(Emulator(g,cfg));var args=cfg.players.GetValueOrDefault(g.platform)?.args??"";
  if(app=="dolphin"){
   string extra=" -C Dolphin.Interface.PauseOnFocusLost=True";
   if(resume&&!args.Contains("--save_state")&&Find(owner,g,cfg) is {mode:"dolphin"} save)extra+=" --save_state=\""+save.file+"\"";
   return extra;
  }
  if(app!="retroarch"||!autoState||args.Contains("--appendconfig")||args.Contains("--savestate"))return "";
  string dir=Directory.CreateDirectory(StateDir(owner,g)).FullName;
  string autoFile=Path.Combine(dir,Path.GetFileNameWithoutExtension(g.path)+".state.auto");
  var state=resume?Find(owner,g,cfg):null;
  bool load=state?.mode=="retro";
  if(load&&!string.Equals(state!.file,autoFile,StringComparison.OrdinalIgnoreCase)){
   // Copy the chosen slot into VibeHub's own auto slot. Never write to the original.
   var tmp=autoFile+".import";
   try{File.Copy(state.file,tmp,true);File.Move(tmp,autoFile,true);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  var path=Path.Combine(dir,"vibe.cfg");
  File.WriteAllLines(path,[
   "config_save_on_exit = \"false\"","pause_nonactive = \"true\"","savestate_auto_save = \"true\"",
   "savestate_auto_load = \""+(load?"true":"false")+"\"","savestate_directory = \""+dir.Replace('\\','/')+"\"",
   "savestates_in_content_dir = \"false\"","sort_savestates_enable = \"false\"","sort_savestates_by_content_enable = \"false\"",
   "savestate_thumbnail_enable = \""+(capture?"true":"false")+"\""
  ]);
  return " --appendconfig=\""+path+"\"";
 }
}
