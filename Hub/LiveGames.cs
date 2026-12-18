using System.Text.RegularExpressions;

partial class Hub {
 readonly ResumeStore store=new(Env.Data);
 readonly Dictionary<string,string> previews=new();
 readonly Dictionary<string,byte[]> embedded=new();
 bool reconnected;
 static long Stamp(string path)=>new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeMilliseconds();
 void FinishPreview(GameSession s){
  var capture=s.preview;
  s.preview=null;s.capturedWindow=0;
  if(capture==null)return;
  try{
   if(capture.latest is byte[] image)store.ReplacePreview(s.owner,s.game.id,image);
  }catch(Exception e){Env.Log(e);}
  try{capture.Dispose();}catch(Exception e){Env.Log(e);}
 }
 object ResumeMeta(JsonNode data){
  string owner=data.S("owner");var results=new Dictionary<string,object>();
  if(data["ids"] is not JsonArray ids)return results;
  foreach(var token in ids.Take(4)){
   string id=token?.ToString()??"";
   if(!lib.games.TryGetValue(id,out var g)||g.kind=="app")continue;
   try{
    var save=store.Find(owner,g,cfg);
    var live=sessions.Any(s=>s.owner==owner&&s.game.id==id);
    string preview=store.Preview(owner,id);
    var hasCapture=data.B("capture",true)&&File.Exists(preview);

    string picture=save?.picture??"";
    string image="";
    if((!live||!hasCapture)&&save!=null&&picture==""&&ResumeStore.Embedded(save.file) is { } pic){
     var key=Library.Id(owner+"|"+id+"|embedded|"+save.written).ToLowerInvariant()+pic.ext;
     if(embedded.Count>=8&&!embedded.ContainsKey(key))embedded.Remove(embedded.Keys.First());
     embedded[key]=pic.image;image="/media/"+key;
    }
    bool usePreview=hasCapture&&image==""&&(live||picture=="");
    if(usePreview)picture=preview;
    else if(!live&&hasCapture&&save!=null&&save.written>=Stamp(preview)&&(picture!=""||image!="")){
     // A newer native save thumbnail supersedes our temporary game-window preview.
     try{File.Delete(preview);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    if(image==""&&picture!=""){
     var key=Library.Id(owner+"|"+id+"|"+picture+"|"+Stamp(picture)).ToLowerInvariant()+Path.GetExtension(picture).ToLowerInvariant();
     foreach(var stale in previews.Where(x=>x.Value==picture).Select(x=>x.Key).ToList())previews.Remove(stale);
     previews[key]=picture;image="/media/"+key;
    }
    results[id]=new{image,shared=save?.shared??false,incompatible=save?.incompatible??false,linked=store.HasLink(owner,id),save=save?.written??0,mode=save?.mode??"",file=Path.GetFileName(save?.file),capture=usePreview};
   }catch(Exception e){Env.Log(e);}
  }
  return results;
 }
 public override void Open(){
  var fg=Native.GetForegroundWindow();var pid=Native.Pid(fg);
  var current=sessions.FirstOrDefault(s=>s.game.kind!="app"&&s.proc?.Id==pid);
  if(current!=null){
   current.last=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
   FinishPreview(current);current.focused=false;KeepRunning();
   // Never terminate or freeze the game's process. Supported emulators pause on focus loss.
   Native.ShowWindow(fg,6);
  }
  base.Open();
  if(current!=null)Send(new{parked=true,session=current.Info(),end=false});
 }
 record Running(string owner,string id,string key,int pid,long start,long begin,long played,long last,bool capture);
 void KeepRunning(){
  var games=new List<Running>();
  foreach(var s in sessions){
   if(s.game.kind=="app"||s.proc==null)continue;
   try{if(!s.proc.HasExited)games.Add(new(s.owner,s.game.id,s.key,s.proc.Id,s.proc.StartTime.ToUniversalTime().Ticks,s.begin,s.played,s.last,s.capture));}catch{}
  }
  try{Env.Save("running.json",games);}catch(Exception e){Env.Log(e);}
 }
 void Reconnect(){
  if(reconnected)return;
  reconnected=true;
  try{
   foreach(var item in Env.Load("running.json")?.Deserialize<List<Running>>()??[]){
    if(!lib.games.TryGetValue(item.id,out var g)||g.kind=="app"||item.pid==Environment.ProcessId)continue;
    Process? p=null;
    try{
     p=Process.GetProcessById(item.pid);
     if(p.HasExited||p.StartTime.ToUniversalTime().Ticks!=item.start)continue;
     var s=new GameSession(item.owner,g,p){key=item.key,begin=item.begin,played=item.played,last=item.last,capture=item.capture};
     Guard(s);sessions.Add(s);p=null;
    }catch{}finally{p?.Dispose();}
   }
  }catch(Exception e){Env.Log(e);}
 }
}
