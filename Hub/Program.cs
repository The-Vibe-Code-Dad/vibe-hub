using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Net.Http;
using System.Drawing.Imaging;
partial class Hub:Shell {
 [STAThread] static void Main()=>Env.Run("Hub",()=>new Hub());
 Setup cfg=ReadSources();
 Library lib=new();
 readonly Controller controller=new();
 readonly Timer poll=new(){Interval=18};
 readonly Dictionary<string,string> custom=new();
 readonly string assets=Directory.CreateDirectory(Env.PathOf("Art")).FullName;
 static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=12582912};
 long nextStatus,boardDelay,driveScan;bool working,full;
 Rectangle saved;
 bool launchFull=Env.Load("launch.json").B("full",true);
 bool signIn=Environment.GetCommandLineArgs().Contains("--signin");
 class GameSession(string player,Title title,Process? process){
  public string owner=player,key=Guid.NewGuid().ToString("N");public Title game=title;public Process? proc=process;
  public long begin=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),played,updated=Environment.TickCount64,sent;
  public EventWaitHandle? active;
  public long last;
  public bool capture=true,focused,busy;
  public string? slot,backup;
  public string? tool;
  public nint capturedWindow;
  public GamePreview? preview;
  public object Info()=>new{owner,key,id=game.id,game.name,begin,last,seconds=played/1000,managed=slot!=null,detached=proc==null};
 }
 readonly List<GameSession> sessions=[];
 public Hub():base("Hub"){
  var localTool=Path.Combine(Env.Root,"Tools","Ludusavi","ludusavi.exe");
  if(cfg.ludusavi==""&&File.Exists(localTool))cfg.ludusavi=localTool;
  var area=Screen.PrimaryScreen!.WorkingArea;
  ClientSize=new(Math.Min(area.Width-60,1550),Math.Min(area.Height-75,925));MinimumSize=new(790,545);
  if(launchFull){
   var b=Screen.PrimaryScreen!.Bounds;
   StartPosition=FormStartPosition.Manual;Location=new Point(area.X+(area.Width-Width)/2,area.Y+(area.Height-Height)/2);
   saved=Bounds;FormBorderStyle=FormBorderStyle.None;Bounds=b;full=true;
  }
  poll.Tick+=(_,_)=>ReadController();poll.Start();
  events.Tick+=async(_,_)=>{
   if(!ready)return;
   MonitorGames();
   if(driveScan>0&&Environment.TickCount64>=driveScan&&!working&&draft==null){
    driveScan=0;
    try{Send(new{refresh=await Scan()});}catch(Exception ex){Env.Log(ex);}
   }
  };
  FormClosed+=(_,_)=>{poll.Dispose();foreach(var s in sessions){FinishPreview(s);s.active?.Dispose();s.proc?.Dispose();}};
  FormClosing+=(_,_)=>{Env.Signal("HideBoard");};
  Shown+=(_,_)=>{
   if((!signIn||Env.Startup("Pad"))&&!Env.Active("PadAlive"))Env.Companion("Pad",true);
   if(full)Bounds=Screen.FromControl(this).Bounds;
   Activate();view.Focus();
  };
  foreach(string file in Directory.EnumerateFiles(assets))if(Library.ImageFile(file)||Audio(file))custom[Path.GetFileName(file)]=file;
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x219&&(m.WParam==0x8000||m.WParam==0x8004))driveScan=Environment.TickCount64+1500;
  base.WndProc(ref m);
 }
 void ToggleFull(){
  if(!full){WindowState=FormWindowState.Normal;saved=Bounds;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;}
  else {FormBorderStyle=FormBorderStyle.Sizable;Bounds=saved;}
  full=!full;
 }
 void ReadController(){
  bool visible=Native.GetForegroundWindow()==Handle&&WindowState!=FormWindowState.Minimized;
  poll.Interval=visible?18:140;long now=Environment.TickCount64;
  bool connected=controller.Read(out var p);
  int edge=controller.Edges(connected?p.Nav:0);
  if(!ready||!visible)return;
  if(now>=nextStatus){
   nextStatus=now+1800;
   var battery=SystemInformation.PowerStatus;
   Send(new{status=true,connected,charge=controller.Battery,pc=battery.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery)?-1:(int)(battery.BatteryLifePercent*100),network=System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()});
  }
  if(!connected)return;
  if(Env.Active("Board")){boardDelay=now+225;return;}
  if((p.Keys&48)==48||(p.Keys&192)==192)return;
  if(now<boardDelay||edge==0)return;
  foreach(var kv in PadState.Labels)if((edge&kv.Key)!=0)Send(new{key=kv.Value});
 }
 void Guard(GameSession s){
  if(s.proc==null||s.game.kind=="app")return;
  s.active=new(true,EventResetMode.ManualReset,Env.Name("Playing"+s.proc.Id));
 }
 void MonitorGames(){
  if(sessions.Count==0)return;
  var fg=Native.GetForegroundWindow();var pid=Native.Pid(fg);
  foreach(var s in sessions.ToArray()){
   var now=Environment.TickCount64;
   if(s.busy)continue;
   bool end=false,focus=false;
   try{
    if(s.game.kind=="steam"){
     if(s.proc==null&&pid>0&&pid!=Environment.ProcessId){
      var p=Process.GetProcessById(pid);
      if(p.MainModule?.FileName?.StartsWith(s.game.path+"\\",StringComparison.OrdinalIgnoreCase)==true){s.proc=p;Guard(s);}else p.Dispose();
     }
    }
    if(s.proc!=null){end=s.proc.HasExited;focus=!end&&s.proc.Id==pid;}
    else end=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-s.begin>90000;
    if(focus){
     s.played+=Math.Clamp(now-s.updated,0,1250);
     s.last=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }
    s.updated=now;
   }catch{end=s.proc!=null;}
   bool changed=s.focused!=focus;
   if(s.game.kind!="app"){
    if(!focus||end||fg!=s.capturedWindow)FinishPreview(s);
    if(focus&&s.capture&&s.capturedWindow==0&&s.proc!=null&&s.played>350){
     s.capturedWindow=fg;
     try{s.preview=new GamePreview(fg,s.proc.Id);}catch(Exception e){Env.Log(e);}
    }
    if(changed)KeepRunning();
   }
   s.focused=focus;
   if(end||changed||now-s.sent>4000){
    s.sent=now;Send(new{session=s.Info(),end});
   }
   if(end){
    if(s.proc!=null&&s.proc.HasExited&&s.proc.ExitCode==0)AfterExit(s);
    sessions.Remove(s);KeepRunning();s.active?.Dispose();s.proc?.Dispose();
    if(s.proc!=null&&s.game.kind!="app"&&(fg==0||WindowState==FormWindowState.Minimized)&&sessions.Count==0)Open();
   }
  }
 }
 static bool Audio(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".wav" or ".ogg" or ".m4a";
 static string Mime(string file)=>Path.GetExtension(file).ToLowerInvariant() switch{
  ".jpg" or ".jpeg"=>"image/jpeg",".webp"=>"image/webp",".bmp"=>"image/bmp",".gif"=>"image/gif",".wav"=>"audio/wav",".mp3"=>"audio/mpeg",".m4a"=>"audio/mp4",".ogg"=>"audio/ogg",_=>"image/png"
 };
 protected override void Resource(CoreWebView2WebResourceRequestedEventArgs e){
  try{
   var key=Path.GetFileName(new Uri(e.Request.Uri).AbsolutePath);
   if(embedded.TryGetValue(key,out var thumbnail)){
    e.Response=view.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(thumbnail,false),200,"OK","Content-Type: "+Mime(key)+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");return;
   }
   var path=previews.GetValueOrDefault(key)??custom.GetValueOrDefault(key)??lib.Lookup(key);
   if(path==null||!File.Exists(path))return;
   Stream stream;
   if(previews.ContainsKey(key))stream=new MemoryStream(File.ReadAllBytes(path),false);
   else if(Library.ImageFile(path)||Audio(path))stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
   else{
    using var ico=System.Drawing.Icon.ExtractIcon(path,0,128)??System.Drawing.Icon.ExtractAssociatedIcon(path);
    if(ico==null)return;
    using var bitmap=ico.ToBitmap();stream=new MemoryStream();bitmap.Save(stream,ImageFormat.Png);stream.Position=0;
   }
   e.Response=view.CoreWebView2.Environment.CreateWebResourceResponse(stream,200,"OK","Content-Type: "+Mime(path)+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
  }catch(Exception ex){Env.Log(ex);}
 }
 async Task<object> Scan(){
  if(working)throw new Exception("A scan is already running.");
  working=true;
  try{
   var fresh=new Library();var options=JsonSerializer.Deserialize<Setup>(JsonSerializer.Serialize(cfg))!;
   await Task.Run(()=>{fresh.Scan(options);fresh.Catalogue(options);fresh.Recommend(options);});lib=fresh;
   Reconnect();
   return CurrentLibrary();
  }finally{working=false;}
 }
 string StoreFile(string path){
  string key=Guid.NewGuid().ToString("N")+Path.GetExtension(path).ToLowerInvariant();
  var dest=Path.Combine(assets,key);File.Copy(path,dest);custom[key]=dest;return "/media/"+key;
 }
 async Task<object?> Online(string title){
  var response=JsonNode.Parse(await http.GetStringAsync("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term="+Uri.EscapeDataString(title)));
  return response?["items"]?.AsArray().Take(8).Select(a=>new{id=a.S("id"),name=a.S("name")}).ToArray();
 }
 async Task<object> Download(string id){
  if(!Regex.IsMatch(id,@"^\d{1,9}$"))throw new Exception("Invalid Steam ID.");
  var meta=JsonNode.Parse(await http.GetStringAsync("https://store.steampowered.com/api/appdetails?l=english&appids="+id))?[id]?["data"];
  string desc=System.Net.WebUtility.HtmlDecode(meta.S("short_description"));
  var url=meta.S("header_image");
  if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!(uri.Host.EndsWith(".steamstatic.com")||uri.Host.EndsWith(".steamcontent.com")))throw new Exception("No artwork available.");
  var bytes=await http.GetByteArrayAsync(uri);
  string key=Guid.NewGuid().ToString("N")+".jpg";var dest=Path.Combine(assets,key);
  using var ms=new MemoryStream(bytes);using var img=Image.FromStream(ms);
  img.Save(dest,ImageFormat.Jpeg);custom[key]=dest;return new{art="/media/"+key,desc};
 }
 void Backup(){
  using var pick=new SaveFileDialog{Filter="Vibe player backup|*.zip",FileName="Vibe players "+DateTime.Now.ToString("yyyy-MM-dd")+".zip"};
  if(pick.ShowDialog(this)!=DialogResult.OK)return;
  using var za=new ZipArchive(File.Create(pick.FileName),ZipArchiveMode.Create);
  za.CreateEntryFromFile(Env.PathOf("profiles.json"),"profiles.json");
  foreach(var item in custom)za.CreateEntryFromFile(item.Value,"Art/"+item.Key,CompressionLevel.Fastest);
 }
 JsonNode? RestorePlayers(){
  using var pick=new OpenFileDialog{Filter="Vibe player backup|*.zip"};
  if(pick.ShowDialog(this)!=DialogResult.OK)return null;
  using var zip=ZipFile.OpenRead(pick.FileName);var file=zip.GetEntry("profiles.json");
  if(file==null||file.Length>60000000)throw new Exception("No Vibe profiles found.");
  using var data=file.Open();var obj=JsonNode.Parse(data);
  if(obj?["players"] is not JsonArray list||list.Count==0||list.Any(a=>a.S("name").Length==0||a.S("id").Length==0))throw new Exception("Invalid profile backup.");
  if(MessageBox.Show(this,"Replace all players with "+string.Join(", ",list.Select(x=>x.S("name")))+"? Undo will be available in Settings.","Restore players",MessageBoxButtons.YesNo)!=DialogResult.Yes)return null;
  foreach(var item in zip.Entries){
   if(!Regex.IsMatch(item.FullName,@"^Art/[0-9a-f]{32}\.[a-z0-9]{2,4}$")||item.Length>134217728||(!Audio(item.Name)&&!Library.ImageFile(item.Name)))continue;
   string dest=Path.Combine(assets,item.Name);if(!File.Exists(dest))item.ExtractToFile(dest);
   custom[item.Name]=dest;
  }
  if(File.Exists(Env.PathOf("profiles.json")))File.Copy(Env.PathOf("profiles.json"),Env.PathOf("before-restore-"+DateTime.Now.Ticks+".json"));
  Env.Save("profiles.json",obj);return obj;
 }
 protected override async Task<object?> Request(string op,JsonNode d){
  string id=d.S("game"),sys=d.S("system");
  if(op is "setup" or "backup" or "restore" or "add" or "addFolder" or "player" or "addLauncher" or "linkSave" or "extras" or "art" or "music" or "shots" or "exportFolders"){
   if(!Env.Active("PadAlive"))Env.Companion("Pad",true);
  }
  switch(op){
   case "extras":return await Extras(d);
   case "handoff":return await Handoff(d);
   case "recoverState":{
    if(!Current(d)||sessions.Any(x=>x.game.id==id))throw new IOException("Switch to the correct profile and exit the game before restoring.");
    var game=lib.games[id];
    var slot=Path.Combine(store.Slot(d.S("owner"),game),Path.GetFileNameWithoutExtension(game.path)+".state.auto");
    string backup=slot+(d.B("previous")?".previous":".handoff");
    if(!StateCheck.Valid(backup))throw new IOException("No valid recovery file found for this game and player.");
    var tmp=slot+".restore";
    File.Copy(backup,tmp,true);
    if(!StateCheck.Valid(tmp))throw new IOException("Recovery file changed.");
    if(File.Exists(slot))File.Replace(tmp,slot,slot+".before-recovery");else File.Move(tmp,slot);
    return true;
   }
   case "setup":return await SetupCommand(d);
   case "exportFolders":return ExportFolders();
   case "previewSetting":{
    foreach(var item in sessions.Where(s=>s.owner==d.S("owner"))){
     item.capture=d.B("capture",true);
     if(!item.capture&&item.preview!=null){item.preview.Dispose();item.preview=null;item.capturedWindow=0;}
    }
    KeepRunning();return true;
   }
   case "resumeMeta":return ResumeMeta(d);
   case "linkSave":{
    if(!lib.games.TryGetValue(id,out var title)||title.kind=="app")throw new Exception("Choose a game.");
    if(d.B("clear")){store.Link(d.S("owner"),id,"");return true;}
    using var pick=new OpenFileDialog{Title="Choose an existing save for "+title.name,Filter="Game saves and states|*.sav;*.srm;*.save;*.state;*.state*;*.s??;*.dsv;*.gci|All files|*.*"};
    if(pick.ShowDialog(this)!=DialogResult.OK)return false;
    store.Link(d.S("owner"),id,pick.FileName);return true;
   }
   case "init":return new{version=Env.Version,library=await Scan(),running=sessions.Select(s=>s.Info()).ToArray(),players=Env.Load("profiles.json"),startup=Env.Startup(kind),padStart=Env.Startup("Pad"),full,launchFull};
   case "padStart":Env.Startup("Pad",d.B("v"));return Env.Startup("Pad");
   case "launchFull":launchFull=d.B("v");Env.Save("launch.json",new{full=launchFull});return launchFull;
   case "usePlayer":{
    var selected=lib.suggestions.GetValueOrDefault(sys)?.FirstOrDefault(p=>p.key==d.S("key"));
    if(selected?.installed!=true||selected.player==null||!Library.Available(selected.player))throw new Exception("Rescan to check for available emulators.");
    cfg.players[sys]=selected.player;break;
   }
   case "classify":{
    if(!Library.Platforms.Contains(sys)||!lib.review.ContainsKey(id))throw new Exception("Choose the game's platform.");
    cfg.labels[id]=sys;break;
   }
   case "scan":return await Scan();
   case "save":Env.Save("profiles.json",d["v"]);return true;
   case "full":ToggleFull();return full;
   case "keyboard":
    if(!Env.Active("PadAlive")){Env.Companion("Pad",true);await Task.Delay(850);}
    if(!Env.Signal("ShowBoard"))throw new Exception("Open Vibe Pad to type with the controller.");
    break;
   case "dismiss":Env.Signal("HideBoard");break;
   case "link":{
    string url=d.S("key") switch{
     "ludusavi"=>"https://github.com/mtkennerly/ludusavi/releases/latest","cores"=>"https://docs.libretro.com/guides/download-cores/","wifi"=>"ms-settings:network-wifi","bt"=>"ms-settings:bluetooth","display"=>"ms-settings:display","audio"=>"ms-settings:sound","quiet"=>"ms-settings:notifications","power"=>"ms-settings:powersleep",
     "friends"=>"steam://open/friends","big"=>"steam://open/bigpicture","discord"=>"https://discord.com/channels/@me","retro"=>"https://retroachievements.org/","steam"=>"https://steamcommunity.com/my/games/","data"=>Env.Data,
     "achievements" when Regex.IsMatch(id,@"^\d+$")=>"https://steamcommunity.com/my/stats/"+id+"/?tab=achievements",
     "time"=>"https://howlongtobeat.com/?q="+Uri.EscapeDataString(d.S("title")),
     "trailer"=>"https://www.youtube.com/results?search_query="+Uri.EscapeDataString(d.S("title")+" game trailer"),_=>""};
    if(url!="")Env.Start(url);break;
   }
   case "transport":Native.Tap(d.S("key") switch{"next"=>176,"prev"=>177,"up"=>175,"down"=>174,"mute"=>173,_=>179});break;
   case "searchArt":return await Online(d.S("title"));
   case "getArt":return await Download(id);
   case "backup":Backup();break;
   case "restore":if(sessions.Count>0)throw new IOException("Finish running games first.");return RestorePlayers();
   case "art":case "music":case "shots":{
    using var pick=new OpenFileDialog{Filter=op=="music"?"Audio|*.mp3;*.ogg;*.wav;*.m4a":"Pictures|*.png;*.webp;*.jpg;*.jpeg;*.bmp;*.gif",Multiselect=op=="shots"};
    if(pick.ShowDialog(this)!=DialogResult.OK)return null;
    return pick.FileNames.Where(p=>op=="music"?Audio(p):Library.ImageFile(p)).Select(StoreFile).ToArray();
   }
   case "addLauncher":{
    using var pick=new OpenFileDialog{Title="Choose a trusted Windows launcher",Filter="Launchers and shortcuts|*.exe;*.lnk",Multiselect=true,DereferenceLinks=false};
    if(pick.ShowDialog(this)!=DialogResult.OK)return null;
    cfg.launchers=pick.FileNames.Concat(cfg.launchers).Distinct(StringComparer.OrdinalIgnoreCase).ToList();break;
   }
   case "add":{
    using var pick=new OpenFileDialog{Filter="Windows games, apps or ROMs|*.exe;*.lnk;*.pkg;*.xvc;*.msixvc;*.bin;MicrosoftGame.config;*.iso;*.chd;*.cue;*.rvz;*.nsp;*.xci;*.gb;*.gbc;*.gba;*.nes;*.sfc;*.smc;*.z64;*.n64;*.nds;*.3ds;*.zip;*.7z;*.wbfs;*.cso;*.md;*.gcm;*.m3u|All files|*.*",Multiselect=true,DereferenceLinks=false};
    if(pick.ShowDialog(this)!=DialogResult.OK)return null;
    cfg.manual=cfg.manual.Concat(pick.FileNames).Distinct(StringComparer.OrdinalIgnoreCase).ToList();break;
   }
   case "addFolder":{
    using var pick=new FolderBrowserDialog{UseDescriptionForTitle=true,Description="Select a ROM folder or drive",ShowNewFolderButton=false,AutoUpgradeEnabled=true};
    var initial=d.S("path");
    if(cfg.sources.Any(s=>s.path==initial)&&Directory.Exists(initial))pick.InitialDirectory=initial;
    if(pick.ShowDialog(this)!=DialogResult.OK)return null;
    var at=cfg.sources.FindIndex(p=>Locations.Same.Equals(p.path,pick.SelectedPath));
    Locations.Link(cfg,new(pick.SelectedPath,sys,d.B("deep",true),at>=0?cfg.sources[at].origin:""),at);Send(new{scanning=true});break;
   }
   case "source":if(sys=="steam")cfg.steam=d.B("v");else cfg.esde=d.B("v");break;
   case "unlink":cfg.sources.RemoveAll(p=>p.path==d.S("path"));cfg.manual.Remove(d.S("path"));cfg.launchers.Remove(d.S("path"));break;
   case "player":{
    if(!Library.Platforms.Contains(sys))throw new Exception("Select a platform.");
    string? exe=cfg.players.GetValueOrDefault(sys)?.exe;
    if(d.B("browse")||exe==null){
     using var pick=new OpenFileDialog{Filter="Program|*.exe",Title="Choose a trusted launcher or emulator for "+sys};
     if(pick.ShowDialog(this)!=DialogResult.OK)return null;exe=pick.FileName;
    }
    cfg.players[sys]=new(exe,d.S("args"));break;
   }
   case "play":{
    if(!Current(d))throw new IOException("Switch to the current player first.");
    if(sessions.Any(x=>x.busy))throw new IOException("Wait for Save & switch to finish.");
    var g=lib.games[id];
    var active=sessions.FirstOrDefault(s=>s.game.id==id);
    if(active!=null){
     if(active.busy)throw new IOException("Save in progress.");
     if(active.game.kind!="app"&&active.owner!=d.S("owner"))throw new Exception("This game is open for another player. Switch profiles to resume it.");
     active.proc?.Refresh();
     var w=active.proc?.MainWindowHandle??IntPtr.Zero;
     if(w!=0){active.last=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();Native.Restore(w);Send(new{session=active.Info(),end=false});return true;}
     if(g.kind!="app")throw new Exception("Waiting for the game window.");
     Library.Launch(g,cfg);return true;
    }
    string extra=g.kind=="rom"&&!d.B("hardcore")?store.Arguments(d.S("owner"),g,cfg,d.B("resume"),d.B("autoState",true),d.B("capture",true),d["approved"]?.GetValue<long>()??0,d.B("privateSaves")):"";
    string? automatic=d.B("automatic")&&cfg.ludusavi!=""&&g.kind!="app"?BackupName(d,g):null;
    var p=Library.Launch(g,cfg,extra);
    if(g.kind=="steam"){p?.Dispose();p=null;}
    if(p!=null||g.kind=="steam"){
     var session=new GameSession(d.S("owner"),g,p){capture=d.B("capture",true)};
     if(extra.Contains("--appendconfig="))session.slot=Path.Combine(store.Slot(session.owner,g),Path.GetFileNameWithoutExtension(g.path)+".state.auto");
     if(automatic!=null){session.backup=automatic;session.tool=cfg.ludusavi;}
     Guard(session);sessions.Add(session);KeepRunning();MonitorGames();
    }
    return true;
   }
   case "stop":{
    var session=sessions.FirstOrDefault(s=>s.game.id==id);
    if(!Current(d)||session==null||session.busy||session.owner!=d.S("owner")||session.key!=d.S("session"))throw new IOException("Only the current game's owner may request a close.");
    if(session.proc?.CloseMainWindow()!=true)throw new Exception("Return to the game and close it there.");return true;
   }
  }
  if(op is "add" or "addLauncher" or "addFolder" or "player" or "source" or "unlink" or "usePlayer" or "classify"){Env.Save("sources.json",cfg);return await Scan();}
  return null;
 }
}
