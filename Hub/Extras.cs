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
 sealed class BackupError(string message):IOException(message);
 const string ToolError="Open Ludusavi, update its game list and check the backup folder. Then retry.";
 const string NoFiles="No non-empty saves found. Save in the game, then check the title and save paths in Ludusavi.";
 // Show only verified counts and preview basenames. Raw CLI output may include personal paths.
 static string BackupReport(string raw,int code,bool preview){
  if(raw.Length>8000000)throw new BackupError(ToolError);
  var report=JsonNode.Parse(raw)!.AsObject();
  if(report["errors"] is JsonObject errors&&errors["unknownGames"] is JsonArray {Count:>0})
   throw new BackupError("Game not found. Update Ludusavi's game list, then enter its exact title or add a custom game.");
  if(code!=0||report["errors"] is not (null or JsonObject {Count:0}))throw new BackupError(ToolError);
  var summary=report["overall"]!.AsObject();
  var games=report["games"]!.AsObject();
  int processed=summary["processedGames"]!.GetValue<int>();
  long bytes=summary["processedBytes"]!.GetValue<long>();
  if(games.Count==0||processed==0||bytes==0)throw new BackupError(NoFiles);
  if(games.Count!=1||processed!=1)throw new BackupError(ToolError);
  var game=games.First().Value!.AsObject();
  if(game.S("decision")!="Processed")throw new BackupError(NoFiles);
  int count=0;long size=0;
  var names=new List<string>();
  foreach(var (path,info) in game["files"]!.AsObject()){
   if(info.B("failed"))throw new BackupError(ToolError);
   if(info.B("ignored")||info.S("change")=="Removed")continue;
   long length=info!["bytes"]!.GetValue<long>();
   if(length==0)continue;
   if(length<0||info.S("change") is not ("New" or "Different" or "Same"))throw new BackupError(ToolError);
   count++;size=checked(size+length);
   if(preview&&names.Count<50){
    var name=Regex.Replace(Path.GetFileName(path),@"\p{Cc}"," ");
    names.Add(name[..Math.Min(160,name.Length)]);
   }
  }
  if(count==0)throw new BackupError(NoFiles);
  if(size!=bytes||game.S("change") is not ("New" or "Different" or "Same"))throw new BackupError(ToolError);
  string files=$"{count} file{(count==1?"":"s")} ({size} byte{(size==1?"":"s")})";
  string message=game.S("change")=="Same"?"Already backed up · "+files+".":preview?"Preview · "+files:"Backed up "+files+".";
  if(!preview)return message;
  if(count>names.Count)names.Add($"… and {count-names.Count} more");
  return message+"\n"+string.Join("\n",names);
 }
 static async Task<string> Ludusavi(string tool,string title,bool preview){
  if(!File.Exists(tool))throw new BackupError("Choose Ludusavi in Add-ons first.");
  await backupGate.WaitAsync();
  try{
   var start=new ProcessStartInfo(tool){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
    StandardOutputEncoding=Encoding.UTF8,RedirectStandardError=true,RedirectStandardInput=true};
   foreach(string arg in new[]{"--no-manifest-update","backup","--no-cloud-sync","--api",preview?"--preview":"--force","--",title})start.ArgumentList.Add(arg);
   using var proc=Process.Start(start)??throw new BackupError("Could not start Ludusavi. Check the executable in Add-ons.");
   proc.StandardInput.Close();
   var output=proc.StandardOutput.ReadToEndAsync();var errors=proc.StandardError.BaseStream.CopyToAsync(Stream.Null);
   await proc.WaitForExitAsync();
   await errors;
   return BackupReport(await output,proc.ExitCode,preview);
  }catch(BackupError){throw;}
  catch(System.ComponentModel.Win32Exception){throw new BackupError("Could not start Ludusavi. Check the executable in Add-ons.");}
  catch{throw new BackupError(ToolError);}
  finally{backupGate.Release();}
 }
 async void AfterExit(GameSession game){
  if(game.tool==null||game.backup==null)return;
  string notice,backupGame=game.game.id,backupOwner=game.owner;
  bool backupOK=false;
  if(!IsDisposed&&ready)Send(new{backupGame,backupOwner,backupPending=true});
  try{notice=await Ludusavi(game.tool,game.backup,false);backupOK=true;}
  catch(BackupError error){notice=error.Message;}
  catch{notice=ToolError;}
  if(!IsDisposed&&ready)Send(new{notice,backupGame,backupOwner,backupOK});
 }
 static object ProgressReport(JsonNode result,string token){
  static bool Awarded(JsonNode? date)=>date is JsonValue value&&value.TryGetValue<string>(out var text)&&!string.IsNullOrWhiteSpace(text);
  string Label(JsonNode row){
   var label=(row["Title"]?.GetValue<string>()??"").Replace(token,"[hidden]");
   return label[..Math.Min(label.Length,200)];
  }
  IEnumerable<JsonNode?> rows=result["Achievements"] switch{
   JsonObject obj=>obj.Select(x=>x.Value),JsonArray list=>list,_=>[]
  };
  var items=new List<object>();
  foreach(var row in rows.OfType<JsonObject>()){
   string title=Label(row);
   if(title=="")continue;
   bool hard=Awarded(row["DateEarnedHardcore"]);
   items.Add(new{title,points=int.Parse(row["Points"]?.ToString()??"0"),earned=hard||Awarded(row["DateEarned"]),hard});
   if(items.Count==500)break;
  }
  return new{title=Label(result),total=int.Parse(result.S("NumAchievements")),normal=int.Parse(result.S("NumAwardedToUser")),hard=int.Parse(result.S("NumAwardedToUserHardcore")),items};
 }
 static async Task<object> Achievements(JsonNode d){
  var id=d.S("raId");var user=d.S("user");var token=d.S("token");
  if(!Regex.IsMatch(id,"^[1-9][0-9]{0,9}$")||user==""||token=="")throw new IOException("Enter the game ID, username and Web API key.");
  try{
   using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(18),MaxResponseContentBufferSize=8000000};
   var result=JsonNode.Parse(await client.GetStringAsync("https://retroachievements.org/API/API_GetGameInfoAndUserProgress.php?g="+id+"&u="+Uri.EscapeDataString(user)+"&y="+Uri.EscapeDataString(token)));
   return ProgressReport(result!,token);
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
