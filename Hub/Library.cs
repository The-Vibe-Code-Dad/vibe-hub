using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Xml.Linq;
record Title(string id,string name,string platform,string path,string kind,bool online,string art="",string logo="",string summary="",string steam="",string[]? shots=null);
record Player(string exe,string args);
record Source(string path,string platform="",bool deep=true);
class Setup {
 public List<Source> sources {get;set;}=[];
 public Dictionary<string,Player> players {get;set;}=new();
 public List<string> launchers {get;set;}=[];
 public List<string> manual {get;set;}=[];
 public bool esde {get;set;}=true;
 public bool steam {get;set;}=true;
 public Dictionary<string,string> labels {get;set;}=new();
}
partial class Library {
 public static readonly string ES=Path.Combine(Env.Home,"ES-DE"),Retro=@"C:\RetroArch-Win64",Dolphin=@"C:\Dolphin-x64\Dolphin.exe",Switch=@"C:\Release\suyu.exe",Ryu=@"C:\ryujinx\publish\Ryujinx.exe",Steam=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static readonly string[] images=[".jpg",".jpeg",".png",".webp",".gif",".bmp"];
 static readonly Dictionary<string,string> systems=new(StringComparer.OrdinalIgnoreCase){
  ["ps4"]="PlayStation 4",["playstation4"]="PlayStation 4",["ps5"]="PlayStation 5",["playstation5"]="PlayStation 5",
  ["xbox series x"]="Xbox Series X|S",["xbox series s"]="Xbox Series X|S",["xbox series"]="Xbox Series X|S",["xboxseriesx"]="Xbox Series X|S",["xboxseriess"]="Xbox Series X|S",["xboxseries"]="Xbox Series X|S",["xsx"]="Xbox Series X|S",["xss"]="Xbox Series X|S",["scarlett"]="Xbox Series X|S",["xboxone"]="Xbox One",
  ["jaguar"]="Atari Jaguar",["atarijaguar"]="Atari Jaguar",["atarilynx"]="Atari Lynx",["atari5200"]="Atari 5200",["colecovision"]="ColecoVision",["intellivision"]="Intellivision",["channelf"]="Channel F",["c64"]="Commodore 64",["zxspectrum"]="ZX Spectrum",["ps"]="PlayStation",["psone"]="PlayStation",["nintendo switch"]="Switch",["nintendo gamecube"]="GameCube",["ngpc"]="Neo Geo Pocket",["nintendo wii"]="Wii",["gc"]="GameCube",["gamecube"]="GameCube",["wii"]="Wii",["wiiu"]="Wii U",["switch"]="Switch",["gba"]="Game Boy Advance",["gb"]="Game Boy",["gbc"]="Game Boy Color",["n64"]="Nintendo 64",["nes"]="NES",["snes"]="SNES",["sfc"]="SNES",["nds"]="Nintendo DS",["n3ds"]="Nintendo 3DS",["3ds"]="Nintendo 3DS",["psx"]="PlayStation",["ps1"]="PlayStation",["ps2"]="PlayStation 2",["ps3"]="PlayStation 3",["psp"]="PSP",["genesis"]="Genesis",["megadrive"]="Genesis",["mastersystem"]="Master System",["gamegear"]="Game Gear",["dreamcast"]="Dreamcast",["saturn"]="Saturn",["arcade"]="Arcade",["mame"]="Arcade",["fbneo"]="Arcade",["neogeo"]="Neo Geo",["xbox"]="Xbox",["xbox360"]="Xbox 360",["atari2600"]="Atari 2600",["atari7800"]="Atari 7800",["pcengine"]="PC Engine",["virtualboy"]="Virtual Boy",["amiga"]="Amiga",["dos"]="DOS",["psvita"]="PS Vita",["sega32x"]="32X",["segacd"]="Sega CD",["ngp"]="Neo Geo Pocket",["wonderswan"]="WonderSwan"
 };
 public static string[] Platforms=>systems.Values.Distinct().Order().Append("Other").ToArray();
 static readonly Dictionary<string,string> formats=new(){
  ["pkg"]="Other",["xvc"]="Other",["msixvc"]="PC",["dmg"]="Game Boy",["sgb"]="Game Boy",["gbx"]="Game Boy Color",["fds"]="NES",["unif"]="NES",["fig"]="SNES",["swc"]="SNES",["bs"]="SNES",["ndd"]="Nintendo 64",["dsi"]="Nintendo DS",["3dsx"]="Nintendo 3DS",["cxi"]="Nintendo 3DS",["cia"]="Nintendo 3DS",["wia"]="GameCube",["tgc"]="GameCube",["dol"]="GameCube",["ccd"]="PlayStation",["toc"]="PlayStation",["mds"]="PlayStation 2",["isz"]="PlayStation 2",["xiso"]="Xbox",["xex"]="Xbox 360",["xbe"]="Xbox",["ngc"]="Neo Geo Pocket",["wsc"]="WonderSwan",["sg"]="Master System",["smsplus"]="Master System",["smdx"]="Genesis",["j64"]="Atari Jaguar",["jag"]="Atari Jaguar",["lnx"]="Atari Lynx",["a52"]="Atari 5200",["col"]="ColecoVision",["int"]="Intellivision",["ngpc"]="Neo Geo Pocket",["wii"]="Wii",["chf"]="Channel F",["wsx"]="WonderSwan",["ipf"]="Amiga",["hdf"]="Amiga",["d64"]="Commodore 64",["t64"]="Commodore 64",["tap"]="ZX Spectrum",["tzx"]="ZX Spectrum",["z80"]="ZX Spectrum",["sgx"]="PC Engine",["7zip"]="Other",["rar"]="Other",["iso"]="Other",["bin"]="PlayStation",["chd"]="PlayStation",["m3u"]="PlayStation",["cue"]="PlayStation",["pbp"]="PlayStation",["img"]="PlayStation",["nsp"]="Switch",["xci"]="Switch",["ncz"]="Switch",["nsz"]="Switch",["xcz"]="Switch",["wbfs"]="Wii",["rvz"]="GameCube",["gcz"]="GameCube",["ciso"]="GameCube",["gcm"]="GameCube",["wux"]="Wii U",["wua"]="Wii U",["wud"]="Wii U",["rpx"]="Wii U",["3ds"]="Nintendo 3DS",["cci"]="Nintendo 3DS",["nds"]="Nintendo DS",["gb"]="Game Boy",["gbc"]="Game Boy Color",["gba"]="Game Boy Advance",["nes"]="NES",["unf"]="NES",["sfc"]="SNES",["smc"]="SNES",["v64"]="Nintendo 64",["n64"]="Nintendo 64",["z64"]="Nintendo 64",["gen"]="Genesis",["md"]="Genesis",["smd"]="Genesis",["sms"]="Master System",["gg"]="Game Gear",["gdi"]="Dreamcast",["cdi"]="Dreamcast",["a26"]="Atari 2600",["a78"]="Atari 7800",["pce"]="PC Engine",["vb"]="Virtual Boy",["cso"]="PSP",["zso"]="PSP",["zip"]="Arcade",["7z"]="Other",["adf"]="Amiga",["ws"]="WonderSwan",["ngp"]="Neo Geo Pocket",["32x"]="32X"
 };
 public static Setup Initial(){
  var s=new Setup();
  if(Directory.Exists(@"C:\Roms"))s.sources.Add(new(@"C:\Roms"));
  if(File.Exists(Dolphin))foreach(var system in new[]{"GameCube","Wii"})s.players[system]=new(Dolphin,"-b -e \"{rom}\"");
  if(File.Exists(Switch)||File.Exists(Ryu))s.players["Switch"]=File.Exists(Switch)?new(Switch,"-f -g \"{rom}\""):new(Ryu,"-f \"{rom}\"");
  foreach(var pair in new Dictionary<string,string>{
   ["Game Boy"]="gambatte",["Game Boy Color"]="gambatte",["Game Boy Advance"]="mgba",["NES"]="nestopia",["SNES"]="snes9x",["Genesis"]="blastem",["Nintendo 64"]="mupen64plus_next",["Nintendo DS"]="desmume",["Dreamcast"]="flycast",["PlayStation"]="mednafen_psx",["Virtual Boy"]="mednafen_vb",["Arcade"]="fbneo",["PSP"]="ppsspp"}){
   var core=Path.Combine(Retro,"cores",pair.Value+"_libretro.dll");
   if(File.Exists(core))s.players[pair.Key]=new(Path.Combine(Retro,"retroarch.exe"),"-L \""+core+"\" \"{rom}\"");
  }
  return s;
 }
 public Dictionary<string,Title> games=new();
 readonly Dictionary<string,string> media=new();
 public string esPath="";
 public List<string> warnings=[];
 public static string Id(string path)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..20];
 public string Media(string path){
  if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))return "";
  string key=Id(path);media[key]=path;return "/media/"+key;
 }
 public string? Lookup(string key)=>media.GetValueOrDefault(key);
 public static bool ImageFile(string p)=>images.Contains(Path.GetExtension(p).ToLowerInvariant());
 public static string Clean(string p)=>Regex.Replace(Regex.Replace(Path.GetFileNameWithoutExtension(p),@"\s*(\[[^\]]+\]|\((?:USA|U|Europe|Japan|World|En|Rev |CGB)[^\)]*\))","",RegexOptions.IgnoreCase),@"_+"," ").Trim();
 public void App(string name,string path,string platform="Apps",string desc=""){
  if(!File.Exists(path))return;
  string id=Id(path);if(games.ContainsKey(id))return;
  games[id]=new(id,name,platform,path,"app",true,"",Media(path),desc);
 }
 void Builtins(){
  App("Steam",Path.Combine(Steam,"steam.exe"),"Apps","Open your Steam library, friends and store.");
  App("Playnite",Path.Combine(Env.Local,@"Playnite\Playnite.FullscreenApp.exe"),"Apps","Open your existing Playnite library in full-screen mode.");
  App("ES-DE",@"C:\Program Files\ES-DE\ES-DE.exe","Apps","Open your EmulationStation Desktop Edition library.");
  App("Discord",Path.Combine(Env.Local,@"Discord\Discord.exe"),"Apps","Open Discord for friends, messages and voice chat.");
  App("RetroArch",Path.Combine(Retro,"retroarch.exe"),"Emulators","Multi-system emulation with your installed cores.");
  App("Dolphin",Dolphin,"Emulators","GameCube and Wii emulator.");
  App("Ryujinx",Ryu,"Emulators","Switch emulator.");
  App("suyu",Switch,"Emulators","Switch emulator.");
 }
 public void Scan(Setup cfg){
  Builtins();overrides=cfg.labels;
  if(cfg.esde)try{ESGames();}catch(Exception e){warnings.Add("ES-DE • "+e.Message);}
  if(cfg.steam)try{SteamGames();}catch(Exception e){warnings.Add("Steam • "+e.Message);}
  foreach(var src in cfg.sources)try{ScanDir(src);}catch(Exception e){warnings.Add(e.Message);}
  foreach(var path in cfg.launchers){
   if(Ext(path) is not ("exe" or "lnk"))continue;
   var id=Id(path);games[id]=new(id,Path.GetFileNameWithoutExtension(path),"Launchers",path,"app",File.Exists(path),"",Media(path),"Custom launcher");
  }
  foreach(var path in cfg.manual){
   if(Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk"){
    var id=Id(path);games.TryAdd(id,new(id,Clean(path),"PC",path,"pc",File.Exists(path),"",Media(path)));
   }else if(Modern(path))Inspect(path,"");else Rom(path,"");
  }
 }
 void ScanDir(Source s){
  if(!Directory.Exists(s.path)){warnings.Add("Offline • "+s.path);return;}
  int hits=0;
  foreach(var path in Browse(s)){
   if(!formats.ContainsKey(Ext(path))&&!Modern(path))continue;
   try{if(Inspect(path,s.platform))hits++;}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  counts[s.path]=hits;
 }
 static string SystemFor(string path,string ext)=>FolderSystem(path)??formats.GetValueOrDefault(ext,"Other");
 string LocalImage(string dir,string stem){
  foreach(string ext in images){string f=Path.Combine(dir,stem+ext);if(File.Exists(f))return Media(f);}return "";
 }
 void Rom(string path,string platform,string title="",string desc="",string sys="",string mediaDir=""){
  string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
  if((!formats.ContainsKey(ext)&&!Modern(path))||path.StartsWith(@"\\"))return;
  if(ext=="bin"&&File.Exists(Path.ChangeExtension(path,".cue")))return;
  string id=Id(path);
  if(games.ContainsKey(id))return;
  review.Remove(id);
  if(string.IsNullOrWhiteSpace(platform))platform=SystemFor(path,ext);
  var stem=Path.GetFileNameWithoutExtension(path);string cover="";List<string> shots=[];
  bool found=File.Exists(path);
  if(sys!=""&&mediaDir!=""){
   foreach(var dir in new[]{"covers","3dboxes","miximages","screenshots","fanart"}){
    var img=LocalImage(Path.Combine(mediaDir,sys,dir),stem);
    if(img!=""){if(cover=="")cover=img;if(dir=="screenshots"||dir=="fanart")shots.Add(img);}
   }
  }
  if(cover==""&&found)cover=LocalImage(Path.GetDirectoryName(path)!,stem);
  games[id]=new(id,title==""?Clean(path):title,platform,path,"rom",found,cover,"",desc,"",shots.ToArray());
 }
 void ESGames(){
  string settings=Path.Combine(ES,@"settings\es_settings.xml");if(!File.Exists(settings))return;
  string xml=File.ReadAllText(settings);
  string Setting(string key)=>System.Net.WebUtility.HtmlDecode(Regex.Match(xml,"name=\""+key+"\" value=\"([^\"]*)\"").Groups[1].Value).Replace("~",Env.Home);
  esPath=Setting("ROMDirectory");var art=Setting("MediaDirectory");
  if(art=="")art=Path.Combine(ES,"downloaded_media");
  if(!Path.IsPathFullyQualified(esPath)||esPath.StartsWith(@"\\"))return;
  var root=Path.Combine(ES,"gamelists"); if(!Directory.Exists(root))return;
  bool online=Directory.Exists(esPath);
  if(!online)warnings.Add("ES-DE offline • "+esPath);
  foreach(var d in Directory.GetDirectories(root)){
   string sys=Path.GetFileName(d);string list=Path.Combine(d,"gamelist.xml");
   if(!systems.TryGetValue(sys,out string? platform))continue;
   string folder=Path.GetFullPath(Path.Combine(esPath,sys));
   if(File.Exists(list))try{
    var items=XDocument.Load(list).Descendants("game").ToArray();
    var paths=items.Select(t=>t.Element("path")?.Value??"").ToHashSet(StringComparer.OrdinalIgnoreCase);
    foreach(var item in items){
     string rel=item.Element("path")?.Value??"";
     if(rel==""||Path.IsPathRooted(rel)||(rel.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)&&paths.Contains(Path.ChangeExtension(rel,".cue"))))continue;
     string p=Path.GetFullPath(Path.Combine(folder,rel));
     if(!p.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase))continue;
     Rom(p,platform,item.Element("name")?.Value??"",item.Element("desc")?.Value??"",sys,art);
    }
   }catch{warnings.Add("Unreadable list • "+sys);}
   if(online&&Directory.Exists(folder))ScanDir(new(folder,platform));
  }
 }
 void SteamGames(){
  string folders=Path.Combine(Steam,@"steamapps\libraryfolders.vdf");
  if(!File.Exists(folders))return;
  foreach(Match m in Regex.Matches(File.ReadAllText(folders),"\"path\"\\s*\"([^\"]+)\"")){
   var root=Path.Combine(m.Groups[1].Value.Replace("\\\\","\\"),"steamapps");if(!Directory.Exists(root))continue;
   foreach(var manifest in Directory.GetFiles(root,"appmanifest_*.acf")){
    var data=File.ReadAllText(manifest);string Field(string key)=>Regex.Match(data,"\""+key+"\"\\s*\"([^\"]+)\"").Groups[1].Value;
    string app=Field("appid"),name=Field("name"),dir=Field("installdir");
    if(!Regex.IsMatch(app,@"^\d+$")||name==""||dir==""||app=="228980")continue;
    string cache=Path.Combine(Steam,@"appcache\librarycache");var art=LocalImage(cache,app+"_library_600x900");
    if(art=="")art=LocalImage(Path.Combine(cache,app),"library_600x900");
    string path=Path.Combine(root,"common",dir);games["steam"+app]=new("steam"+app,name,"Steam",path,"steam",Directory.Exists(path),art,"","",app);
   }
  }
 }
 public static Process? Launch(Title g,Setup cfg,string options=""){
  if(g.kind=="steam")return Env.Start("steam://rungameid/"+g.steam);
  if(!File.Exists(g.path))throw new IOException("File is offline. Reconnect its drive and rescan.");
  if(g.kind!="rom")return Env.Start(g.path);
  if(!cfg.players.TryGetValue(g.platform,out var p)||!File.Exists(p.exe))throw new InvalidOperationException("Choose a launcher or emulator for "+g.platform+" in Settings.");
  var args=p.args.Trim();if(args=="{none}")args="";else if(!args.Contains("{rom}")&&!args.Contains("{folder}"))args+=" \"{rom}\"";
  return Process.Start(new ProcessStartInfo(p.exe,args.Replace("{folder}",Path.GetDirectoryName(g.path)!).Replace("{rom}",g.path)+options){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(p.exe)!});
 }
}
