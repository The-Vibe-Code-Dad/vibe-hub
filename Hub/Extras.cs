using System.IO.Compression;
using System.Net.Http;
using System.Text.RegularExpressions;

partial class Hub {
 static readonly SemaphoreSlim backupGate=new(1);
 static string BackupName(JsonNode d,Title game){
  string title=d.S("backupTitle").Trim();
  if(title=="")title=game.name;
  if(title.Length is 0 or >300||title.StartsWith('-')||title.Any(char.IsControl))throw new IOException("Enter a Ludusavi game title.");
  return title;
 }
 static async Task<string> Ludusavi(string tool,string title,bool preview){
  if(!File.Exists(tool))throw new IOException("Choose Ludusavi in Add-ons first.");
  await backupGate.WaitAsync();
  try{
   var start=new ProcessStartInfo(tool){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   foreach(string arg in new[]{"backup","--no-cloud-sync",preview?"--preview":"--force","--",title})start.ArgumentList.Add(arg);
   using var proc=Process.Start(start)??throw new IOException("Could not start Ludusavi.");
   var output=proc.StandardOutput.ReadToEndAsync();var errors=proc.StandardError.ReadToEndAsync();
   await proc.WaitForExitAsync();
   var response=((await output)+"\n"+(await errors)).Trim();
   if(proc.ExitCode!=0)throw new IOException("Ludusavi could not back up this title. Check the name and manifest in Ludusavi.");
   return response[..Math.Min(12000,response.Length)];
  }finally{backupGate.Release();}
 }
 async void AfterExit(GameSession game){
  if(game.tool==null||game.backup==null)return;
  string notice;
  try{await Ludusavi(game.tool,game.backup,false);notice="Ludusavi backup completed · "+game.backup;}
  catch{notice="Automatic backup failed. Check Ludusavi.";}
  if(!IsDisposed&&ready)Send(new{notice});
 }
 static async Task<object> Achievements(JsonNode d){
  var id=d.S("raId");var user=d.S("user");var token=d.S("token");
  if(!Regex.IsMatch(id,"^[1-9][0-9]{0,9}$")||user==""||token=="")throw new IOException("Enter the game ID, username and Web API key.");
  try{
   using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(18),MaxResponseContentBufferSize=8000000};
   var result=JsonNode.Parse(await client.GetStringAsync("https://retroachievements.org/API/API_GetGameInfoAndUserProgress.php?g="+id+"&u="+Uri.EscapeDataString(user)+"&y="+Uri.EscapeDataString(token)));
   return new{title=result.S("Title"),total=int.Parse(result.S("NumAchievements")),normal=int.Parse(result.S("NumAwardedToUser")),hard=int.Parse(result.S("NumAwardedToUserHardcore"))};
  }catch{throw new IOException("Unable to retrieve RetroAchievements progress. Check connection, username, Web API key and game ID.");}
 }
 static readonly Regex saveType=new(@"\.(?:sav[0-9]?|save|srm|dsv|gci|mem|mcr|rtc|SaveGame|s\d\d|state(?:\d+|\.auto(?:\.previous|\.handoff)?)?)$",RegexOptions.IgnoreCase);
 object? SaveFiles(bool restore){
  if(restore){
   using var open=new OpenFileDialog{Title="Choose a Vibe saves archive",Filter="Vibe saves|*.zip"};
   if(open.ShowDialog(this)!=DialogResult.OK)return null;
   using var zip=ZipFile.OpenRead(open.FileName);
   if(zip.Entries.Count is 0 or >10000||zip.Entries.Sum(e=>e.Length)>8L*1024*1024*1024||zip.Entries.Any(e=>!saveType.IsMatch(e.Name)||!Regex.IsMatch(e.FullName,@"^(States|Manual)/[a-zA-Z0-9_-]+/[^/\\:]+$")))throw new IOException("Invalid or oversized save archive.");
   if(!Confirm("Recover "+zip.Entries.Count+" saves into a new folder? Existing saves stay untouched."))return null;
   var dest=BrowseLocation("Choose a recovery location");if(dest==null)return null;
   var root=Path.Combine(dest,"Recovered-"+Guid.NewGuid().ToString("N"));
   foreach(var entry in zip.Entries){
    var path=Path.Combine(root,entry.FullName);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    entry.ExtractToFile(path);
   }
   return "Recovered to "+root+". Use Link save or your emulator to import.";
  }
  var files=new List<(string file,string name)>();
  string states=Path.Combine(Env.Data,"Resume","States");
  if(Directory.Exists(states))foreach(var dir in Directory.GetDirectories(states)){
   if(!Regex.IsMatch(Path.GetFileName(dir),"^[A-F0-9-]+$")||File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))continue;
   foreach(var path in Directory.GetFiles(dir))if(saveType.IsMatch(path)&&new FileInfo(path).Length>0&&!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
    files.Add((path,"States/"+Path.GetFileName(dir)+"/"+Path.GetFileName(path)));
  }
  using var pick=new OpenFileDialog{Title="Include additional saves or Cancel for Hub states only",Filter="Game saves|*.sav;*.save;*.srm;*.state*;*.dsv;*.gci;*.mcr;*.rtc;*.s??;*.mem;*.SaveGame",Multiselect=true};
  if(pick.ShowDialog(this)==DialogResult.OK)foreach(var file in pick.FileNames)if(saveType.IsMatch(file)&&new FileInfo(file).Length>0)
   files.Add((file,"Manual/"+files.Count+"/"+Path.GetFileName(file)));
  if(files.Count==0)throw new IOException("No non-empty saves selected.");
  if(files.Count>10000||files.Sum(x=>new FileInfo(x.file).Length)>8L*1024*1024*1024)throw new IOException("Choose a smaller backup.");
  if(!Confirm("Back up "+files.Count+" files across all players?\n"+string.Join("\n",files.Take(8).Select(x=>x.name))+(files.Count>8?"\n…":"")))return null;
  using var save=new SaveFileDialog{Filter="Vibe saves|*.zip",FileName="Vibe saves "+DateTime.Now.ToString("yyyy-MM-dd HHmmss")+".zip"};
  if(save.ShowDialog(this)!=DialogResult.OK)return null;
  using(var zip=ZipFile.Open(save.FileName,ZipArchiveMode.Create))
   foreach(var item in files)zip.CreateEntryFromFile(item.file,item.name);
  return "Backed up "+files.Count+" files to "+save.FileName;
 }
 bool Confirm(string title)=>MessageBox.Show(this,title,"VibeHub",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
 async Task<object?> Extras(JsonNode d){
  string cmd=d.S("cmd"),id=d.S("game");
  switch(cmd){
   case "ra":return await Achievements(d);
   case "thumbnail":{
    var path=BrowseLocation("Choose the RetroArch thumbnails folder");if(path==null)return null;
    cfg.thumbnails=path;break;
   }
   case "resetThumbnail":cfg.thumbnails="";break;
   case "tool":{
    using var file=new OpenFileDialog{Title="Select a trusted Ludusavi executable",Filter="Ludusavi|ludusavi*.exe"};
    if(file.ShowDialog(this)!=DialogResult.OK)return null;
    cfg.ludusavi=file.FileName;break;
   }
   case "openTool":if(!File.Exists(cfg.ludusavi))throw new IOException("Select Ludusavi first.");Env.Start(cfg.ludusavi,"gui");return true;
   case "preview":case "saveNow":
    if(cmd=="saveNow"&&sessions.Any(s=>s.game.id==id))throw new IOException("Exit the game first.");
    return await Ludusavi(cfg.ludusavi,BackupName(d,lib.games[id]),cmd=="preview");
   case "files":case "recover":return SaveFiles(cmd=="recover");
   case "undo":{
    if(sessions.Count>0)throw new IOException("Finish running games first.");
    var file=Directory.GetFiles(Env.Data,"before-restore-*.json").OrderDescending().FirstOrDefault()??throw new IOException("No earlier player restore.");
    var earlier=JsonNode.Parse(File.ReadAllText(file));
    if(!Confirm("Bring back the previous players? A copy of your current profiles will be kept."))return null;
    File.Copy(Env.PathOf("profiles.json"),Env.PathOf("before-restore-"+DateTime.Now.Ticks+".json"));
    Env.Save("profiles.json",earlier);return earlier;
   }
   case "override":{
    var game=lib.games[id];
    if(game.kind!="rom")throw new IOException("Select a ROM.");
    if(d.S("key")=="")cfg.overrides.Remove(id);
    else if(d.S("key")=="browse"){
     using var file=new OpenFileDialog{Title="Select a trusted emulator",Filter="Program|*.exe"};
     if(file.ShowDialog(this)!=DialogResult.OK)return null;
     cfg.overrides[id]=new(file.FileName,d.S("args"));
    }else{
     var player=lib.suggestions[game.platform].First(x=>x.key==d.S("key")).player;
     if(player==null||!Library.Available(player))throw new IOException("Program or core missing.");
     cfg.overrides[id]=player;
    }
    break;
   }
   default:throw new IOException("Unknown add-on.");
  }
  Env.Save("sources.json",cfg);return await Scan();
 }
}
