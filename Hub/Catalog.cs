using System.Text.RegularExpressions;

record ProgramRule(string name,string[] files,string[] systems,string args);
record Catalog(List<ProgramRule> apps,Dictionary<string,string[]> cores,Dictionary<string,string> aliases,Dictionary<string,string> formats);
record Detected(string title,string path,bool emulator);
partial class Library {
 static readonly Lazy<Catalog> catalog=new(()=>{
  var file=Path.Combine(Env.Root,"ui","emulators.json");
  var data=JsonSerializer.Deserialize<Catalog>(File.ReadAllText(file));
  if(data?.apps==null||data.cores==null||data.aliases==null||data.formats==null)throw new IOException("Check the emulator catalog.");
  return data;
 });
 static readonly Lazy<Dictionary<string,ProgramRule>> rules=new(()=>catalog.Value.apps
  .SelectMany(rule=>rule.files.Select(file=>(file,rule))).ToDictionary(pair=>pair.file,pair=>pair.rule,Locations.Same));
 static string ProgramName(string path)=>rules.Value.GetValueOrDefault(Path.GetFileName(path))?.name??Path.GetFileNameWithoutExtension(path);
 public List<Detected> detected=[];
 IEnumerable<string> Shortcuts(){
  var type=Type.GetTypeFromProgID("WScript.Shell");
  if(type==null)yield break;
  dynamic shell=Activator.CreateInstance(type)!;
  try{
   foreach(var folder in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,
                             Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu}){
    var root=Environment.GetFolderPath(folder);if(root=="")continue;
    foreach(var file in Browse(new(root,"",folder is Environment.SpecialFolder.StartMenu or Environment.SpecialFolder.CommonStartMenu))){
     if(Ext(file)!="lnk")continue;
     string? target=null;dynamic? link=null;
     try{link=shell.CreateShortcut(file);target=link.TargetPath;}catch{}
     finally{if(link!=null)Marshal.FinalReleaseComObject(link);}
     if(target!=null&&Path.IsPathFullyQualified(target)&&!target.StartsWith(@"\\")&&rules.Value.ContainsKey(Path.GetFileName(target)))yield return target;
    }
   }
  }finally{Marshal.FinalReleaseComObject(shell);}
 }
 // Retain only recognized filenames during this scan. The normal library scan
 // shares its directory walk with discovery. No executable is started here.
 readonly Dictionary<(string path,bool deep),List<string>> programIndex=new();
 static bool Emulator(string path)=>rules.Value.TryGetValue(Path.GetFileName(path),out var rule)
  &&(rule.systems.Length>0||rule.name=="RetroArch");
 IEnumerable<string> IndexFolder(Source source){
  var candidates=new List<string>();
  foreach(var file in Browse(source)){
   if(Ext(file)=="exe"&&rules.Value.ContainsKey(Path.GetFileName(file)))candidates.Add(file);
   yield return file;
  }
  programIndex[(source.path,source.deep)]=candidates;
 }
 public void FindPrograms(Setup cfg,Library? previous=null){
  var apps=new HashSet<string>(Locations.Same);
  void Check(string file){
   if(!rules.Value.ContainsKey(Path.GetFileName(file))||!File.Exists(file))return;
   var exe=Path.GetFullPath(file);
   apps.Add(exe);
  }
  foreach(var p in cfg.players.Values)Check(p.exe);
  foreach(var f in cfg.launchers)Check(f);
  if(cfg.shortcuts)try{foreach(var target in Shortcuts())Check(target);}
  catch(Exception e)when(e is not OperationCanceledException){warnings.Add("Could not read Windows shortcuts. "+e.Message);}
  void Discover(Source source,bool includeApps){
   cancellation.ThrowIfCancellationRequested();
   var key=(source.path,source.deep);
   if(!Directory.Exists(source.path)){
    var warning=(includeApps?"Emulator folder offline • ":"Offline • ")+source.path;
    if(!warnings.Contains(warning))warnings.Add(warning);
    return;
   }
   try{
    if(!programIndex.ContainsKey(key)){
     if(previous!=null&&previous.programIndex.TryGetValue(key,out var cached))programIndex[key]=cached;
     else foreach(var _ in IndexFolder(source)){}
    }
    foreach(var file in programIndex[key])if(includeApps||Emulator(file))Check(file);
   }catch(Exception e)when(e is not OperationCanceledException){warnings.Add(e.Message);}
  }
  foreach(var source in cfg.sources)Discover(source,false);
  foreach(var folder in cfg.programFolders)Discover(new(folder),true);
  detected=apps.Select(exe=>new Detected(ProgramName(exe),exe,Emulator(exe))).OrderBy(d=>d.title).ThenBy(d=>d.path).ToList();
 }
 static Dictionary<string,string> Fields(string file){
  var result=new Dictionary<string,string>(Locations.Same);
  try{
   if(File.Exists(file)&&new FileInfo(file).Length<4*1024*1024)foreach(var line in File.ReadLines(file)){
    var pair=line.Split('=',2);
    if(pair.Length==2)result[pair[0].Trim()]=pair[1].Trim().Trim('"');
   }
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
  return result;
 }
 static string RetroPath(Dictionary<string,string> settings,string key,string root,string fallback){
  string p=settings.GetValueOrDefault(key,"");
  try{
   if(p!=""&&p!="default"){
    if(p.StartsWith(":/")||p.StartsWith(@":\"))p=p[2..];
    return Locations.Local(Path.GetFullPath(p,root));
   }
  }catch{}
  return Path.Combine(root,fallback);
 }
 public static bool Available(Player p){
  if(!Path.IsPathFullyQualified(p.exe)||!File.Exists(p.exe))return false;
  if(!Path.GetFileName(p.exe).Equals("retroarch.exe",StringComparison.OrdinalIgnoreCase))return true;
  var core=Regex.Match(p.args,"(?:^|\\s)(?:-L|--libretro)\\s+(?:\"([^\"]+)\"|(\\S+))");
  return !core.Success||File.Exists(Path.Combine(Path.GetDirectoryName(p.exe)!,core.Groups[1].Success?core.Groups[1].Value:core.Groups[2].Value));
 }
 public void Recommend(Setup cfg,bool refresh=true){
  if(refresh)FindPrograms(cfg);
  var retro=detected.Where(d=>Path.GetFileName(d.path).Equals("retroarch.exe",StringComparison.OrdinalIgnoreCase)).Select(d=>{
   var root=Path.GetDirectoryName(d.path)!;
   var settings=Fields(Path.Combine(root,"retroarch.cfg"));
   return (exe:d.path,cores:RetroPath(settings,"libretro_directory",root,"cores"),
    info:RetroPath(settings,"libretro_info_path",root,"info"),bios:RetroPath(settings,"system_directory",root,"system"));
  }).ToArray();
  foreach(string system in Platforms){
   var selected=cfg.players.GetValueOrDefault(system);
   List<Choice> list=[];
   void Option(string key,string title,string note,Player? player){
    bool found=player!=null&&Available(player);
    bool current=player!=null&&selected!=null&&Locations.Same.Equals(player.exe,selected.exe)&&player.args==selected.args;
    list.Add(new(key,title,note,found,found?player:null,current));
   }
   foreach(var rule in catalog.Value.apps.Where(r=>r.systems.Contains(system))){
    var matches=detected.Where(p=>rule.files.Contains(Path.GetFileName(p.path),Locations.Same)).ToList();
    if(matches.Count==0)Option(rule.name,rule.name,"Not detected · Add its folder or choose its program.",null);
    foreach(var app in matches)Option(Id(app.path),rule.name,"Program found · "+app.path,new(app.path,rule.args));
   }
   if(catalog.Value.cores.TryGetValue(system,out var names))foreach(var core in names){
    string label=core.Replace('_',' ');
    if(retro.Length==0)Option(core,"RetroArch · "+label,"RetroArch not detected · Add its folder to check this core.",null);
    foreach(var ra in retro){
     var dll=Path.Combine(ra.cores,core+"_libretro.dll");
     var fields=Fields(Path.Combine(ra.info,core+"_libretro.info"));
     var name=fields.GetValueOrDefault("corename",label);
     bool exists=File.Exists(dll);
     string note=exists?"Core found · "+dll+"\n"+ra.exe:"Core missing · Use RetroArch’s Core Downloader\n"+ra.exe;
     if(exists&&core=="mednafen_psx"&&!new[]{"scph5500.bin","scph5501.bin","scph5502.bin"}.Any(f=>File.Exists(Path.Combine(ra.bios,f))))note+="\nCheck the regional BIOS in RetroArch’s system folder.";
     if(fields.TryGetValue("supported_extensions",out var types))note+="\nSupported formats · "+types.ToUpperInvariant();
     foreach(var field in fields.Where(x=>Regex.IsMatch(x.Key,@"^firmware\d+_path$"))){
      var filename=field.Value;
      if(string.Equals(fields.GetValueOrDefault(field.Key[..^4]+"opt"),"true",StringComparison.OrdinalIgnoreCase))continue;
      if(filename!=""&&!Path.IsPathRooted(filename)&&!filename.Contains("..")&&!File.Exists(Path.Combine(ra.bios,filename)))note+="\nCheck required firmware · "+filename;
     }
     Option(Id(ra.exe+"|"+core),"RetroArch · "+name,note,exists?new(ra.exe,"-L \""+dll+"\" \"{rom}\""):null);
    }
   }
   if(selected!=null&&!list.Any(c=>c.current))Option("custom",ProgramName(selected.exe),Available(selected)?selected.exe:"Program or core missing · "+selected.exe,selected);
   if(system is "Xbox Series X|S" or "Xbox One" or "PlayStation 5" or "PlayStation 4")
    Option("catalog","File finder","Check compatibility before choosing a launcher. Packages may require separate setup.",null);
   suggestions[system]=list.OrderByDescending(c=>c.installed).ThenByDescending(c=>c.current).ToList();
  }
 }
}
