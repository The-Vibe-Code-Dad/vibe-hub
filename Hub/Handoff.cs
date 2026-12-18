partial class Hub {
 bool Current(JsonNode d)=>!string.IsNullOrWhiteSpace(d.S("owner"))&&Env.Load("profiles.json").S("current")==d.S("owner");

 static (long size,long modified) Snapshot(string path){
  var f=new FileInfo(path);
  return f.Exists&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint)?(f.Length,f.LastWriteTimeUtc.Ticks):(0,0);
 }
 static async Task<bool> WaitForState(string file,(long size,long modified) old,int attempts){
  for(int i=0;i<attempts;i++){
   await Task.Delay(150);
   var now=Snapshot(file);
   if(now.size<=0||now==old)continue;
   await Task.Delay(400);
   if(now!=Snapshot(file))continue;
   string temp=file+".handoff.tmp";
   try{
    using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
    using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
     await input.CopyToAsync(output);output.Flush(true);
    }
    if(Snapshot(temp).size!=now.size||Snapshot(file)!=now||!StateCheck.Valid(temp))continue;
    File.Move(temp,file+".handoff",true);
    return true;
   }catch(IOException){}finally{File.Delete(temp);}
  }
  return false;
 }
 async Task<bool> Handoff(JsonNode d){
  var s=sessions.SingleOrDefault(x=>x.key==d.S("session")&&x.game.id==d.S("game"));
  if(!Current(d)||s==null||s.slot==null||s.proc==null||s.busy||s.proc.HasExited)
   throw new IOException("This game needs a manual save. Leave it open.");
  s.busy=true;
  try{
   FinishPreview(s);
   var before=Snapshot(s.slot);
   if(before.size>0)File.Copy(s.slot,s.slot+".previous",true);
   // Private stdin belongs only to the managed RetroArch child, never a network listener.
   try{await s.proc.StandardInput.WriteAsync("SAVE_STATE\n");await s.proc.StandardInput.FlushAsync();}
   catch(IOException){}
   bool ready=await WaitForState(s.slot,before,12);
   if(!ready&&!s.proc.HasExited){
    s.proc.Refresh();var window=s.proc.MainWindowHandle;
    if(window!=0&&Native.Pid(window)==s.proc.Id){
     Native.Restore(window);await Task.Delay(450);
     if(Native.GetForegroundWindow()==window&&Native.Pid(window)==s.proc.Id&&Current(d)){
      before=Snapshot(s.slot);
      Native.keybd_event(113,60,0,0);try{await Task.Delay(125);}finally{Native.keybd_event(113,60,2,0);}
      ready=await WaitForState(s.slot,before,28);
     }
    }
   }
   if(!ready||!Current(d))throw new IOException("No verified checkpoint. The game was not asked to close.");
   if(!s.proc.HasExited){
    if(!s.proc.CloseMainWindow())throw new IOException("Checkpoint saved. Quit in the game to finish switching.");
    using var timeout=new CancellationTokenSource(8500);
    try{await s.proc.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){throw new IOException("Checkpoint saved. The game is still open.");}
   }
   if(s.proc.ExitCode!=0)throw new IOException("Game did not exit normally. A recovery checkpoint was retained.");
   return true;
  }finally{
   s.busy=false;MonitorGames();base.Open();
  }
 }
}
