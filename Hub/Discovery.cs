using System.IO.Compression;
using System.Text.RegularExpressions;

record Choice(string key,string title,string note,bool installed,Player? player,bool current=false);
partial class Library {
 public Dictionary<string,List<Choice>> suggestions=new();
 public Dictionary<string,string> review=new();
 public Dictionary<string,int> counts=new(StringComparer.OrdinalIgnoreCase);
 Dictionary<string,string> overrides=new();
 readonly HashSet<string> visited=new(StringComparer.OrdinalIgnoreCase);
 static string Ext(string p)=>Path.GetExtension(p).TrimStart('.').ToLowerInvariant();
 static readonly HashSet<string> ignore=new(StringComparer.OrdinalIgnoreCase){"$RECYCLE.BIN","System Volume Information","Windows","Windows.old","Recovery","$WinREAgent","$Windows.~BT","PerfLogs","WindowsApps",".git","node_modules","Code Cache","GPUCache","Cache_Data","WinSxS","AppRepository","ShaderCache"};
 static IEnumerable<string> Browse(Source source){
  Stack<string> stack=new();stack.Push(source.path);
  var opts=new EnumerationOptions{AttributesToSkip=FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline,IgnoreInaccessible=true};
  while(stack.TryPop(out var path)){
   FileInfo[] files;
   try{
    var dir=new DirectoryInfo(path);
    if(source.deep)foreach(var child in dir.EnumerateDirectories("*",opts))if(!ignore.Contains(child.Name))stack.Push(child.FullName);
    files=dir.GetFiles("*",opts);
   }catch(Exception e) when(e is UnauthorizedAccessException or IOException){continue;}
   foreach(var file in files)yield return file.FullName;
  }
 }
 static string? FolderSystem(string path){
  for(var d=Directory.GetParent(path);d!=null;d=d.Parent){
   var system=d.Name.Trim();
   if(Regex.IsMatch(system,@"^(?:microsoft[\s_-]+)?xbox[\s_-]*series[\s_-]*(?:x|s|x[\s_+&-]*s|s[\s_+&-]*x)(?:[\s_-]+(?:games|roms))?$",RegexOptions.IgnoreCase))return "Xbox Series X|S";
   if(systems.TryGetValue(system,out var p))return p;
   if(names.TryGetValue(system,out p))return p;
   system=Regex.Replace(system,@"^(Sony|Nintendo|Sega|Microsoft|NEC)\s*[-_ ]\s*|\s*[-_ ]?(games|roms|isos)$","",RegexOptions.IgnoreCase).Trim();
   if(systems.TryGetValue(system,out p)||names.TryGetValue(system,out p))return p;
  }
  return null;
 }
 static Dictionary<string,string>? platformNames;
 static Dictionary<string,string> names=>platformNames??=Platforms.ToDictionary(x=>x,x=>x,StringComparer.OrdinalIgnoreCase);
 static string? IdentifyDisc(string path){
  using var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
  if(fs.Length<0x10000)return null;
  byte[] data=new byte[65536];fs.ReadExactly(data);
  if(data.AsSpan(28,4).SequenceEqual(new byte[]{0xc2,0x33,0x9f,0x3d}))return "GameCube";
  if(data.AsSpan(24,4).SequenceEqual(new byte[]{0x5d,0x1c,0x9e,0xa3}))return "Wii";
  var header=Encoding.ASCII.GetString(data);
  if(header.Contains("PSP GAME")||header.Contains("PSP_GAME"))return "PSP";
  if(header.Contains("SEGA SEGASATURN"))return "Saturn";
  if(header.Contains("SEGA SEGAKATANA"))return "Dreamcast";
  if(header.Contains("SEGADISCSYSTEM"))return "Sega CD";
  if(header.Contains("PLAYSTATION")){
   if(header.Contains("BOOT2")||header.Contains("PLAYSTATION 2"))return "PlayStation 2";
   if(header.Contains("BOOT = cdrom:")||header.Contains("PS-X EXE"))return "PlayStation";
  }
  return null;
 }
 static string? ArchiveSystem(string path){
  try{
   using var a=ZipFile.OpenRead(path);
   if(a.Entries.Count>20000)return null;
   var entries=a.Entries.Where(f=>f.Length>0&&!f.FullName.Contains("__MACOSX")).ToList();
   if(entries.Count==0)return null;
   var hits=new HashSet<string>();
   foreach(var f in entries){
    var ext=Ext(f.Name);
    if(ext is "md" or "bin" or "zip" or "7z" or "rar" or "m3u" or "iso" or "img" or "cue" or "chd" or "int" or "gen" or "tap" or "bs" or "col" or "sg" or "adf" or "hdf" or "toc")continue;
    if(formats.TryGetValue(ext,out var sys))hits.Add(sys);
   }
   if(hits.Count==1)return hits.First();
   if(hits.Count>1)return "Other";
  }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){}
  return null;
 }
 static bool Modern(string path)=>Ext(path) is "pkg" or "xvc" or "msixvc" ||
  Path.GetFileName(path).Equals("MicrosoftGame.config",StringComparison.OrdinalIgnoreCase)||
  Path.GetFileName(path).Equals("eboot.bin",StringComparison.OrdinalIgnoreCase)||
  (Ext(path)=="exe" && Regex.IsMatch(Path.GetFileName(path),@"(?:^|[._-])scarlett(?:[._-]|$)",RegexOptions.IgnoreCase));
 bool InspectModern(string path,string? platform){
  var id=Id(path);var ext=Ext(path);var dir=Path.GetDirectoryName(path)!;
  var name=Path.GetFileName(path);var title=Clean(path);
  bool xbox=platform is "Xbox Series X|S" or "Xbox One";
  bool ps=platform is "PlayStation 3" or "PlayStation 4" or "PlayStation 5" or "PS Vita" or "PSP";
  string? guess=null;
  if(ext is "pkg" or "bin"){
   if(ext=="bin"){
    title=Path.GetFileName(dir);
    if(File.Exists(Path.Combine(dir,@"sce_sys\param.json")))guess="PlayStation 5";
    else if(File.Exists(Path.Combine(dir,@"sce_sys\param.sfo")))guess="PlayStation 4";
    else if(dir.EndsWith(@"\PS3_GAME\USRDIR",StringComparison.OrdinalIgnoreCase)){
     guess="PlayStation 3";title=Directory.GetParent(dir)?.Parent?.Name??title;
    }
   }
   if(Regex.IsMatch(path,@"PPSA\d{5}",RegexOptions.IgnoreCase))guess="PlayStation 5";
   else if(Regex.IsMatch(path,@"CUSA\d{5}",RegexOptions.IgnoreCase))guess="PlayStation 4";
   else if(Regex.IsMatch(path,@"(?:BLUS|BLES|BCUS|BCES|NPUB|NPEB)\d{5}",RegexOptions.IgnoreCase))guess="PlayStation 3";
   if(ps)guess=platform;
  }else if(ext=="msixvc")guess="PC";
  else{
   string hint=name;
   if(ext=="exe"){
    if(File.Exists(Path.Combine(dir,"MicrosoftGame.config")))return false;
    title=Path.GetFileName(dir);
   }
   if(ext=="config"){
    title=Path.GetFileName(dir);
    if(new FileInfo(path).Length<=1048576)hint=File.ReadAllText(path);
   }
   if(xbox)guess=platform;
   else if(Regex.IsMatch(hint,@"scarlett|xbox[\s_-]*series[\s_-]*[xs]|(?:^|[._-])xs[xs]\b",RegexOptions.IgnoreCase))guess="Xbox Series X|S";
   else if(Regex.IsMatch(hint,"xboxone|durango",RegexOptions.IgnoreCase))guess="Xbox One";
   else if(ext=="config"&&Regex.IsMatch(hint,@"Name\s*=\s*[""']PC[""']",RegexOptions.IgnoreCase))return false;
  }
  guess=overrides.GetValueOrDefault(id)??guess;
  if(guess==null){review[id]=path;return false;}
  Rom(path,guess,title,"Local "+guess+" file. Choose a compatible external launcher in Settings. Compatibility depends on the game and file format.");
  return games.ContainsKey(id);
 }
 bool Inspect(string path,string preset){
  if(!visited.Add(path))return games.ContainsKey(Id(path));
  var id=Id(path);if(games.ContainsKey(id))return true;
  string ext=Ext(path);
  string? platform=overrides.GetValueOrDefault(id)??(preset==""?FolderSystem(path):preset);
  if(Modern(path))return InspectModern(path,platform);
  if(ext=="bin"&&platform is "PlayStation 4" or "PlayStation 5" or "Xbox Series X|S" or "Xbox One")return false;
  if(ext=="bin"&&(File.Exists(Path.ChangeExtension(path,".cue"))||File.Exists(Path.ChangeExtension(path,".gdi"))||
   Directory.EnumerateFiles(Path.GetDirectoryName(path)!,"*.cue").Any()))return false;
  if(ext=="img"&&File.Exists(Path.ChangeExtension(path,".ccd")))return false;
  if(ext=="bin"&&Regex.IsMatch(Path.GetFileName(path),@"^(scph|bios|firmware|dc_boot|dc_flash|psxonpsp|ps1_rom|gba_bios)",RegexOptions.IgnoreCase))return false;
  if(platform==null){
   bool romDir=Regex.IsMatch(path,@"[\\/](?:[^\\/]*\broms?|isos?|retro games|emulation)[\\/]",RegexOptions.IgnoreCase);
   switch(ext){
    case "zip":platform=ArchiveSystem(path);if(platform==null){if(romDir)review[id]=path;return false;}break;
    case "7z":case "7zip":case "rar":if(romDir)review[id]=path;return false;
    case "iso":case "bin":case "img":case "ciso":
     if(ext=="bin"&&new FileInfo(path).Length<1048576&&!romDir)return false;
     platform=IdentifyDisc(path);
     if(platform==null){if(romDir||ext!="bin"||new FileInfo(path).Length>=100000000)review[id]=path;return false;}break;
    case "cue":case "m3u":case "chd":case "toc":case "mds":case "ccd":case "cso":
     if(ext!="m3u"&&ext!="toc"||romDir)review[id]=path;
     return false;
    case "md":case "gen":case "int":case "col":case "bs":case "sg":case "chf":case "tap":case "adf":case "hdf":case "ipf":
     if(!romDir)return false;
     if(ext=="md"&&new FileInfo(path).Length<32768)return false;
     review[id]=path;return false;
    default:platform=formats[ext];break;
   }
  }
  Rom(path,platform);return true;
 }
 static readonly Dictionary<string,string> cores=new(){
  ["Game Boy"]="gambatte mgba",["Game Boy Color"]="gambatte mgba",["Game Boy Advance"]="mgba vbam",["NES"]="nestopia mesen fceumm",["SNES"]="snes9x bsnes",["Nintendo 64"]="mupen64plus_next parallel_n64",["Nintendo DS"]="desmume melonds",["Nintendo 3DS"]="citra",["GameCube"]="dolphin",["Wii"]="dolphin",
  ["Genesis"]="blastem genesis_plus_gx picodrive",["Game Gear"]="genesis_plus_gx",["Master System"]="genesis_plus_gx",["Sega CD"]="genesis_plus_gx",["32X"]="picodrive",["Saturn"]="mednafen_saturn kronos",["Dreamcast"]="flycast",["PSP"]="ppsspp",["PlayStation"]="mednafen_psx swanstation pcsx_rearmed",["PlayStation 2"]="pcsx2",["Virtual Boy"]="mednafen_vb",["Arcade"]="fbneo mame",["Neo Geo"]="fbneo",["Neo Geo Pocket"]="mednafen_ngp",["WonderSwan"]="mednafen_wswan",["Atari 2600"]="stella",["Atari 5200"]="atari800",["Atari 7800"]="prosystem",["Atari Jaguar"]="virtualjaguar",["Atari Lynx"]="handy",["PC Engine"]="mednafen_pce_fast",["DOS"]="dosbox_pure",["Amiga"]="puae",["ColecoVision"]="bluemsx",["Commodore 64"]="vice_x64",["ZX Spectrum"]="fuse",["Intellivision"]="freeintv"
 };
 static readonly Dictionary<string,(string title,string exe,string args)> standalone=new(){
  ["GameCube"]=("Dolphin",@"C:\Dolphin-x64\Dolphin.exe","-b -e \"{rom}\""),["Wii"]=("Dolphin",@"C:\Dolphin-x64\Dolphin.exe","-b -e \"{rom}\""),
  ["Wii U"]=("Cemu","Cemu.exe","-f -g \"{rom}\""),["Nintendo 3DS"]=("Azahar","azahar.exe","\"{rom}\""),
  ["PlayStation 2"]=("PCSX2","pcsx2-qt.exe","-batch -fullscreen \"{rom}\""),["PlayStation 3"]=("RPCS3","rpcs3.exe","\"{rom}\""),
  ["PlayStation"]=("DuckStation","duckstation-qt-x64-ReleaseLTCG.exe","-batch -fullscreen \"{rom}\""),
  ["PSP"]=("PPSSPP","PPSSPPWindows64.exe","\"{rom}\""),["PS Vita"]=("Vita3K","Vita3K.exe","\"{rom}\""),
  ["PlayStation 4"]=("shadPS4","shadPS4.exe","\"{rom}\""),
  ["Xbox"]=("xemu" ,"xemu.exe","-dvd_path \"{rom}\""),["Xbox 360"]=("Xenia","xenia.exe","\"{rom}\""),
  ["Game Boy Advance"]=("mGBA","mGBA.exe","\"{rom}\""),["Dreamcast"]=("Flycast","flycast.exe","\"{rom}\"")
 };
 public void Recommend(Setup cfg){
  string ra=Path.Combine(Retro,"retroarch.exe");
  foreach(var system in Platforms){
   var list=suggestions[system]=new List<Choice>();
   Player? selected=cfg.players.GetValueOrDefault(system);
   void Add(string key,string name,string note,Player candidate,bool exists){
    bool chosen=candidate==selected;
    list.Add(new(key,name,note,exists,exists?candidate:null,chosen));
   }
   void AppOption(string title,string path,string args){
    if(!Path.IsPathRooted(path)){
     string file=path;string[] roots=[Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Path.Combine(Env.Local,"Programs"),@"C:\Emulators",@"C:\"];
     path=roots.Select(root=>Path.Combine(root,title,file)).FirstOrDefault(File.Exists)??file;
    }
    bool found=Path.IsPathFullyQualified(path)&&File.Exists(path);
    Add(Id(path),title,found?"Standalone emulator · "+path:"Standalone emulator · Choose its program file if installed",new(path,args),found);
   }
   if(system is "Xbox Series X|S" or "Xbox One" or "PlayStation 5" or "PlayStation 4")
    list.Add(new("catalog","File finder",system.StartsWith("Xbox")?"Console XVC or game folder. Choose your own compatible launcher. PC MSIXVC files appear under PC.":"Recognizes game folders and packages. A PKG may need setup outside VibeHub. Playback is not guaranteed.",false,null));
   if(standalone.TryGetValue(system,out var app))AppOption(app.title,app.exe,app.args);
   if(system=="Switch"){
    if(File.Exists(Switch))AppOption("suyu",Switch,"-f -g \"{rom}\"");
    if(File.Exists(Ryu))AppOption("Ryujinx",Ryu,"-f \"{rom}\"");
   }
   if(cores.TryGetValue(system,out var coreNames))foreach(string core in coreNames.Split(' ')){
    string dll=Path.Combine(Retro,"cores",core+"_libretro.dll"),info=Path.Combine(Retro,"info",core+"_libretro.info");
    var fields=new Dictionary<string,string>();
    if(File.Exists(info))try{
     foreach(string line in File.ReadLines(info)){
      var kv=line.Split('=',2);if(kv.Length==2)fields[kv[0].Trim()]=kv[1].Trim().Trim('"');
     }
    }catch(IOException){}
    string label=fields.GetValueOrDefault("corename",core.Replace('_',' '));
    bool installed=File.Exists(dll)&&File.Exists(ra);
    string note=installed?"Core installed":File.Exists(ra)?"Core not detected · Use RetroArch’s Core Downloader":"RetroArch not detected";
    if(installed&&core=="mednafen_psx"&&!new[]{"scph5500.bin","scph5501.bin","scph5502.bin"}.Any(f=>File.Exists(Path.Combine(Retro,"system",f))))note+=" · Check the regional BIOS in RetroArch’s system folder";
    if(fields.TryGetValue("supported_extensions",out var types))note+="\n"+string.Join(" · ",types.Split('|').Take(7)).ToUpperInvariant();
    Add(core,"RetroArch · "+label,note,new(ra,"-L \""+dll+"\" \"{rom}\""),installed);
   }
   if(selected!=null&&!list.Any(x=>x.current)){
    bool found=File.Exists(selected.exe);
    list.Insert(0,new("custom",Path.GetFileNameWithoutExtension(selected.exe),selected.exe,found,found?selected:null,true));
   }
   suggestions[system]=list.OrderByDescending(c=>c.current).ThenByDescending(c=>c.installed).ToList();
  }
 }
}
